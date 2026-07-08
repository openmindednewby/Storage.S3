using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;

namespace Storage.S3;

/// <summary>
/// S3-compatible storage service implementation.
/// Works with AWS S3, MinIO, SeaweedFS, and other S3-compatible storage providers.
/// </summary>
public class S3StorageService : IS3StorageService
{
    private readonly IAmazonS3 _s3Client;
    private readonly StorageSettings _settings;
    private readonly ILogger<S3StorageService> _logger;

    public S3StorageService(
        IAmazonS3 s3Client,
        StorageSettings settings,
        ILogger<S3StorageService> logger)
    {
        _s3Client = s3Client;
        _settings = settings;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<string> UploadStreamAsync(
        string bucketName,
        string key,
        Stream content,
        string contentType,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Uploading object to bucket={Bucket}, key={Key}, contentType={ContentType}",
            bucketName, key, contentType);

        var request = new PutObjectRequest
        {
            BucketName = bucketName,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            // The caller owns the source stream's lifetime (it may be an HTTP
            // request body managed by the host, or a MemoryStream in a `using`).
            // Don't let the SDK dispose a stream it didn't create.
            // NOTE: do NOT set `DisablePayloadSigning = true` — the AWS SDK only
            // permits it over HTTPS, and our in-cluster SeaweedFS endpoint is
            // HTTP; the signed-payload path works fine over HTTP.
            AutoCloseStream = false
        };

        var response = await _s3Client.PutObjectAsync(request, ct);

        _logger.LogInformation(
            "Uploaded object to key={Key}, ETag={ETag}",
            key, response.ETag);

        return response.ETag;
    }

    /// <inheritdoc />
    public async Task<Stream> DownloadStreamAsync(
        string bucketName,
        string key,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Downloading object from bucket={Bucket}, key={Key}",
            bucketName, key);

        var request = new GetObjectRequest
        {
            BucketName = bucketName,
            Key = key
        };

        var response = await _s3Client.GetObjectAsync(request, ct);

        _logger.LogInformation("Downloaded object from key={Key}", key);

        return response.ResponseStream;
    }

    /// <inheritdoc />
    public async Task<string> GeneratePresignedDownloadUrlAsync(
        string bucketName,
        string key,
        TimeSpan expiry,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Generating presigned download URL for bucket={Bucket}, key={Key}",
            bucketName, key);

        var request = new GetPreSignedUrlRequest
        {
            BucketName = bucketName,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(expiry)
        };

        var url = await _s3Client.GetPreSignedURLAsync(request);
        url = ReplaceInternalWithExternalUrl(url);

        _logger.LogInformation("Generated presigned download URL for key={Key}", key);

        return url;
    }

    /// <inheritdoc />
    public async Task<string> GeneratePresignedUploadUrlAsync(
        string bucketName,
        string key,
        string contentType,
        TimeSpan expiry,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Generating presigned upload URL for bucket={Bucket}, key={Key}, contentType={ContentType}",
            bucketName, key, contentType);

        var request = new GetPreSignedUrlRequest
        {
            BucketName = bucketName,
            Key = key,
            Verb = HttpVerb.PUT,
            Expires = DateTime.UtcNow.Add(expiry),
            ContentType = contentType
        };

        var url = await _s3Client.GetPreSignedURLAsync(request);
        url = ReplaceInternalWithExternalUrl(url);

        _logger.LogInformation("Generated presigned upload URL for key={Key}", key);

        return url;
    }

    /// <inheritdoc />
    public async Task<bool> ObjectExistsAsync(
        string bucketName,
        string key,
        CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation(
                "Checking if object exists: bucket={Bucket}, key={Key}",
                bucketName, key);

            var request = new GetObjectMetadataRequest
            {
                BucketName = bucketName,
                Key = key
            };

            await _s3Client.GetObjectMetadataAsync(request, ct);

            _logger.LogInformation("Object exists: key={Key}", key);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.LogDebug(ex, "Object does not exist: key={Key}", key);
            return false;
        }
    }

    /// <inheritdoc />
    public async Task DeleteObjectAsync(
        string bucketName,
        string key,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Deleting object: bucket={Bucket}, key={Key}",
            bucketName, key);

        var request = new DeleteObjectRequest
        {
            BucketName = bucketName,
            Key = key
        };

        await _s3Client.DeleteObjectAsync(request, ct);

        _logger.LogInformation("Deleted object: key={Key}", key);
    }

    /// <inheritdoc />
    public async Task<int> DeletePrefixAsync(
        string bucketName,
        string prefix,
        CancellationToken ct = default)
    {
        // AWS S3 DeleteObjects API caps batches at 1000 keys. SeaweedFS supports
        // the same API surface, so we use the paginated listing + batched delete
        // pattern: list keys under the prefix, queue batches of 1000, and call
        // DeleteObjects until everything's gone.
        const int MaxKeysPerBatch = 1000;

        _logger.LogInformation(
            "Sweeping objects by prefix: bucket={Bucket}, prefix={Prefix}",
            bucketName, prefix);

        var totalDeleted = 0;
        string? continuationToken = null;

        do
        {
            var listRequest = new ListObjectsV2Request
            {
                BucketName = bucketName,
                Prefix = prefix,
                MaxKeys = MaxKeysPerBatch,
                ContinuationToken = continuationToken,
            };

            ListObjectsV2Response listResponse;
            try
            {
                listResponse = await _s3Client.ListObjectsV2Async(listRequest, ct);
            }
            catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogDebug(ex, "Bucket not found while sweeping prefix: bucket={Bucket}", bucketName);
                return totalDeleted;
            }

            if (listResponse.S3Objects == null || listResponse.S3Objects.Count == 0)
            {
                break;
            }

            var deleteRequest = new DeleteObjectsRequest
            {
                BucketName = bucketName,
                Quiet = true,
            };
            foreach (var obj in listResponse.S3Objects)
            {
                deleteRequest.AddKey(obj.Key);
            }

            await _s3Client.DeleteObjectsAsync(deleteRequest, ct);
            totalDeleted += listResponse.S3Objects.Count;

            _logger.LogInformation(
                "Swept batch: bucket={Bucket}, prefix={Prefix}, deletedThisBatch={Count}",
                bucketName, prefix, listResponse.S3Objects.Count);

            continuationToken = listResponse.IsTruncated == true ? listResponse.NextContinuationToken : null;
        }
        while (continuationToken != null);

        _logger.LogInformation(
            "Prefix sweep complete: bucket={Bucket}, prefix={Prefix}, totalDeleted={Total}",
            bucketName, prefix, totalDeleted);

        return totalDeleted;
    }

    /// <summary>
    /// Replaces the internal service URL with the external URL for browser access.
    /// This is needed when running in Docker where the internal URL (e.g., http://seaweedfs-s3:8333)
    /// is not accessible from browsers.
    /// Handles both http and https protocols since AWS SDK may generate either.
    /// </summary>
    internal string ReplaceInternalWithExternalUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(_settings.ServiceUrl))
            return url;

        var internalUri = new Uri(_settings.ServiceUrl);
        var externalUri = new Uri(_settings.GetEffectiveExternalUrl());

        var internalHostPort = internalUri.Host + (internalUri.IsDefaultPort ? "" : $":{internalUri.Port}");
        var externalHostPort = externalUri.Host + (externalUri.IsDefaultPort ? "" : $":{externalUri.Port}");

        if (string.Equals(internalHostPort, externalHostPort, StringComparison.OrdinalIgnoreCase))
            return url;

        _logger.LogDebug(
            "Replacing internal host {InternalHost} with external host {ExternalHost}",
            internalHostPort, externalHostPort);

        var originalUrl = url;

        // Replace the host:port portion
        url = url.Replace(internalHostPort, externalHostPort, StringComparison.OrdinalIgnoreCase);

        // If external URL is http, ensure we don't use https (common in local dev)
        if (externalUri.Scheme == "http" && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            url = "http://" + url.Substring("https://".Length);

        _logger.LogDebug("URL transformed from {OriginalUrl} to {NewUrl}", originalUrl, url);

        return url;
    }
}

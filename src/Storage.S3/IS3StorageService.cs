namespace Storage.S3;

/// <summary>
/// Abstraction for S3-compatible object storage operations.
/// Supports AWS S3, SeaweedFS, MinIO, and other S3-compatible providers.
/// </summary>
public interface IS3StorageService
{
    /// <summary>
    /// Uploads a stream to S3-compatible storage.
    /// </summary>
    /// <param name="bucketName">Target bucket name.</param>
    /// <param name="key">Object key (path within the bucket).</param>
    /// <param name="content">Stream containing the data to upload.</param>
    /// <param name="contentType">MIME type of the content (e.g., "application/zip").</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The ETag of the uploaded object.</returns>
    Task<string> UploadStreamAsync(
        string bucketName,
        string key,
        Stream content,
        string contentType,
        CancellationToken ct = default);

    /// <summary>
    /// Downloads an object from S3-compatible storage as a stream.
    /// The caller is responsible for disposing the returned stream.
    /// </summary>
    /// <param name="bucketName">Source bucket name.</param>
    /// <param name="key">Object key (path within the bucket).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A stream containing the object data.</returns>
    Task<Stream> DownloadStreamAsync(
        string bucketName,
        string key,
        CancellationToken ct = default);

    /// <summary>
    /// Generates a presigned URL for downloading an object.
    /// The URL includes the external service URL for browser accessibility.
    /// </summary>
    /// <param name="bucketName">Source bucket name.</param>
    /// <param name="key">Object key (path within the bucket).</param>
    /// <param name="expiry">How long the URL remains valid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A presigned download URL.</returns>
    Task<string> GeneratePresignedDownloadUrlAsync(
        string bucketName,
        string key,
        TimeSpan expiry,
        CancellationToken ct = default);

    /// <summary>
    /// Generates a presigned URL for uploading an object.
    /// The URL includes the external service URL for browser accessibility.
    /// </summary>
    /// <param name="bucketName">Target bucket name.</param>
    /// <param name="key">Object key (path within the bucket).</param>
    /// <param name="contentType">Expected MIME type of the upload.</param>
    /// <param name="expiry">How long the URL remains valid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A presigned upload URL.</returns>
    Task<string> GeneratePresignedUploadUrlAsync(
        string bucketName,
        string key,
        string contentType,
        TimeSpan expiry,
        CancellationToken ct = default);

    /// <summary>
    /// Checks whether an object exists in the specified bucket.
    /// </summary>
    /// <param name="bucketName">Bucket to check.</param>
    /// <param name="key">Object key to look for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True if the object exists, false otherwise.</returns>
    Task<bool> ObjectExistsAsync(
        string bucketName,
        string key,
        CancellationToken ct = default);

    /// <summary>
    /// Deletes an object from the specified bucket.
    /// Does not throw if the object does not exist.
    /// </summary>
    /// <param name="bucketName">Bucket containing the object.</param>
    /// <param name="key">Object key to delete.</param>
    /// <param name="ct">Cancellation token.</param>
    Task DeleteObjectAsync(
        string bucketName,
        string key,
        CancellationToken ct = default);

    /// <summary>
    /// Deletes every object under the given key prefix in the named bucket.
    /// Paginates internally via ListObjectsV2 + batched DeleteObjects
    /// (1000 keys per batch, the S3 API cap). Returns the total count deleted.
    /// Useful for sweeping test-run blobs by a single prefix in canary cleanup.
    /// Does not throw if the bucket does not exist (returns the count so far).
    /// </summary>
    /// <param name="bucketName">Bucket containing the objects.</param>
    /// <param name="prefix">Key prefix to sweep.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The total number of objects deleted.</returns>
    Task<int> DeletePrefixAsync(
        string bucketName,
        string prefix,
        CancellationToken ct = default);
}

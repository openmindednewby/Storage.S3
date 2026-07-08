using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using Moq;

namespace Storage.S3.Tests;

/// <summary>
/// Unit tests for the S3StorageService class.
/// </summary>
public sealed class S3StorageServiceTests
{
    private readonly Mock<IAmazonS3> _mockS3Client;
    private readonly StorageSettings _settings;
    private readonly Mock<ILogger<S3StorageService>> _mockLogger;
    private readonly S3StorageService _sut;

    public S3StorageServiceTests()
    {
        _mockS3Client = new Mock<IAmazonS3>();
        _settings = new StorageSettings
        {
            ServiceUrl = "http://seaweedfs-s3:8333",
            ExternalServiceUrl = "http://localhost:5013",
            AccessKey = "testkey",
            SecretKey = "testsecret"
        };
        _mockLogger = new Mock<ILogger<S3StorageService>>();
        _sut = new S3StorageService(_mockS3Client.Object, _settings, _mockLogger.Object);
    }

    [Fact]
    public async Task UploadStreamAsync_WhenCalled_ReturnsETag()
    {
        // Arrange
        var expectedETag = "\"abc123\"";
        _mockS3Client
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PutObjectResponse { ETag = expectedETag });

        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });

        // Act
        var result = await _sut.UploadStreamAsync("test-bucket", "test/key.zip", stream, "application/zip");

        // Assert
        Assert.Equal(expectedETag, result);
        _mockS3Client.Verify(
            c => c.PutObjectAsync(
                It.Is<PutObjectRequest>(r =>
                    r.BucketName == "test-bucket" &&
                    r.Key == "test/key.zip" &&
                    r.ContentType == "application/zip"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DownloadStreamAsync_WhenCalled_ReturnsResponseStream()
    {
        // Arrange
        var expectedData = new byte[] { 1, 2, 3, 4, 5 };
        var responseStream = new MemoryStream(expectedData);

        // GetObjectResponse.ResponseStream is non-virtual, so create a real instance
        var response = new GetObjectResponse { ResponseStream = responseStream };

        _mockS3Client
            .Setup(c => c.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

        // Act
        var result = await _sut.DownloadStreamAsync("test-bucket", "test/key.zip");

        // Assert
        Assert.NotNull(result);
        using var ms = new MemoryStream();
        await result.CopyToAsync(ms);
        Assert.Equal(expectedData, ms.ToArray());
    }

    [Fact]
    public async Task GeneratePresignedDownloadUrlAsync_WhenCalled_ReturnsUrl()
    {
        // Arrange
        var internalUrl = "http://seaweedfs-s3:8333/test-bucket/key?X-Amz-Signature=abc";
        _mockS3Client
            .Setup(c => c.GetPreSignedURLAsync(It.IsAny<GetPreSignedUrlRequest>()))
            .ReturnsAsync(internalUrl);

        // Act
        var result = await _sut.GeneratePresignedDownloadUrlAsync(
            "test-bucket", "key", TimeSpan.FromMinutes(15));

        // Assert -- URL should be rewritten to external
        Assert.Contains("localhost:5013", result);
        Assert.DoesNotContain("seaweedfs-s3:8333", result);
    }

    [Fact]
    public async Task GeneratePresignedUploadUrlAsync_WhenCalled_ReturnsRewrittenUrl()
    {
        // Arrange
        var internalUrl = "http://seaweedfs-s3:8333/test-bucket/key?X-Amz-Signature=abc";
        _mockS3Client
            .Setup(c => c.GetPreSignedURLAsync(It.IsAny<GetPreSignedUrlRequest>()))
            .ReturnsAsync(internalUrl);

        // Act
        var result = await _sut.GeneratePresignedUploadUrlAsync(
            "test-bucket", "key", "application/zip", TimeSpan.FromMinutes(30));

        // Assert
        Assert.Contains("localhost:5013", result);
        Assert.DoesNotContain("seaweedfs-s3:8333", result);
    }

    [Fact]
    public async Task ObjectExistsAsync_WhenObjectExists_ReturnsTrue()
    {
        // Arrange
        _mockS3Client
            .Setup(c => c.GetObjectMetadataAsync(It.IsAny<GetObjectMetadataRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetObjectMetadataResponse());

        // Act
        var result = await _sut.ObjectExistsAsync("test-bucket", "existing-key");

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task ObjectExistsAsync_WhenObjectDoesNotExist_ReturnsFalse()
    {
        // Arrange
        _mockS3Client
            .Setup(c => c.GetObjectMetadataAsync(It.IsAny<GetObjectMetadataRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("NotFound") { StatusCode = HttpStatusCode.NotFound });

        // Act
        var result = await _sut.ObjectExistsAsync("test-bucket", "missing-key");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task DeleteObjectAsync_WhenCalled_InvokesS3Client()
    {
        // Arrange
        _mockS3Client
            .Setup(c => c.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteObjectResponse());

        // Act
        await _sut.DeleteObjectAsync("test-bucket", "key-to-delete");

        // Assert
        _mockS3Client.Verify(
            c => c.DeleteObjectAsync(
                It.Is<DeleteObjectRequest>(r =>
                    r.BucketName == "test-bucket" &&
                    r.Key == "key-to-delete"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void ReplaceInternalWithExternalUrl_WhenUrlsMatch_ReturnsOriginal()
    {
        // Arrange
        var settings = new StorageSettings
        {
            ServiceUrl = "http://localhost:5013",
            ExternalServiceUrl = "http://localhost:5013"
        };
        var sut = new S3StorageService(_mockS3Client.Object, settings, _mockLogger.Object);
        var url = "http://localhost:5013/bucket/key?sig=abc";

        // Act
        var result = sut.ReplaceInternalWithExternalUrl(url);

        // Assert
        Assert.Equal(url, result);
    }

    [Fact]
    public void ReplaceInternalWithExternalUrl_WhenDifferent_ReplacesHostPort()
    {
        // Arrange -- uses default _sut with different internal/external
        var url = "http://seaweedfs-s3:8333/bucket/key?sig=abc";

        // Act
        var result = _sut.ReplaceInternalWithExternalUrl(url);

        // Assert
        Assert.Equal("http://localhost:5013/bucket/key?sig=abc", result);
    }

    [Fact]
    public void ReplaceInternalWithExternalUrl_WhenHttpsAndExternalIsHttp_ConvertsToHttp()
    {
        // Arrange
        var url = "https://seaweedfs-s3:8333/bucket/key?sig=abc";

        // Act
        var result = _sut.ReplaceInternalWithExternalUrl(url);

        // Assert
        Assert.StartsWith("http://", result);
        Assert.Contains("localhost:5013", result);
    }

    [Fact]
    public void ReplaceInternalWithExternalUrl_WhenNoExternalSet_FallsBackToServiceUrl()
    {
        // Arrange
        var settings = new StorageSettings
        {
            ServiceUrl = "http://seaweedfs-s3:8333",
            ExternalServiceUrl = ""
        };
        var sut = new S3StorageService(_mockS3Client.Object, settings, _mockLogger.Object);
        var url = "http://seaweedfs-s3:8333/bucket/key?sig=abc";

        // Act
        var result = sut.ReplaceInternalWithExternalUrl(url);

        // Assert -- same host, no replacement
        Assert.Equal(url, result);
    }

    [Fact]
    public void ReplaceInternalWithExternalUrl_WhenServiceUrlEmpty_ReturnsOriginal()
    {
        // Arrange
        var settings = new StorageSettings { ServiceUrl = "" };
        var sut = new S3StorageService(_mockS3Client.Object, settings, _mockLogger.Object);
        var url = "http://example.com/bucket/key";

        // Act
        var result = sut.ReplaceInternalWithExternalUrl(url);

        // Assert
        Assert.Equal(url, result);
    }

    [Fact]
    public void StorageSettings_DefaultValues_AreCorrect()
    {
        // Arrange & Act
        var settings = new StorageSettings();

        // Assert
        Assert.Equal(string.Empty, settings.ServiceUrl);
        Assert.Equal(string.Empty, settings.ExternalServiceUrl);
        Assert.Equal(string.Empty, settings.AccessKey);
        Assert.Equal(string.Empty, settings.SecretKey);
        Assert.Equal("us-east-1", settings.Region);
    }

    [Fact]
    public void StorageSettings_GetEffectiveExternalUrl_WhenExternalSet_ReturnsExternal()
    {
        // Arrange
        var settings = new StorageSettings
        {
            ServiceUrl = "http://internal:8333",
            ExternalServiceUrl = "http://external:5013"
        };

        // Act
        var result = settings.GetEffectiveExternalUrl();

        // Assert
        Assert.Equal("http://external:5013", result);
    }

    [Fact]
    public void StorageSettings_GetEffectiveExternalUrl_WhenExternalNotSet_ReturnsServiceUrl()
    {
        // Arrange
        var settings = new StorageSettings
        {
            ServiceUrl = "http://internal:8333",
            ExternalServiceUrl = ""
        };

        // Act
        var result = settings.GetEffectiveExternalUrl();

        // Assert
        Assert.Equal("http://internal:8333", result);
    }

    [Fact]
    public void StorageSettings_BucketDefaults_AreEmpty()
    {
        // Arrange & Act
        var settings = new StorageSettings();

        // Assert
        Assert.Equal(string.Empty, settings.PublicBucket);
        Assert.Equal(string.Empty, settings.PrivateBucket);
        Assert.Equal(string.Empty, settings.StagingBucket);
    }

    [Fact]
    public async Task UploadStreamAsync_DoesNotAutoCloseCallerStream()
    {
        // Arrange
        _mockS3Client
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PutObjectResponse { ETag = "\"x\"" });

        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });

        // Act
        await _sut.UploadStreamAsync("test-bucket", "test/key.zip", stream, "application/zip");

        // Assert -- the SDK must not own a stream it didn't create
        _mockS3Client.Verify(
            c => c.PutObjectAsync(
                It.Is<PutObjectRequest>(r => !r.AutoCloseStream),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeletePrefixAsync_WhenNoObjects_ReturnsZero()
    {
        // Arrange
        _mockS3Client
            .Setup(c => c.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListObjectsV2Response { S3Objects = new List<S3Object>(), IsTruncated = false });

        // Act
        var result = await _sut.DeletePrefixAsync("test-bucket", "e2ec-abc12345-/");

        // Assert
        Assert.Equal(0, result);
        _mockS3Client.Verify(
            c => c.DeleteObjectsAsync(It.IsAny<DeleteObjectsRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeletePrefixAsync_SingleBatch_DeletesAndReturnsCount()
    {
        // Arrange
        var objects = new List<S3Object>
        {
            new() { Key = "e2ec-abc12345-/a.jpg" },
            new() { Key = "e2ec-abc12345-/b.jpg" },
        };
        _mockS3Client
            .Setup(c => c.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListObjectsV2Response { S3Objects = objects, IsTruncated = false });
        _mockS3Client
            .Setup(c => c.DeleteObjectsAsync(It.IsAny<DeleteObjectsRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteObjectsResponse());

        // Act
        var result = await _sut.DeletePrefixAsync("test-bucket", "e2ec-abc12345-/");

        // Assert
        Assert.Equal(2, result);
        _mockS3Client.Verify(
            c => c.DeleteObjectsAsync(
                It.Is<DeleteObjectsRequest>(r => r.BucketName == "test-bucket"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeletePrefixAsync_WhenBucketNotFound_ReturnsZero()
    {
        // Arrange
        _mockS3Client
            .Setup(c => c.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("no bucket") { StatusCode = HttpStatusCode.NotFound });

        // Act
        var result = await _sut.DeletePrefixAsync("missing-bucket", "e2ec-abc12345-/");

        // Assert
        Assert.Equal(0, result);
    }
}

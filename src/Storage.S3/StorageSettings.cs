namespace Storage.S3;

/// <summary>
/// Configuration settings for S3-compatible storage.
/// Bind from the "Storage" configuration section.
/// </summary>
public sealed class StorageSettings
{
    /// <summary>
    /// Configuration section name for binding.
    /// </summary>
    public const string SectionName = "Storage";

    /// <summary>
    /// Internal S3 endpoint URL used by backend services.
    /// In Docker, this is typically the container-internal URL (e.g., http://seaweedfs-s3:8333).
    /// </summary>
    public string ServiceUrl { get; set; } = string.Empty;

    /// <summary>
    /// External S3 endpoint URL for browser-accessible presigned URLs.
    /// In Docker, this is the host-mapped URL (e.g., http://localhost:5013).
    /// If not set, defaults to ServiceUrl.
    /// </summary>
    public string ExternalServiceUrl { get; set; } = string.Empty;

    /// <summary>
    /// S3 access key for authentication.
    /// </summary>
    public string AccessKey { get; set; } = string.Empty;

    /// <summary>
    /// S3 secret key for authentication.
    /// </summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>
    /// S3 region. Defaults to "us-east-1".
    /// </summary>
    public string Region { get; set; } = "us-east-1";

    /// <summary>
    /// Optional named bucket for publicly readable objects. Consumers that
    /// segregate objects by visibility bind this from config; left empty when
    /// a single bucket (passed per-call) is sufficient.
    /// </summary>
    public string PublicBucket { get; set; } = string.Empty;

    /// <summary>
    /// Optional named bucket for private/owner-only objects.
    /// </summary>
    public string PrivateBucket { get; set; } = string.Empty;

    /// <summary>
    /// Optional named bucket for staging/in-progress objects.
    /// </summary>
    public string StagingBucket { get; set; } = string.Empty;

    /// <summary>
    /// Gets the effective external URL for presigned URLs.
    /// Falls back to ServiceUrl if ExternalServiceUrl is not set.
    /// </summary>
    public string GetEffectiveExternalUrl() =>
        string.IsNullOrWhiteSpace(ExternalServiceUrl) ? ServiceUrl : ExternalServiceUrl;
}

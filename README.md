# Storage.S3

S3-compatible object storage abstraction for .NET services. Supports AWS S3, SeaweedFS, MinIO, and other S3-compatible providers.

## Features

- Upload and download streams
- Presigned upload and download URLs
- Object existence checks and deletion
- Internal-to-external URL rewriting for Docker environments
- DI registration via extension method

## Quick Start

### 1. Install

```bash
dotnet add package Storage.S3
```

### 2. Configure

Add to `appsettings.json`:

```json
{
  "Storage": {
    "ServiceUrl": "http://seaweedfs-s3:8333",
    "ExternalServiceUrl": "http://localhost:5013",
    "AccessKey": "admin",
    "SecretKey": "admin",
    "Region": "us-east-1"
  }
}
```

### 3. Register

```csharp
using Storage.S3;

builder.Services.AddS3Storage(builder.Configuration);
```

### 4. Use

```csharp
public class MyService(IS3StorageService storage)
{
    public async Task UploadAsync(Stream content, CancellationToken ct)
    {
        await storage.UploadStreamAsync("my-bucket", "path/to/file.zip", content, "application/zip", ct);
    }

    public async Task<string> GetDownloadUrlAsync(CancellationToken ct)
    {
        return await storage.GeneratePresignedDownloadUrlAsync("my-bucket", "path/to/file.zip", TimeSpan.FromMinutes(15), ct);
    }
}
```

## API Reference

### IS3StorageService

| Method | Description |
|--------|-------------|
| `UploadStreamAsync` | Uploads a stream to S3 |
| `DownloadStreamAsync` | Downloads an object as a stream |
| `GeneratePresignedDownloadUrlAsync` | Generates a time-limited download URL |
| `GeneratePresignedUploadUrlAsync` | Generates a time-limited upload URL |
| `ObjectExistsAsync` | Checks if an object exists |
| `DeleteObjectAsync` | Deletes an object |

### StorageSettings

| Property | Default | Description |
|----------|---------|-------------|
| `ServiceUrl` | `""` | Internal S3 endpoint (e.g., `http://seaweedfs-s3:8333`) |
| `ExternalServiceUrl` | `""` | External S3 endpoint for browser-accessible URLs |
| `AccessKey` | `""` | S3 access key |
| `SecretKey` | `""` | S3 secret key |
| `Region` | `"us-east-1"` | S3 region |

## License

MIT

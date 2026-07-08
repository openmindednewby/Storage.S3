using Amazon.S3;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Storage.S3;

/// <summary>
/// Extension methods for registering S3 storage services in the DI container.
/// </summary>
public static class S3ServiceExtensions
{
    /// <summary>
    /// Registers <see cref="IS3StorageService"/> and its dependencies.
    /// Reads configuration from the "Storage" section.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Application configuration containing the "Storage" section.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddS3Storage(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var settings = configuration
            .GetSection(StorageSettings.SectionName)
            .Get<StorageSettings>() ?? new StorageSettings();

        services.AddSingleton(settings);

        services.AddSingleton<IAmazonS3>(sp =>
        {
            var storageSettings = sp.GetRequiredService<StorageSettings>();

            var config = new AmazonS3Config
            {
                ServiceURL = storageSettings.ServiceUrl,
                ForcePathStyle = true,
                UseHttp = storageSettings.ServiceUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            };

            return new AmazonS3Client(
                storageSettings.AccessKey,
                storageSettings.SecretKey,
                config);
        });

        services.AddSingleton<IS3StorageService, S3StorageService>();

        return services;
    }
}

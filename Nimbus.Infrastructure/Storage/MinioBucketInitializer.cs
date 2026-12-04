using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nimbus.Domain.Settings;

namespace Nimbus.Infrastructure.Storage;

/// <summary>
/// Tạo bucket khi app khởi động nếu chưa có. Chạy nền và retry cho tới khi MinIO sẵn sàng,
/// nên không chặn app khởi động (vd: container API lên trước MinIO).
/// </summary>
public sealed class MinioBucketInitializer(
    IObjectStorage storage,
    IOptions<MinioSettings> options,
    ILogger<MinioBucketInitializer> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(3);
    private const int MaxAttempts = 100;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var bucket = options.Value.BucketName;

        for (var attempt = 1; attempt <= MaxAttempts && !stoppingToken.IsCancellationRequested; attempt++)
        {
            try
            {
                await storage.EnsureBucketExistsAsync(bucket, stoppingToken);
                logger.LogInformation("MinIO bucket {Bucket} is ready", bucket);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning("Could not ensure MinIO bucket {Bucket} (attempt {Attempt}/{Max}): {Message}",
                    bucket, attempt, MaxAttempts, ex.Message);
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }

        logger.LogError("Giving up ensuring MinIO bucket {Bucket}", bucket);
    }
}

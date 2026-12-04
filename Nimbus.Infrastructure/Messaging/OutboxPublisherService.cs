using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nimbus.Domain.Repositories.Interfaces;
using Nimbus.Domain.Settings;

namespace Nimbus.Infrastructure.Messaging;

/// <summary>
/// Đọc bảng outbox_messages và publish lên RabbitMQ (at-least-once).
/// Lỗi thì retry với exponential backoff (tối đa 5 phút / lần).
/// </summary>
public sealed class OutboxPublisherService(
    IServiceScopeFactory scopeFactory,
    IRabbitMqClient rabbitMqClient,
    IOptions<RabbitMqSettings> options,
    ILogger<OutboxPublisherService> logger) : BackgroundService
{
    private readonly RabbitMqSettings _settings = options.Value;
    private DateTime _nextCleanupAt = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, _settings.OutboxPollIntervalSeconds));
        logger.LogInformation("Outbox publisher started");

        while (!stoppingToken.IsCancellationRequested)
        {
            var published = 0;
            try
            {
                published = await PublishBatchAsync(stoppingToken);
                await CleanupIfDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Outbox publisher loop failed");
            }

            // Còn nhiều message thì chạy tiếp ngay, không thì chờ
            if (published < _settings.OutboxBatchSize)
            {
                try { await Task.Delay(interval, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private async Task<int> PublishBatchAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repositoryManager = scope.ServiceProvider.GetRequiredService<IRepositoryManager>();

        var messages = await repositoryManager.OutboxMessage.GetPendingAsync(_settings.OutboxBatchSize, _settings.OutboxMaxAttempts, ct);
        var published = 0;

        foreach (var message in messages)
        {
            try
            {
                await rabbitMqClient.PublishAsync(message.Exchange, message.RoutingKey, Encoding.UTF8.GetBytes(message.Payload),
                    message.Queue, new PublishProperties { MessageId = message.Id.ToString(), Type = message.EventType }, ct);

                message.ProcessedAt = DateTime.UtcNow;
                message.LastError = null;
                await repositoryManager.SaveChangesAsync(ct);
                published++;

                logger.LogInformation("Published {EventType} {MessageId} to {Exchange}/{RoutingKey}",
                    message.EventType, message.Id, message.Exchange, message.RoutingKey);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                message.Attempts++;
                message.LastError = Truncate(ex.Message, 2000);
                message.NextAttemptAt = DateTime.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, message.Attempts)));
                await repositoryManager.SaveChangesAsync(CancellationToken.None);

                if (message.Attempts >= _settings.OutboxMaxAttempts)
                    logger.LogError(ex, "Outbox message {MessageId} reached max attempts ({Attempts}), giving up", message.Id, message.Attempts);
                else
                    logger.LogWarning("Publish {MessageId} failed (attempt {Attempts}): {Error}. Retry at {NextAttemptAt:O}",
                        message.Id, message.Attempts, ex.Message, message.NextAttemptAt);

                // Broker lỗi thì các message sau cũng sẽ lỗi -> dừng batch này
                break;
            }
        }

        return published;
    }

    private async Task CleanupIfDueAsync(CancellationToken ct)
    {
        if (DateTime.UtcNow < _nextCleanupAt) return;
        _nextCleanupAt = DateTime.UtcNow.AddHours(1);

        await using var scope = scopeFactory.CreateAsyncScope();
        var repositoryManager = scope.ServiceProvider.GetRequiredService<IRepositoryManager>();
        var deleted = await repositoryManager.OutboxMessage.DeleteProcessedBeforeAsync(
            DateTime.UtcNow.AddDays(-_settings.OutboxRetentionDays), ct);
        if (deleted > 0) logger.LogInformation("Deleted {Count} processed outbox messages", deleted);
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}

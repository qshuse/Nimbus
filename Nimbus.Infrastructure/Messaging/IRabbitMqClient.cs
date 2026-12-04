using System.Text.Json;
using Nimbus.Domain.Constants;

namespace Nimbus.Infrastructure.Messaging;

/// <summary>
/// Client RabbitMQ dùng chung toàn app: quản lý 1 connection (tự mở khi cần, tự reconnect),
/// publish / consume theo exchange, routing key, queue truyền vào (enum hoặc string).
/// <para>
/// Topology tự khai báo khi dùng lần đầu (cache theo connection):
/// exchange (topic) → queue (quorum, delivery-limit) → dead-letter "{exchange}.dlx" → "{queue}.dlq".
/// </para>
/// </summary>
public interface IRabbitMqClient
{
    bool IsConnected { get; }

    /// <summary>Mở connection (idempotent). Các hàm khác tự gọi nên thường không cần gọi tay.</summary>
    Task ConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>Huỷ tất cả subscription và đóng connection.</summary>
    Task CloseAsync(CancellationToken cancellationToken = default);

    /// <summary>Khai báo exchange + queue + DLX + DLQ + binding (idempotent, cache theo connection).</summary>
    Task EnsureQueueAsync(string exchange, string queue, string routingKey, CancellationToken cancellationToken = default);

    // ---------------- Publish ----------------

    /// <summary>
    /// Serialize <paramref name="message"/> sang JSON (snake_case) và publish.
    /// Truyền <paramref name="queue"/> để đảm bảo queue tồn tại và đã bind (message không bị mất khi consumer chưa chạy).
    /// </summary>
    Task PublishAsync<T>(
        RabbitExchange exchange,
        RabbitRoutingKey routingKey,
        T message,
        RabbitQueue? queue = null,
        PublishProperties? properties = null,
        CancellationToken cancellationToken = default);

    /// <summary>Publish raw bytes; chờ broker xác nhận. Throw nếu không route được vào queue nào.</summary>
    Task PublishAsync(
        string exchange,
        string routingKey,
        ReadOnlyMemory<byte> body,
        string? queue = null,
        PublishProperties? properties = null,
        CancellationToken cancellationToken = default);

    // ---------------- Consume ----------------

    /// <summary>
    /// Consume và deserialize JSON sang <typeparamref name="T"/>. Handler xong thì ack;
    /// throw thì retry <see cref="ConsumeOptions.MaxAttempts"/> lần rồi chuyển vào "{queue}.dlq".
    /// Dispose giá trị trả về để huỷ subscription.
    /// </summary>
    Task<IAsyncDisposable> SubscribeAsync<T>(
        RabbitExchange exchange,
        RabbitQueue queue,
        RabbitRoutingKey routingKey,
        Func<T, RabbitMqMessage, CancellationToken, Task> handler,
        ConsumeOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>Consume raw message.</summary>
    Task<IAsyncDisposable> SubscribeAsync(
        string exchange,
        string queue,
        string routingKey,
        Func<RabbitMqMessage, CancellationToken, Task> handler,
        ConsumeOptions? options = null,
        CancellationToken cancellationToken = default);
}

public sealed record PublishProperties
{
    public string? MessageId { get; init; }
    public string? Type { get; init; }
    public string? CorrelationId { get; init; }
    public string ContentType { get; init; } = "application/json";
    public bool Persistent { get; init; } = true;
    public IDictionary<string, object?>? Headers { get; init; }
}

public sealed record ConsumeOptions
{
    /// <summary>Số message tối đa đang xử lý cùng lúc trên subscription.</summary>
    public ushort PrefetchCount { get; init; } = 10;

    /// <summary>Số lần thử handler trước khi chuyển message vào dead-letter queue.</summary>
    public int MaxAttempts { get; init; } = 3;

    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(1);
}

public sealed record RabbitMqMessage(
    string Exchange,
    string RoutingKey,
    string? MessageId,
    string? Type,
    bool Redelivered,
    IReadOnlyDictionary<string, object?>? Headers,
    ReadOnlyMemory<byte> Body)
{
    public T? Deserialize<T>(JsonSerializerOptions? options = null)
        => JsonSerializer.Deserialize<T>(Body.Span, options ?? RabbitMqClient.DefaultJsonOptions);
}

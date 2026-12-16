using System.Text.Json;
using Nimbus.Domain.Constants;

namespace Nimbus.Infrastructure.Messaging;

public interface IRabbitMqClient
{
    bool IsConnected { get; }

    Task ConnectAsync(CancellationToken cancellationToken = default);

    Task CloseAsync(CancellationToken cancellationToken = default);

    Task EnsureQueueAsync(string exchange, string queue, string routingKey, CancellationToken cancellationToken = default);


    Task PublishAsync<T>(
        RabbitExchange exchange,
        RabbitRoutingKey routingKey,
        T message,
        RabbitQueue? queue = null,
        PublishProperties? properties = null,
        CancellationToken cancellationToken = default);

    Task PublishAsync(
        string exchange,
        string routingKey,
        ReadOnlyMemory<byte> body,
        string? queue = null,
        PublishProperties? properties = null,
        CancellationToken cancellationToken = default);


    Task<IAsyncDisposable> SubscribeAsync<T>(
        RabbitExchange exchange,
        RabbitQueue queue,
        RabbitRoutingKey routingKey,
        Func<T, RabbitMqMessage, CancellationToken, Task> handler,
        ConsumeOptions? options = null,
        CancellationToken cancellationToken = default);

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
    public ushort PrefetchCount { get; init; } = 10;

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

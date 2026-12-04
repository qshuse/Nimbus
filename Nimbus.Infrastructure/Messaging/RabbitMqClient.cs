using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Settings;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Nimbus.Infrastructure.Messaging;

/// <summary>
/// Implementation <see cref="IRabbitMqClient"/> (singleton):
/// <list type="bullet">
/// <item>1 connection dùng chung, mở lazy, tự recovery (connection + topology + consumer) khi mất kết nối.</item>
/// <item>1 channel publish có publisher confirm, dùng tuần tự qua lock (channel không thread-safe khi publish đồng thời).</item>
/// <item>Mỗi subscription có channel riêng.</item>
/// <item>Topology khai báo theo tham số khi dùng lần đầu, cache theo connection.</item>
/// </list>
/// </summary>
public sealed class RabbitMqClient : IRabbitMqClient, IAsyncDisposable
{
    /// <summary>JSON snake_case, enum dạng string – thống nhất với consumer Python.</summary>
    public static readonly JsonSerializerOptions DefaultJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly RabbitMqSettings _settings;
    private readonly ILogger<RabbitMqClient> _logger;
    private readonly ConnectionFactory _factory;

    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private readonly SemaphoreSlim _publishLock = new(1, 1);
    private readonly SemaphoreSlim _declareLock = new(1, 1);
    private readonly ConcurrentDictionary<string, byte> _declared = new();
    private readonly ConcurrentDictionary<Guid, Subscription> _subscriptions = new();

    private IConnection? _connection;
    private IChannel? _publishChannel;
    private bool _disposed;

    public RabbitMqClient(IOptions<RabbitMqSettings> options, ILogger<RabbitMqClient> logger)
    {
        _settings = options.Value;
        _logger = logger;
        _factory = new ConnectionFactory
        {
            HostName = _settings.HostName,
            Port = _settings.Port,
            UserName = _settings.UserName,
            Password = _settings.Password,
            VirtualHost = _settings.VirtualHost,
            ClientProvidedName = "nimbus-api",
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
        };
    }

    public bool IsConnected => _connection is { IsOpen: true };

    #region Connection

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
        => await GetConnectionAsync(cancellationToken);

    private async Task<IConnection> GetConnectionAsync(CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_connection is { IsOpen: true }) return _connection;

        await _connectionLock.WaitAsync(ct);
        try
        {
            if (_connection is { IsOpen: true }) return _connection;

            if (_connection is not null) await SafeDisposeAsync(_connection);
            _connection = await _factory.CreateConnectionAsync(ct);
            _declared.Clear(); // connection mới -> khai báo lại topology khi dùng
            _logger.LogInformation("Connected to RabbitMQ {Host}:{Port}{VHost}", _settings.HostName, _settings.Port, _settings.VirtualHost);
            return _connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async Task CloseAsync(CancellationToken cancellationToken = default)
    {
        foreach (var subscription in _subscriptions.Values)
            await subscription.DisposeAsync();

        await _publishLock.WaitAsync(cancellationToken);
        try
        {
            if (_publishChannel is not null) await SafeDisposeAsync(_publishChannel);
            _publishChannel = null;
        }
        finally
        {
            _publishLock.Release();
        }

        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is not null)
            {
                try { await _connection.CloseAsync(cancellationToken); }
                catch (Exception ex) { _logger.LogDebug(ex, "Error closing RabbitMQ connection"); }
                await SafeDisposeAsync(_connection);
                _connection = null;
                _declared.Clear();
                _logger.LogInformation("RabbitMQ connection closed");
            }
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    #endregion

    #region Topology

    /// <summary>
    /// exchange (topic) --routingKey--> queue (quorum, x-delivery-limit)
    ///   --dead-letter--> "{exchange}.dlx" (direct) --routingKey--> "{queue}.dlq"
    /// </summary>
    public async Task EnsureQueueAsync(string exchange, string queue, string routingKey, CancellationToken cancellationToken = default)
    {
        var key = $"{exchange}|{queue}|{routingKey}";
        if (_declared.ContainsKey(key) && IsConnected) return;

        await _declareLock.WaitAsync(cancellationToken);
        try
        {
            var connection = await GetConnectionAsync(cancellationToken);
            if (_declared.ContainsKey(key)) return;

            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
            var dlx = RabbitMqNames.DeadLetterExchange(exchange);
            var dlq = RabbitMqNames.DeadLetterQueue(queue);
            // Queue upload hiện nhận cả event delete; cố định dead-letter key để queue
            // có cùng arguments bất kể routing key nào được publish trước.
            var deadLetterRoutingKey = queue == RabbitQueue.FileUploaded.ToName()
                ? RabbitRoutingKey.FileUploaded.ToName()
                : routingKey;

            await channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, autoDelete: false,
                cancellationToken: cancellationToken);
            await channel.ExchangeDeclareAsync(dlx, ExchangeType.Direct, durable: true, autoDelete: false,
                cancellationToken: cancellationToken);

            await channel.QueueDeclareAsync(dlq, durable: true, exclusive: false, autoDelete: false,
                arguments: new Dictionary<string, object?> { ["x-queue-type"] = "quorum" }, cancellationToken: cancellationToken);
            await channel.QueueBindAsync(dlq, dlx, deadLetterRoutingKey, cancellationToken: cancellationToken);

            await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false,
                arguments: new Dictionary<string, object?>
                {
                    ["x-queue-type"] = "quorum",
                    ["x-delivery-limit"] = _settings.DeliveryLimit,
                    ["x-dead-letter-exchange"] = dlx,
                    ["x-dead-letter-routing-key"] = deadLetterRoutingKey,
                },
                cancellationToken: cancellationToken);
            await channel.QueueBindAsync(queue, exchange, routingKey, cancellationToken: cancellationToken);

            _declared[key] = 0;
            _logger.LogInformation("Declared {Exchange} --{RoutingKey}--> {Queue} (DLQ {Dlq})", exchange, routingKey, queue, dlq);
        }
        finally
        {
            _declareLock.Release();
        }
    }

    #endregion

    #region Publish

    public Task PublishAsync<T>(
        RabbitExchange exchange,
        RabbitRoutingKey routingKey,
        T message,
        RabbitQueue? queue = null,
        PublishProperties? properties = null,
        CancellationToken cancellationToken = default)
        => PublishAsync(
            exchange.ToName(),
            routingKey.ToName(),
            JsonSerializer.SerializeToUtf8Bytes(message, DefaultJsonOptions),
            queue?.ToName(),
            properties,
            cancellationToken);

    public async Task PublishAsync(
        string exchange,
        string routingKey,
        ReadOnlyMemory<byte> body,
        string? queue = null,
        PublishProperties? properties = null,
        CancellationToken cancellationToken = default)
    {
        if (queue is not null)
            await EnsureQueueAsync(exchange, queue, routingKey, cancellationToken);

        properties ??= new PublishProperties();

        await _publishLock.WaitAsync(cancellationToken);
        try
        {
            var channel = await GetPublishChannelAsync(cancellationToken);
            var basicProperties = new BasicProperties
            {
                Persistent = properties.Persistent,
                ContentType = properties.ContentType,
                ContentEncoding = "utf-8",
                MessageId = properties.MessageId ?? Guid.CreateVersion7().ToString(),
                Type = properties.Type ?? routingKey,
                CorrelationId = properties.CorrelationId,
                AppId = "nimbus-api",
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
                Headers = properties.Headers,
            };

            // mandatory: không route được vào queue nào -> throw thay vì mất message.
            // Channel bật publisher confirm tracking -> await tới khi broker ack (nack/return -> exception).
            await channel.BasicPublishAsync(exchange, routingKey, mandatory: true, basicProperties: basicProperties,
                body: body, cancellationToken: cancellationToken);
        }
        catch
        {
            // Channel có thể đã hỏng -> tạo lại ở lần publish sau
            if (_publishChannel is not null) await SafeDisposeAsync(_publishChannel);
            _publishChannel = null;
            throw;
        }
        finally
        {
            _publishLock.Release();
        }
    }

    /// <summary>Gọi trong <see cref="_publishLock"/>.</summary>
    private async Task<IChannel> GetPublishChannelAsync(CancellationToken ct)
    {
        if (_publishChannel is { IsOpen: true }) return _publishChannel;

        if (_publishChannel is not null) await SafeDisposeAsync(_publishChannel);
        var connection = await GetConnectionAsync(ct);
        _publishChannel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        return _publishChannel;
    }

    #endregion

    #region Subscribe

    public Task<IAsyncDisposable> SubscribeAsync<T>(
        RabbitExchange exchange,
        RabbitQueue queue,
        RabbitRoutingKey routingKey,
        Func<T, RabbitMqMessage, CancellationToken, Task> handler,
        ConsumeOptions? options = null,
        CancellationToken cancellationToken = default)
        => SubscribeAsync(
            exchange.ToName(),
            queue.ToName(),
            routingKey.ToName(),
            (message, ct) => handler(
                message.Deserialize<T>() ?? throw new InvalidDataException($"Message {message.MessageId} has empty body."),
                message, ct),
            options,
            cancellationToken);

    public async Task<IAsyncDisposable> SubscribeAsync(
        string exchange,
        string queue,
        string routingKey,
        Func<RabbitMqMessage, CancellationToken, Task> handler,
        ConsumeOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new ConsumeOptions();
        await EnsureQueueAsync(exchange, queue, routingKey, cancellationToken);

        var connection = await GetConnectionAsync(cancellationToken);
        var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        try
        {
            await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: options.PrefetchCount, global: false,
                cancellationToken: cancellationToken);

            var subscription = new Subscription(this, channel, queue);
            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.ReceivedAsync += (_, args) => HandleDeliveryAsync(channel, queue, args, handler, options, subscription.Token);

            subscription.ConsumerTag = await channel.BasicConsumeAsync(queue, autoAck: false, consumer,
                cancellationToken: cancellationToken);
            _subscriptions[subscription.Id] = subscription;

            _logger.LogInformation("Subscribed to queue {Queue} (exchange {Exchange}, routing key {RoutingKey})",
                queue, exchange, routingKey);
            return subscription;
        }
        catch
        {
            await SafeDisposeAsync(channel);
            throw;
        }
    }

    private async Task HandleDeliveryAsync(
        IChannel channel,
        string queue,
        BasicDeliverEventArgs args,
        Func<RabbitMqMessage, CancellationToken, Task> handler,
        ConsumeOptions options,
        CancellationToken ct)
    {
        // Body chỉ hợp lệ trong lúc xử lý event -> copy ra
        var message = new RabbitMqMessage(
            args.Exchange,
            args.RoutingKey,
            args.BasicProperties.MessageId,
            args.BasicProperties.Type,
            args.Redelivered,
            args.BasicProperties.Headers?.AsReadOnly(),
            args.Body.ToArray());

        for (var attempt = 1; attempt <= options.MaxAttempts; attempt++)
        {
            try
            {
                await handler(message, ct);
                await channel.BasicAckAsync(args.DeliveryTag, multiple: false, ct);
                return;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // Đang dừng subscription -> trả message về queue cho lần sau
                await TryNackAsync(channel, args.DeliveryTag, requeue: true);
                return;
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException)
            {
                // Message sai định dạng: retry vô ích
                _logger.LogError(ex, "Invalid message {MessageId} from {Queue}", message.MessageId, queue);
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Handle message {MessageId} from {Queue} failed (attempt {Attempt}/{Max})",
                    message.MessageId, queue, attempt, options.MaxAttempts);

                if (attempt < options.MaxAttempts)
                {
                    try { await Task.Delay(options.RetryDelay * attempt, ct); }
                    catch (OperationCanceledException)
                    {
                        await TryNackAsync(channel, args.DeliveryTag, requeue: true);
                        return;
                    }
                }
            }
        }

        // Dead-letter (KHÔNG requeue: RabbitMQ 4.x không tăng delivery-count khi requeue => lặp vô hạn)
        _logger.LogError("Message {MessageId} from {Queue} moved to {Dlq}", message.MessageId, queue, RabbitMqNames.DeadLetterQueue(queue));
        await TryNackAsync(channel, args.DeliveryTag, requeue: false);
    }

    private async Task TryNackAsync(IChannel channel, ulong deliveryTag, bool requeue)
    {
        try { await channel.BasicNackAsync(deliveryTag, multiple: false, requeue: requeue); }
        catch (Exception ex) { _logger.LogWarning(ex, "Nack delivery {DeliveryTag} failed", deliveryTag); }
    }

    private sealed class Subscription(RabbitMqClient owner, IChannel channel, string queue) : IAsyncDisposable
    {
        private readonly CancellationTokenSource _cts = new();
        private int _disposed;

        public Guid Id { get; } = Guid.NewGuid();
        public string? ConsumerTag { get; set; }
        public CancellationToken Token => _cts.Token;

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
            owner._subscriptions.TryRemove(Id, out _);

            await _cts.CancelAsync();
            if (ConsumerTag is not null && channel.IsOpen)
            {
                try { await channel.BasicCancelAsync(ConsumerTag); }
                catch { /* channel có thể đã đóng */ }
            }
            await SafeDisposeAsync(channel);
            _cts.Dispose();
            owner._logger.LogInformation("Unsubscribed from queue {Queue}", queue);
        }
    }

    #endregion

    private static async Task SafeDisposeAsync(IAsyncDisposable disposable)
    {
        try { await disposable.DisposeAsync(); }
        catch { /* ignore */ }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        await CloseAsync();
        _disposed = true;
        _connectionLock.Dispose();
        _publishLock.Dispose();
        _declareLock.Dispose();
    }
}

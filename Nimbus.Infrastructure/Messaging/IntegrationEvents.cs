using System.Text.Json;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Entities;
using Nimbus.Domain.Events;

namespace Nimbus.Infrastructure.Messaging;

public static class IntegrationEvents
{
    public static OutboxMessage Create<T>(
        RabbitExchange exchange,
        RabbitRoutingKey routingKey,
        T payload,
        RabbitQueue? queue = null,
        Guid? messageId = null) => new()
    {
        Id = messageId ?? Guid.CreateVersion7(),
        EventType = routingKey.ToName(),
        Exchange = exchange.ToName(),
        RoutingKey = routingKey.ToName(),
        Queue = queue?.ToName(),
        Payload = JsonSerializer.Serialize(payload, RabbitMqClient.DefaultJsonOptions),
    };

    public static OutboxMessage FileUploaded(FileObject file)
    {
        var @event = new FileUploadedEvent(
            EventId: Guid.CreateVersion7(),
            EventType: FileUploadedEvent.Name,
            OccurredAt: file.CompletedAt ?? DateTime.UtcNow,
            FileId: file.Id,
            FileName: file.FileName,
            Extension: file.Extension,
            ContentType: file.ContentType,
            Size: file.Size,
            Bucket: file.BucketName,
            ObjectKey: file.ObjectKey,
            ETag: file.ETag,
            RefName: file.RefName,
            RefKey: file.RefKey,
            UploadType: file.UploadType.ToString());

        return Create(RabbitExchange.Files, RabbitRoutingKey.FileUploaded, @event, RabbitQueue.FileUploaded, @event.EventId);
    }

    public static OutboxMessage FileDeleted(FileObject file)
    {
        var @event = new FileDeletedEvent(
            EventId: Guid.CreateVersion7(),
            EventType: FileDeletedEvent.Name,
            OccurredAt: DateTime.UtcNow,
            FileId: file.Id,
            FileName: file.FileName);

        return Create(RabbitExchange.Files, RabbitRoutingKey.FileDeleted, @event, RabbitQueue.FileUploaded, @event.EventId);
    }
}

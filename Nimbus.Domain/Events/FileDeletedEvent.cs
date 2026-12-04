namespace Nimbus.Domain.Events;

/// <summary>Message gửi qua RabbitMQ khi file bị xóa, để worker gỡ document khỏi LightRAG.</summary>
public record FileDeletedEvent(
    Guid EventId,
    string EventType,
    DateTime OccurredAt,
    Guid FileId,
    string FileName)
{
    public const string Name = "file.deleted";
}

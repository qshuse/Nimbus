namespace Nimbus.Domain.Events;

public record FileDeletedEvent(
    Guid EventId,
    string EventType,
    DateTime OccurredAt,
    Guid FileId,
    string FileName)
{
    public const string Name = "file.deleted";
}

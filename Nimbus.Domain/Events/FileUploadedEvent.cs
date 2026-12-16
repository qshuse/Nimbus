namespace Nimbus.Domain.Events;

public record FileUploadedEvent(
    Guid EventId,
    string EventType,
    DateTime OccurredAt,
    Guid FileId,
    string FileName,
    string Extension,
    string ContentType,
    long Size,
    string Bucket,
    string ObjectKey,
    string? ETag,
    string? RefName,
    string? RefKey,
    string UploadType)
{
    public const string Name = "file.uploaded";
}


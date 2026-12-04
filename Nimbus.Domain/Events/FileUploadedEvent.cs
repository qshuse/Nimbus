namespace Nimbus.Domain.Events;

/// <summary>
/// Message gửi qua RabbitMQ khi 1 file upload thành công (cả upload thường và multipart).
/// Serialize dạng snake_case để consumer Python dùng trực tiếp.
/// Consumer tải file từ MinIO bằng <see cref="Bucket"/> + <see cref="ObjectKey"/>.
/// </summary>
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


using Nimbus.Domain.Enums;

namespace Nimbus.Domain.Entities;

public class FileObject : BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long Size { get; set; }

    public string BucketName { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;

    public FileStatus Status { get; set; } = FileStatus.Uploading;
    public UploadType UploadType { get; set; }

    public string? UploadId { get; set; }
    public long? PartSize { get; set; }
    public int TotalParts { get; set; } = 1;

    public string? RefName { get; set; }

    public string? RefKey { get; set; }

    public string? ETag { get; set; }
    public DateTime? CompletedAt { get; set; }
}

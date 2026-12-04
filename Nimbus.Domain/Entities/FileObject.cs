using Nimbus.Domain.Enums;

namespace Nimbus.Domain.Entities;

/// <summary>Metadata của một file lưu trên MinIO.</summary>
public class FileObject : BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Tên file gốc do client gửi lên.</summary>
    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long Size { get; set; }

    public string BucketName { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;

    public FileStatus Status { get; set; } = FileStatus.Uploading;
    public UploadType UploadType { get; set; }

    /// <summary>UploadId của S3 multipart upload (chỉ có với UploadType.Multipart).</summary>
    public string? UploadId { get; set; }
    public long? PartSize { get; set; }
    public int TotalParts { get; set; } = 1;

    /// <summary>
    /// Tên bảng / entity sở hữu file (vd: "Product"). Liên kết lỏng, không dùng FK,
    /// để gắn file vào bất kỳ module nào mà không phải đổi schema.
    /// </summary>
    public string? RefName { get; set; }

    /// <summary>ID của bản ghi trong bảng <see cref="RefName"/> (lưu dạng string để dùng được cho int, Guid...).</summary>
    public string? RefKey { get; set; }

    public string? ETag { get; set; }
    public DateTime? CompletedAt { get; set; }
}

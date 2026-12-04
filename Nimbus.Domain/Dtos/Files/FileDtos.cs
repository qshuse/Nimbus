using System.ComponentModel.DataAnnotations;
using Nimbus.Domain.Enums;

namespace Nimbus.Domain.Dtos.Files;

public record FileObjectDto(
    Guid Id,
    string FileName,
    string Extension,
    string ContentType,
    long Size,
    FileStatus Status,
    UploadType UploadType,
    string? RefName,
    string? RefKey,
    string? ETag,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public class InitiateMultipartUploadRequest
{
    [Required, MaxLength(255)]
    public string FileName { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? ContentType { get; set; }

    /// <summary>Tổng dung lượng file (bytes).</summary>
    [Range(1, long.MaxValue, ErrorMessage = "Size must be greater than 0.")]
    public long Size { get; set; }

    [MaxLength(100)]
    public string? RefName { get; set; }

    [MaxLength(100)]
    public string? RefKey { get; set; }
}

/// <summary>Liên kết lỏng file với một đối tượng nghiệp vụ.</summary>
public record FileRef(string? RefName, string? RefKey);

public class UpdateFileRefRequest
{
    /// <summary>Tên bảng / entity (vd: "Product"). Null cả 2 field để gỡ liên kết.</summary>
    [MaxLength(100)]
    public string? RefName { get; set; }

    [MaxLength(100)]
    public string? RefKey { get; set; }
}

public class FileSearchRequest
{
    public string? Keyword { get; set; }
    public FileStatus? Status { get; set; }
    public string? RefName { get; set; }
    public string? RefKey { get; set; }

    [Range(1, int.MaxValue)]
    public int PageNumber { get; set; } = 1;

    [Range(1, 200)]
    public int PageSize { get; set; } = 20;
}

public record MultipartUploadSessionDto(
    Guid FileId,
    string UploadId,
    long PartSize,
    int TotalParts,
    DateTime CreatedAt);

public class PartETagRequest
{
    [Range(1, 10_000)]
    public int PartNumber { get; set; }

    [Required]
    public string ETag { get; set; } = string.Empty;
}

public class CompleteMultipartUploadRequest
{
    /// <summary>
    /// Danh sách part + ETag. Để trống thì server tự lấy danh sách part đã upload từ MinIO.
    /// </summary>
    public List<PartETagRequest>? Parts { get; set; }
}

/// <summary>Cấu hình upload để FE quyết định luồng upload, không phải hardcode.</summary>
/// <param name="MultipartThresholdBytes">File có size lớn hơn giá trị này thì dùng multipart, ngược lại dùng POST /api/files/upload.</param>
/// <param name="MaxDirectUploadBytes">Tổng dung lượng tối đa của 1 request POST /api/files/upload.</param>
/// <param name="MaxMultipartUploadBytes">Dung lượng tối đa của 1 file upload multipart.</param>
/// <param name="PartSizeBytes">Part size mặc định. Khi upload, FE vẫn phải dùng partSize trả về từ initiate (file rất lớn có thể có part size lớn hơn).</param>
/// <param name="AllowedExtensions">Danh sách extension cho phép; rỗng = cho phép tất cả.</param>
public record UploadConfigDto(
    long MultipartThresholdBytes,
    long MaxDirectUploadBytes,
    long MaxMultipartUploadBytes,
    long PartSizeBytes,
    int MaxParts,
    int PresignedUrlExpiryMinutes,
    string[] AllowedExtensions);

public record UploadedPartDto(int PartNumber, string ETag, long Size);

public record PresignedPartUrlDto(int PartNumber, string Url);

public record PresignedUrlDto(string Url, DateTime ExpiresAt);

public record FileDownloadDto(Stream Content, string ContentType, string FileName, long Length);

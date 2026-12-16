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
    public string FileName { get; set; } = string.Empty;

    public string? ContentType { get; set; }

    public long Size { get; set; }

    public string? RefName { get; set; }

    public string? RefKey { get; set; }
}

public record FileRef(string? RefName, string? RefKey);

public class UpdateFileRefRequest
{
    public string? RefName { get; set; }

    public string? RefKey { get; set; }
}

public class FileSearchRequest
{
    public string? Keyword { get; set; }
    public FileStatus? Status { get; set; }
    public string? RefName { get; set; }
    public string? RefKey { get; set; }

    public int PageNumber { get; set; } = 1;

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
    public int PartNumber { get; set; }

    public string ETag { get; set; } = string.Empty;
}

public class CompleteMultipartUploadRequest
{
    public List<PartETagRequest>? Parts { get; set; }
}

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

using Nimbus.Domain.Dtos.Files;

namespace Nimbus.Infrastructure.Services.Interfaces;

public interface IFileObjectService
{
    /// <summary>Cấu hình upload cho FE (ngưỡng multipart, giới hạn dung lượng, part size...).</summary>
    UploadConfigDto GetUploadConfig();

    // ---- Upload 1 request (multipart/form-data) ----
    Task<FileObjectDto> UploadAsync(Stream content, string fileName, string? contentType, long size, FileRef? fileRef = null, CancellationToken ct = default);

    // ---- Chunked upload (S3 multipart upload) ----
    Task<MultipartUploadSessionDto> InitiateMultipartUploadAsync(InitiateMultipartUploadRequest request, CancellationToken ct = default);
    Task<UploadedPartDto> UploadPartAsync(Guid fileId, int partNumber, Stream content, long size, CancellationToken ct = default);
    Task<List<PresignedPartUrlDto>> GetPartUploadUrlsAsync(Guid fileId, IReadOnlyCollection<int>? partNumbers, CancellationToken ct = default);
    Task<List<UploadedPartDto>> GetUploadedPartsAsync(Guid fileId, CancellationToken ct = default);
    Task<FileObjectDto> CompleteMultipartUploadAsync(Guid fileId, CompleteMultipartUploadRequest request, CancellationToken ct = default);
    Task AbortMultipartUploadAsync(Guid fileId, CancellationToken ct = default);

    // ---- Query / download / delete ----
    Task<FileObjectDto> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<(List<FileObjectDto> Items, long TotalCount)> SearchAsync(FileSearchRequest request, CancellationToken ct = default);
    Task<List<FileObjectDto>> GetByRefAsync(string refName, string refKey, CancellationToken ct = default);

    /// <summary>Gắn / đổi / gỡ liên kết của file với đối tượng nghiệp vụ.</summary>
    Task<FileObjectDto> UpdateRefAsync(Guid id, UpdateFileRefRequest request, CancellationToken ct = default);
    Task<FileDownloadDto> DownloadAsync(Guid id, CancellationToken ct = default);
    Task<PresignedUrlDto> GetDownloadUrlAsync(Guid id, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

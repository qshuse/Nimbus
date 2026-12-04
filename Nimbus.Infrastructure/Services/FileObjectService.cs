using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Logging;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Dtos.Files;
using Nimbus.Domain.Entities;
using Nimbus.Domain.Enums;
using Nimbus.Domain.Exceptions;
using Nimbus.Domain.Repositories.Interfaces;
using Nimbus.Domain.Settings;
using Nimbus.Infrastructure.Mappings;
using Nimbus.Infrastructure.Messaging;
using Nimbus.Infrastructure.Services.Interfaces;
using Nimbus.Infrastructure.Storage;

namespace Nimbus.Infrastructure.Services;

public class FileObjectService : IFileObjectService
{
    private const long MinPartSize = 5L * 1024 * 1024; // giới hạn S3/MinIO
    private const int MaxParts = 10_000;
    private const string DefaultContentType = "application/octet-stream";
    private static readonly FileExtensionContentTypeProvider ContentTypeProvider = new();

    private readonly IRepositoryManager _repositoryManager;
    private readonly IObjectStorage _storage;
    private readonly MinioSettings _minioSettings;
    private readonly UploadSettings _uploadSettings;
    private readonly ILogger<FileObjectService> _logger;

    public FileObjectService(
        IRepositoryManager repositoryManager,
        IObjectStorage storage,
        MinioSettings minioSettings,
        UploadSettings uploadSettings,
        ILogger<FileObjectService> logger)
    {
        _repositoryManager = repositoryManager;
        _storage = storage;
        _minioSettings = minioSettings;
        _uploadSettings = uploadSettings;
        _logger = logger;
    }

    #region Config

    public UploadConfigDto GetUploadConfig()
    {
        var threshold = Math.Min(_uploadSettings.MultipartThresholdMb * 1024L * 1024L, _uploadSettings.MaxDirectUploadBytes);

        return new UploadConfigDto(
            MultipartThresholdBytes: threshold,
            MaxDirectUploadBytes: _uploadSettings.MaxDirectUploadBytes,
            MaxMultipartUploadBytes: _uploadSettings.MaxMultipartUploadBytes,
            PartSizeBytes: Math.Max(_uploadSettings.PartSizeBytes, MinPartSize),
            MaxParts: MaxParts,
            PresignedUrlExpiryMinutes: _uploadSettings.PresignedUrlExpiryMinutes,
            AllowedExtensions: _uploadSettings.AllowedExtensions);
    }

    #endregion

    #region Direct upload

    public async Task<FileObjectDto> UploadAsync(Stream content, string fileName, string? contentType, long size, FileRef? fileRef = null, CancellationToken ct = default)
    {
        if (size <= 0) throw new AppException(ReturnCodes.FileEmpty, fileName);
        if (size > _uploadSettings.MaxDirectUploadBytes)
            throw new AppException(ReturnCodes.FileTooLarge, fileName,
                $"File exceeds {_uploadSettings.MaxDirectUploadSizeMb} MB. Use multipart upload for larger files.");

        var file = CreateFileObject(fileName, contentType, size, UploadType.Direct, fileRef);

        var info = await _storage.UploadAsync(file.BucketName, file.ObjectKey, content, file.ContentType, ct);

        file.Size = info.Size;
        file.ETag = info.ETag;
        file.Status = FileStatus.Completed;
        file.CompletedAt = DateTime.UtcNow;

        try
        {
            await _repositoryManager.FileObject.AddAsync(file, ct);
            // Ghi event vào outbox cùng transaction -> không bao giờ có file Completed mà thiếu event
            await _repositoryManager.OutboxMessage.AddAsync(IntegrationEvents.FileUploaded(file), ct);
            await _repositoryManager.SaveChangesAsync(ct);
        }
        catch
        {
            // Lưu DB lỗi -> dọn object trên MinIO để không bị rác
            await TryAsync(() => _storage.DeleteAsync(file.BucketName, file.ObjectKey, CancellationToken.None),
                "cleanup object {Key}", file.ObjectKey);
            throw;
        }

        return file.ToDto();
    }

    #endregion

    #region Multipart upload

    public async Task<MultipartUploadSessionDto> InitiateMultipartUploadAsync(InitiateMultipartUploadRequest request, CancellationToken ct = default)
    {
        if (request.Size > _uploadSettings.MaxMultipartUploadBytes)
            throw new AppException(ReturnCodes.FileTooLarge, request.FileName,
                $"File exceeds {_uploadSettings.MaxMultipartUploadSizeMb} MB.");

        var file = CreateFileObject(request.FileName, request.ContentType, request.Size, UploadType.Multipart,
            new FileRef(request.RefName, request.RefKey));
        file.PartSize = CalculatePartSize(request.Size);
        file.TotalParts = (int)((request.Size + file.PartSize.Value - 1) / file.PartSize.Value);
        file.UploadId = await _storage.InitiateMultipartUploadAsync(file.BucketName, file.ObjectKey, file.ContentType, ct);

        try
        {
            await _repositoryManager.FileObject.AddAsync(file, ct);
            await _repositoryManager.SaveChangesAsync(ct);
        }
        catch
        {
            await TryAsync(() => _storage.AbortMultipartUploadAsync(file.BucketName, file.ObjectKey, file.UploadId, CancellationToken.None),
                "abort upload {Key}", file.ObjectKey);
            throw;
        }

        return new MultipartUploadSessionDto(file.Id, file.UploadId, file.PartSize.Value, file.TotalParts, file.CreatedAt);
    }

    public async Task<UploadedPartDto> UploadPartAsync(Guid fileId, int partNumber, Stream content, long size, CancellationToken ct = default)
    {
        var file = await GetUploadingFileAsync(fileId, ct);
        EnsureValidPartNumber(file, partNumber);

        var expected = ExpectedPartSize(file, partNumber);
        if (size != expected)
            throw new AppException(ReturnCodes.InvalidPart, $"part:{partNumber}",
                $"Part {partNumber} must be exactly {expected} bytes (received {size}).");

        var eTag = await _storage.UploadPartAsync(file.BucketName, file.ObjectKey, file.UploadId!, partNumber, content, size, ct);
        return new UploadedPartDto(partNumber, eTag, size);
    }

    public async Task<List<PresignedPartUrlDto>> GetPartUploadUrlsAsync(Guid fileId, IReadOnlyCollection<int>? partNumbers, CancellationToken ct = default)
    {
        var file = await GetUploadingFileAsync(fileId, ct);

        var numbers = partNumbers is { Count: > 0 }
            ? partNumbers.Distinct().Order().ToList()
            : Enumerable.Range(1, file.TotalParts).ToList();

        foreach (var n in numbers) EnsureValidPartNumber(file, n);

        var expiry = TimeSpan.FromMinutes(_uploadSettings.PresignedUrlExpiryMinutes);
        var result = new List<PresignedPartUrlDto>(numbers.Count);
        foreach (var n in numbers)
        {
            var url = await _storage.GetPresignedUploadPartUrlAsync(file.BucketName, file.ObjectKey, file.UploadId!, n, expiry);
            result.Add(new PresignedPartUrlDto(n, url));
        }

        return result;
    }

    public async Task<List<UploadedPartDto>> GetUploadedPartsAsync(Guid fileId, CancellationToken ct = default)
    {
        var file = await GetUploadingFileAsync(fileId, ct);
        var parts = await _storage.ListPartsAsync(file.BucketName, file.ObjectKey, file.UploadId!, ct);
        return parts.OrderBy(p => p.PartNumber).Select(p => new UploadedPartDto(p.PartNumber, p.ETag, p.Size)).ToList();
    }

    public async Task<FileObjectDto> CompleteMultipartUploadAsync(Guid fileId, CompleteMultipartUploadRequest request, CancellationToken ct = default)
    {
        var file = await GetUploadingFileAsync(fileId, ct);

        // Luôn đối chiếu với danh sách part thực tế trên MinIO (đúng cho cả 2 flow: qua BE hoặc presigned URL)
        var uploaded = (await _storage.ListPartsAsync(file.BucketName, file.ObjectKey, file.UploadId!, ct))
            .ToDictionary(p => p.PartNumber);

        var missing = Enumerable.Range(1, file.TotalParts).Where(n => !uploaded.ContainsKey(n)).ToList();
        if (missing.Count > 0)
            throw new AppException(ReturnCodes.InvalidPart, "parts",
                $"Missing {missing.Count} part(s): {string.Join(", ", missing.Take(20))}{(missing.Count > 20 ? ", ..." : "")}");

        var totalSize = uploaded.Values.Where(p => p.PartNumber <= file.TotalParts).Sum(p => p.Size);
        if (totalSize != file.Size)
            throw new AppException(ReturnCodes.InvalidPart, "parts",
                $"Uploaded size {totalSize} bytes does not match declared size {file.Size} bytes.");

        if (request.Parts is { Count: > 0 })
        {
            var mismatched = request.Parts
                .Where(p => !uploaded.TryGetValue(p.PartNumber, out var s) || !string.Equals(s.ETag, p.ETag.Trim('"'), StringComparison.Ordinal))
                .Select(p => p.PartNumber)
                .ToList();
            if (mismatched.Count > 0)
                throw new AppException(ReturnCodes.InvalidPart, "parts", $"ETag mismatch for part(s): {string.Join(", ", mismatched)}");
        }

        var partsToComplete = Enumerable.Range(1, file.TotalParts).Select(n => uploaded[n]);
        var eTag = await _storage.CompleteMultipartUploadAsync(file.BucketName, file.ObjectKey, file.UploadId!, partsToComplete, ct);

        file.ETag = eTag;
        file.Status = FileStatus.Completed;
        file.CompletedAt = DateTime.UtcNow;
        await _repositoryManager.OutboxMessage.AddAsync(IntegrationEvents.FileUploaded(file), ct);
        await _repositoryManager.SaveChangesAsync(ct);

        return file.ToDto();
    }

    public async Task AbortMultipartUploadAsync(Guid fileId, CancellationToken ct = default)
    {
        var file = await GetUploadingFileAsync(fileId, ct);

        try
        {
            await _storage.AbortMultipartUploadAsync(file.BucketName, file.ObjectKey, file.UploadId!, ct);
        }
        catch (AppException ex) when (ex.ErrorCode == ReturnCodes.UploadSessionNotFound.ErrorCode)
        {
            // Session đã hết hạn / đã bị huỷ trên MinIO -> vẫn đánh dấu Aborted
        }

        file.Status = FileStatus.Aborted;
        await _repositoryManager.SaveChangesAsync(ct);
    }

    #endregion

    #region Query / download / delete

    public async Task<FileObjectDto> GetByIdAsync(Guid id, CancellationToken ct = default)
        => (await GetFileAsync(id, ct)).ToDto();

    public async Task<(List<FileObjectDto> Items, long TotalCount)> SearchAsync(FileSearchRequest request, CancellationToken ct = default)
    {
        var (items, total) = await _repositoryManager.FileObject.SearchAsync(request, ct);
        return (items.Select(x => x.ToDto()).ToList(), total);
    }

    public async Task<List<FileObjectDto>> GetByRefAsync(string refName, string refKey, CancellationToken ct = default)
    {
        var (name, key) = NormalizeRef(new FileRef(refName, refKey));
        if (name is null || key is null)
            throw new AppException(ReturnCodes.BadRequest, "ref", "RefName and RefKey are required.");

        var items = await _repositoryManager.FileObject.GetByRefAsync(name, key, ct);
        return items.Select(x => x.ToDto()).ToList();
    }

    public async Task<FileObjectDto> UpdateRefAsync(Guid id, UpdateFileRefRequest request, CancellationToken ct = default)
    {
        var file = await GetFileAsync(id, ct);
        (file.RefName, file.RefKey) = NormalizeRef(new FileRef(request.RefName, request.RefKey));
        await _repositoryManager.SaveChangesAsync(ct);
        return file.ToDto();
    }

    public async Task<FileDownloadDto> DownloadAsync(Guid id, CancellationToken ct = default)
    {
        var file = await GetCompletedFileAsync(id, ct);
        var obj = await _storage.GetAsync(file.BucketName, file.ObjectKey, ct);
        return new FileDownloadDto(obj.Content, file.ContentType, file.FileName, obj.Length);
    }

    public async Task<PresignedUrlDto> GetDownloadUrlAsync(Guid id, CancellationToken ct = default)
    {
        var file = await GetCompletedFileAsync(id, ct);
        var expiry = TimeSpan.FromMinutes(_uploadSettings.PresignedUrlExpiryMinutes);
        var url = await _storage.GetPresignedDownloadUrlAsync(file.BucketName, file.ObjectKey, file.FileName, expiry);
        return new PresignedUrlDto(url, DateTime.UtcNow.Add(expiry));
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var file = await GetFileAsync(id, ct);

        // Soft delete metadata (theo convention BaseEntity.IsDeleted), xoá object thật trên MinIO
        file.IsDeleted = true;
        // Ghi sự kiện cùng transaction với metadata để không mất yêu cầu gỡ document khỏi LightRAG.
        await _repositoryManager.OutboxMessage.AddAsync(IntegrationEvents.FileDeleted(file), ct);
        await _repositoryManager.SaveChangesAsync(ct);

        if (file is { Status: FileStatus.Uploading, UploadId: not null })
            await TryAsync(() => _storage.AbortMultipartUploadAsync(file.BucketName, file.ObjectKey, file.UploadId, CancellationToken.None),
                "abort upload {Key}", file.ObjectKey);
        else if (file.Status == FileStatus.Completed)
            await TryAsync(() => _storage.DeleteAsync(file.BucketName, file.ObjectKey, CancellationToken.None),
                "delete object {Key}", file.ObjectKey);
    }

    #endregion

    #region Helpers

    /// <summary>Trim, rỗng -> null; RefName và RefKey phải đi cùng nhau.</summary>
    private static (string? RefName, string? RefKey) NormalizeRef(FileRef? fileRef)
    {
        var name = string.IsNullOrWhiteSpace(fileRef?.RefName) ? null : fileRef.RefName.Trim();
        var key = string.IsNullOrWhiteSpace(fileRef?.RefKey) ? null : fileRef.RefKey.Trim();

        if ((name is null) != (key is null))
            throw new AppException(ReturnCodes.BadRequest, name is null ? "RefName" : "RefKey",
                "RefName and RefKey must be provided together.");

        return (name, key);
    }

    private FileObject CreateFileObject(string fileName, string? contentType, long size, UploadType uploadType, FileRef? fileRef = null)
    {
        var (refName, refKey) = NormalizeRef(fileRef);

        fileName = Path.GetFileName(fileName.Trim()); // bỏ path client gửi kèm (vd: C:\fakepath\a.pdf)
        if (string.IsNullOrWhiteSpace(fileName))
            throw new AppException(ReturnCodes.BadRequest, "fileName", "File name is required.");

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (_uploadSettings.AllowedExtensions.Length > 0 &&
            !_uploadSettings.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            throw new AppException(ReturnCodes.FileTypeNotAllowed, fileName,
                $"Extension '{extension}' is not allowed. Allowed: {string.Join(", ", _uploadSettings.AllowedExtensions)}");

        var file = new FileObject
        {
            FileName = fileName,
            Extension = extension,
            ContentType = ResolveContentType(fileName, contentType),
            Size = size,
            BucketName = _minioSettings.BucketName,
            UploadType = uploadType,
            Status = FileStatus.Uploading,
            RefName = refName,
            RefKey = refKey,
        };
        file.ObjectKey = $"{file.CreatedAt:yyyy/MM/dd}/{file.Id:N}{extension}";
        return file;
    }

    private static string ResolveContentType(string fileName, string? contentType)
    {
        if (!string.IsNullOrWhiteSpace(contentType) && contentType != DefaultContentType) return contentType;
        return ContentTypeProvider.TryGetContentType(fileName, out var detected) ? detected : DefaultContentType;
    }

    private long CalculatePartSize(long fileSize)
    {
        var partSize = Math.Max(_uploadSettings.PartSizeBytes, MinPartSize);
        if ((fileSize + partSize - 1) / partSize > MaxParts)
        {
            // Tăng part size (làm tròn lên MB) để không vượt quá 10.000 part
            const long mb = 1024 * 1024;
            partSize = ((fileSize + MaxParts - 1) / MaxParts + mb - 1) / mb * mb;
        }
        return partSize;
    }

    private static long ExpectedPartSize(FileObject file, int partNumber)
        => partNumber < file.TotalParts
            ? file.PartSize!.Value
            : file.Size - file.PartSize!.Value * (file.TotalParts - 1);

    private static void EnsureValidPartNumber(FileObject file, int partNumber)
    {
        if (partNumber < 1 || partNumber > file.TotalParts)
            throw new AppException(ReturnCodes.InvalidPart, $"part:{partNumber}",
                $"Part number must be between 1 and {file.TotalParts}.");
    }

    private async Task<FileObject> GetFileAsync(Guid id, CancellationToken ct)
        => await _repositoryManager.FileObject.GetByIdAsync(id, ct)
           ?? throw new AppException(ReturnCodes.FileNotFound, id.ToString());

    private async Task<FileObject> GetUploadingFileAsync(Guid id, CancellationToken ct)
    {
        var file = await GetFileAsync(id, ct);
        if (file.UploadType != UploadType.Multipart || file.Status != FileStatus.Uploading || file.UploadId is null)
            throw new AppException(ReturnCodes.InvalidUploadState, id.ToString(),
                $"File is not an in-progress multipart upload (status: {file.Status}).");
        return file;
    }

    private async Task<FileObject> GetCompletedFileAsync(Guid id, CancellationToken ct)
    {
        var file = await GetFileAsync(id, ct);
        if (file.Status != FileStatus.Completed)
            throw new AppException(ReturnCodes.InvalidUploadState, id.ToString(), $"File is not ready (status: {file.Status}).");
        return file;
    }

    private async Task TryAsync(Func<Task> action, string operation, params object[] args)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to " + operation, args);
        }
    }

    #endregion
}

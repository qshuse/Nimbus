namespace Nimbus.Infrastructure.Storage;

/// <summary>Abstraction cho object storage (MinIO / S3-compatible).</summary>
public interface IObjectStorage
{
    Task EnsureBucketExistsAsync(string bucket, CancellationToken ct = default);

    /// <summary>Upload một stream. File lớn được SDK tự chia multipart.</summary>
    Task<StorageObjectInfo> UploadAsync(string bucket, string key, Stream content, string contentType, CancellationToken ct = default);

    Task<StorageObjectInfo> GetInfoAsync(string bucket, string key, CancellationToken ct = default);
    Task<StorageObject> GetAsync(string bucket, string key, CancellationToken ct = default);
    Task DeleteAsync(string bucket, string key, CancellationToken ct = default);
    Task<string> GetPresignedDownloadUrlAsync(string bucket, string key, string downloadFileName, TimeSpan expiry);

    // ---- S3 multipart upload ----
    Task<string> InitiateMultipartUploadAsync(string bucket, string key, string contentType, CancellationToken ct = default);
    Task<string> UploadPartAsync(string bucket, string key, string uploadId, int partNumber, Stream content, long size, CancellationToken ct = default);
    Task<string> GetPresignedUploadPartUrlAsync(string bucket, string key, string uploadId, int partNumber, TimeSpan expiry);
    Task<List<StoragePart>> ListPartsAsync(string bucket, string key, string uploadId, CancellationToken ct = default);
    Task<string?> CompleteMultipartUploadAsync(string bucket, string key, string uploadId, IEnumerable<StoragePart> parts, CancellationToken ct = default);
    Task AbortMultipartUploadAsync(string bucket, string key, string uploadId, CancellationToken ct = default);
}

public record StorageObjectInfo(long Size, string? ETag, string? ContentType);

public sealed record StorageObject(Stream Content, string ContentType, long Length);

public record StoragePart(int PartNumber, string ETag, long Size = 0);

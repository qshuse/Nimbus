namespace Nimbus.Domain.Enums;

public enum FileStatus
{
    /// <summary>Đang upload (multipart session đang mở).</summary>
    Uploading = 0,
    /// <summary>File đã có đầy đủ trên MinIO.</summary>
    Completed = 1,
    /// <summary>Multipart upload đã bị huỷ.</summary>
    Aborted = 2,
}

public enum UploadType
{
    /// <summary>Upload trong một request multipart/form-data.</summary>
    Direct = 0,
    /// <summary>Upload chia chunk qua S3 multipart upload.</summary>
    Multipart = 1,
}

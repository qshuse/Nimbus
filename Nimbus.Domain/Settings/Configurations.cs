namespace Nimbus.Domain.Settings;

public class SqlSettings
{
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>Tự chạy EF migrations khi khởi động (nên chỉ bật ở Development).</summary>
    public bool AutoMigrate { get; set; }
}

public class RedisSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public int DefaultDatabase { get; set; }
}

public class JwtSettings
{
    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 43200;
}

public class AuthSettings
{
    public int PermissionCacheMinutes { get; set; } = 5;
}

public class RabbitMqSettings
{
    public string HostName { get; set; } = string.Empty;
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string VirtualHost { get; set; } = "/";

    // Tên exchange / routing key / queue khai báo bằng enum ở Nimbus.Domain.Constants.RabbitMq, không cấu hình ở đây.

    /// <summary>x-delivery-limit của queue: consumer chết quá số lần này thì message vào DLQ.</summary>
    public int DeliveryLimit { get; set; } = 5;

    // ---- Outbox publisher ----
    public int OutboxPollIntervalSeconds { get; set; } = 2;
    public int OutboxBatchSize { get; set; } = 50;
    public int OutboxMaxAttempts { get; set; } = 50;
    public int OutboxRetentionDays { get; set; } = 7;
}

public class MinioSettings
{
    /// <summary>Endpoint BE dùng để gọi MinIO (vd: http://minio:9000 trong docker network).</summary>
    public string Endpoint { get; set; } = "http://localhost:9000";

    /// <summary>
    /// Endpoint client (browser/app) truy cập được, dùng để ký presigned URL.
    /// Để trống thì dùng <see cref="Endpoint"/>.
    /// </summary>
    public string? PublicEndpoint { get; set; }

    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string Region { get; set; } = "us-east-1";
    public string BucketName { get; set; } = "nimbus";
}

public class UploadSettings
{
    /// <summary>Dung lượng tối đa cho upload 1 request (multipart/form-data), tính bằng MB.</summary>
    public int MaxDirectUploadSizeMb { get; set; } = 100;

    /// <summary>Dung lượng tối đa cho chunked upload (S3 multipart), tính bằng MB.</summary>
    public int MaxMultipartUploadSizeMb { get; set; } = 5 * 1024;

    /// <summary>
    /// Ngưỡng FE dùng để chọn luồng: file &gt; ngưỡng thì upload multipart, ngược lại dùng /upload.
    /// Luôn bị giới hạn bởi <see cref="MaxDirectUploadSizeMb"/>.
    /// </summary>
    public int MultipartThresholdMb { get; set; } = 20;

    /// <summary>Kích thước mỗi part. MinIO/S3 yêu cầu &gt;= 5 MB (trừ part cuối), tối đa 10.000 part.</summary>
    public int PartSizeMb { get; set; } = 10;

    public int PresignedUrlExpiryMinutes { get; set; } = 60;

    /// <summary>Danh sách extension cho phép, vd [".pdf", ".png"]. Rỗng = cho phép tất cả.</summary>
    public string[] AllowedExtensions { get; set; } = [];

    public long MaxDirectUploadBytes => MaxDirectUploadSizeMb * 1024L * 1024L;
    public long MaxMultipartUploadBytes => MaxMultipartUploadSizeMb * 1024L * 1024L;
    public long PartSizeBytes => PartSizeMb * 1024L * 1024L;
}

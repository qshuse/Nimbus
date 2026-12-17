namespace Nimbus.Domain.Settings;

public class SqlSettings
{
    public string ConnectionString { get; set; } = string.Empty;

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


    public int DeliveryLimit { get; set; } = 5;

    public int OutboxPollIntervalSeconds { get; set; } = 2;
    public int OutboxBatchSize { get; set; } = 50;
    public int OutboxMaxAttempts { get; set; } = 50;
    public int OutboxRetentionDays { get; set; } = 7;
}

public class LightRagSettings
{
    public string BaseUrl { get; set; } = "http://localhost:9621";
    public string? ApiKey { get; set; }
    public int HistoryMessages { get; set; } = 6;
    public int TimeoutSeconds { get; set; } = 300;
}

public class MinioSettings
{
    public string Endpoint { get; set; } = "http://localhost:9000";

    public string? PublicEndpoint { get; set; }

    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string Region { get; set; } = "us-east-1";
    public string BucketName { get; set; } = "nimbus";
}

public class UploadSettings
{
    public int MaxDirectUploadSizeMb { get; set; } = 100;

    public int MaxMultipartUploadSizeMb { get; set; } = 5 * 1024;

    public int MultipartThresholdMb { get; set; } = 20;

    public int PartSizeMb { get; set; } = 10;

    public int PresignedUrlExpiryMinutes { get; set; } = 60;

    public string[] AllowedExtensions { get; set; } = [];

    public long MaxDirectUploadBytes => MaxDirectUploadSizeMb * 1024L * 1024L;
    public long MaxMultipartUploadBytes => MaxMultipartUploadSizeMb * 1024L * 1024L;
    public long PartSizeBytes => PartSizeMb * 1024L * 1024L;
}

namespace Nimbus.Domain.Entities;

/// <summary>
/// Transactional outbox: event được ghi cùng transaction với dữ liệu nghiệp vụ,
/// sau đó OutboxPublisherService đẩy lên RabbitMQ. Đảm bảo không mất event khi RabbitMQ gián đoạn.
/// </summary>
public class OutboxMessage : BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Loại event, vd "file.uploaded".</summary>
    public string EventType { get; set; } = string.Empty;
    public string Exchange { get; set; } = string.Empty;
    public string RoutingKey { get; set; } = string.Empty;

    /// <summary>Queue cần đảm bảo tồn tại + bind trước khi publish (null = không khai báo).</summary>
    public string? Queue { get; set; }

    /// <summary>Nội dung message (JSON).</summary>
    public string Payload { get; set; } = string.Empty;

    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
    public string? LastError { get; set; }
}

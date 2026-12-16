namespace Nimbus.Domain.Entities;

public class OutboxMessage : BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string EventType { get; set; } = string.Empty;
    public string Exchange { get; set; } = string.Empty;
    public string RoutingKey { get; set; } = string.Empty;

    public string? Queue { get; set; }

    public string Payload { get; set; } = string.Empty;

    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
    public string? LastError { get; set; }
}

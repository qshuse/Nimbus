using Nimbus.Domain.Enums;

namespace Nimbus.Domain.Entities;

public class ChatMessage : BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ConversationId { get; set; }
    public ChatConversation Conversation { get; set; } = null!;
    public ChatMessageRole Role { get; set; }
    public string Content { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
    public string? References { get; set; }
    public ChatMessageStatus Status { get; set; }
}

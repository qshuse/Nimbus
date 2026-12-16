using System.Text.Json;
using Nimbus.Domain.Enums;

namespace Nimbus.Domain.Dtos.Chats;

public sealed record ChatConversationDto(Guid Id, string Title, DateTime CreatedAt, DateTime LastMessageAt);

public sealed record ChatMessageDto(
    Guid Id,
    ChatMessageRole Role,
    string Content,
    string Mode,
    JsonElement? References,
    ChatMessageStatus Status,
    DateTime CreatedAt);

public static class ChatModes
{
    public const string Bypass = "bypass";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        "mix", "hybrid", "local", "global", "naive", Bypass,
    };
}

public sealed record CreateChatConversationRequest(string? Title);

public sealed record RenameChatConversationRequest(string Title);

public sealed record SendChatMessageRequest(string Query, string Mode);

public class ChatConversationSearchRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class ChatMessagesRequest
{
    public Guid? Before { get; set; }
    public int PageSize { get; set; } = 50;
}

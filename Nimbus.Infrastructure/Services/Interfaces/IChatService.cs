using Nimbus.Domain.Dtos.Chats;

namespace Nimbus.Infrastructure.Services.Interfaces;

public interface IChatService
{
    Task<(List<ChatConversationDto> Items, long Total)> SearchConversationsAsync(
        Guid userId, ChatConversationSearchRequest request, CancellationToken cancellationToken = default);

    Task<ChatConversationDto> CreateConversationAsync(
        Guid userId, CreateChatConversationRequest request, CancellationToken cancellationToken = default);

    Task<ChatConversationDto> RenameConversationAsync(
        Guid userId, Guid conversationId, RenameChatConversationRequest request, CancellationToken cancellationToken = default);

    Task DeleteConversationAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChatMessageDto>> GetMessagesAsync(
        Guid userId, Guid conversationId, ChatMessagesRequest request, CancellationToken cancellationToken = default);

    Task StreamReplyAsync(
        Guid userId, Guid conversationId, SendChatMessageRequest request, Stream output, CancellationToken cancellationToken = default);
}

using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Dtos.Chats;
using Nimbus.Domain.Entities;
using Nimbus.Domain.Enums;
using Nimbus.Domain.Exceptions;
using Nimbus.Domain.Settings;
using Nimbus.Infrastructure.Data;
using Nimbus.Infrastructure.Rag;
using Nimbus.Infrastructure.Services.Interfaces;

namespace Nimbus.Infrastructure.Services;

public sealed class ChatService(
    ApplicationDbContext context,
    ILightRagClient lightRag,
    IOptions<LightRagSettings> lightRagOptions,
    ILogger<ChatService> logger) : IChatService
{
    private const int TitleLength = 60;
    private static readonly byte[] NewLine = "\n"u8.ToArray();

    public async Task<(List<ChatConversationDto> Items, long Total)> SearchConversationsAsync(
        Guid userId, ChatConversationSearchRequest request, CancellationToken cancellationToken = default)
    {
        var query = context.Set<ChatConversation>().AsNoTracking().Where(x => x.UserId == userId);
        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.LastMessageAt)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new ChatConversationDto(x.Id, x.Title, x.CreatedAt, x.LastMessageAt))
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<ChatConversationDto> CreateConversationAsync(
        Guid userId, CreateChatConversationRequest request, CancellationToken cancellationToken = default)
    {
        var conversation = new ChatConversation
        {
            UserId = userId,
            Title = request.Title?.Trim() ?? string.Empty,
            CreatedBy = userId.ToString(),
        };
        context.Set<ChatConversation>().Add(conversation);
        await context.SaveChangesAsync(cancellationToken);
        return ToDto(conversation);
    }

    public async Task<ChatConversationDto> RenameConversationAsync(
        Guid userId, Guid conversationId, RenameChatConversationRequest request, CancellationToken cancellationToken = default)
    {
        var conversation = await FindConversationAsync(userId, conversationId, cancellationToken);
        conversation.Title = request.Title.Trim();
        conversation.UpdatedBy = userId.ToString();
        await context.SaveChangesAsync(cancellationToken);
        return ToDto(conversation);
    }

    public async Task DeleteConversationAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default)
    {
        var conversation = await FindConversationAsync(userId, conversationId, cancellationToken);
        var messages = await context.Set<ChatMessage>()
            .Where(x => x.ConversationId == conversationId)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            message.IsDeleted = true;
            message.UpdatedBy = userId.ToString();
        }

        conversation.IsDeleted = true;
        conversation.UpdatedBy = userId.ToString();
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ChatMessageDto>> GetMessagesAsync(
        Guid userId, Guid conversationId, ChatMessagesRequest request, CancellationToken cancellationToken = default)
    {
        var owned = await context.Set<ChatConversation>().AsNoTracking()
            .AnyAsync(x => x.Id == conversationId && x.UserId == userId, cancellationToken);
        if (!owned) throw new AppException(ReturnCodes.ChatNotFound, "conversationId");

        var query = context.Set<ChatMessage>().AsNoTracking().Where(x => x.ConversationId == conversationId);

        if (request.Before is { } beforeId)
        {
            var beforeAt = await context.Set<ChatMessage>().AsNoTracking()
                .Where(x => x.Id == beforeId && x.ConversationId == conversationId)
                .Select(x => (DateTime?)x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (beforeAt is null) throw new AppException(ReturnCodes.NotFound, "before");
            query = query.Where(x => x.CreatedAt < beforeAt.Value);
        }

        var messages = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        messages.Reverse();
        return messages.Select(ToDto).ToArray();
    }

    public async Task StreamReplyAsync(
        Guid userId, Guid conversationId, SendChatMessageRequest request, Stream output, CancellationToken cancellationToken = default)
    {
        var conversation = await FindConversationAsync(userId, conversationId, cancellationToken);
        var history = await LoadHistoryAsync(conversationId, cancellationToken);
        var query = request.Query.Trim();
        var createdBy = userId.ToString();
        var now = DateTime.UtcNow;

        var userMessage = new ChatMessage
        {
            ConversationId = conversationId,
            Role = ChatMessageRole.User,
            Content = query,
            Mode = request.Mode,
            Status = ChatMessageStatus.Completed,
            CreatedAt = now,
            CreatedBy = createdBy,
        };
        var assistantMessage = new ChatMessage
        {
            ConversationId = conversationId,
            Role = ChatMessageRole.Assistant,
            Mode = request.Mode,
            Status = ChatMessageStatus.Streaming,
            CreatedAt = now.AddTicks(10),
            CreatedBy = createdBy,
        };

        if (string.IsNullOrWhiteSpace(conversation.Title)) conversation.Title = BuildTitle(query);
        conversation.LastMessageAt = now;
        context.Set<ChatMessage>().AddRange(userMessage, assistantMessage);
        await context.SaveChangesAsync(cancellationToken);

        HttpResponseMessage response;
        try
        {
            response = await lightRag.QueryStreamAsync(query, request.Mode, history, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await CompleteAsync(conversation, assistantMessage, string.Empty, null, ChatMessageStatus.Cancelled, createdBy);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "LightRAG request failed for conversation {ConversationId}", conversationId);
            await CompleteAsync(conversation, assistantMessage, string.Empty, null, ChatMessageStatus.Failed, createdBy);
            throw new AppException(ReturnCodes.RagUnavailable, innerException: ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(CancellationToken.None);
                logger.LogError("LightRAG returned {StatusCode} for conversation {ConversationId}: {Detail}",
                    (int)response.StatusCode, conversationId, detail);
                await CompleteAsync(conversation, assistantMessage, string.Empty, null, ChatMessageStatus.Failed, createdBy);
                throw new AppException(ReturnCodes.RagUnavailable);
            }

            var content = new StringBuilder();
            string? references = null;
            var status = ChatMessageStatus.Completed;

            try
            {
                await WriteJsonLineAsync(output, new Dictionary<string, Guid>
                {
                    ["conversation_id"] = conversationId,
                    ["user_message_id"] = userMessage.Id,
                    ["message_id"] = assistantMessage.Id,
                }, cancellationToken);

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var reader = new StreamReader(stream, Encoding.UTF8);

                while (await reader.ReadLineAsync(cancellationToken) is { } line)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    var chunk = ParseLine(line);
                    if (chunk.Response is not null) content.Append(chunk.Response);
                    if (chunk.References is not null) references = chunk.References;
                    if (chunk.IsError) status = ChatMessageStatus.Failed;

                    await output.WriteAsync(Encoding.UTF8.GetBytes(line), cancellationToken);
                    await output.WriteAsync(NewLine, cancellationToken);
                    await output.FlushAsync(cancellationToken);
                }
            }
            catch (Exception ex) when (cancellationToken.IsCancellationRequested && ex is OperationCanceledException or IOException)
            {
                status = ChatMessageStatus.Cancelled;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Streaming reply failed for conversation {ConversationId}", conversationId);
                status = ChatMessageStatus.Failed;
                await TryWriteErrorAsync(output, ReturnCodes.RagUnavailable.Message);
            }
            finally
            {
                await CompleteAsync(conversation, assistantMessage, content.ToString(), references, status, createdBy);
            }
        }
    }

    private async Task<ChatConversation> FindConversationAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken)
        => await context.Set<ChatConversation>()
               .SingleOrDefaultAsync(x => x.Id == conversationId && x.UserId == userId, cancellationToken)
           ?? throw new AppException(ReturnCodes.ChatNotFound, "conversationId");

    private async Task<IReadOnlyList<LightRagHistoryItem>> LoadHistoryAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var limit = Math.Max(0, lightRagOptions.Value.HistoryMessages);
        if (limit == 0) return [];

        var messages = await context.Set<ChatMessage>().AsNoTracking()
            .Where(x => x.ConversationId == conversationId
                        && x.Status == ChatMessageStatus.Completed
                        && x.Content != string.Empty)
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Take(limit)
            .Select(x => new { x.Role, x.Content })
            .ToListAsync(cancellationToken);

        messages.Reverse();
        return messages
            .Select(x => new LightRagHistoryItem(x.Role == ChatMessageRole.User ? "user" : "assistant", x.Content))
            .ToArray();
    }

    private async Task CompleteAsync(
        ChatConversation conversation,
        ChatMessage message,
        string content,
        string? references,
        ChatMessageStatus status,
        string updatedBy)
    {
        message.Content = content;
        message.References = references;
        message.Status = status;
        message.UpdatedBy = updatedBy;
        conversation.LastMessageAt = DateTime.UtcNow;

        try
        {
            await context.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save assistant message {MessageId}", message.Id);
        }
    }

    private static ParsedLine ParseLine(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return default;

            var response = root.TryGetProperty("response", out var responseElement) && responseElement.ValueKind == JsonValueKind.String
                ? responseElement.GetString()
                : null;
            var references = root.TryGetProperty("references", out var referencesElement) && referencesElement.ValueKind == JsonValueKind.Array
                ? referencesElement.GetRawText()
                : null;
            var isError = root.TryGetProperty("error", out var errorElement) && errorElement.ValueKind != JsonValueKind.Null;

            return new ParsedLine(response, references, isError);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static async Task WriteJsonLineAsync<T>(Stream output, T value, CancellationToken cancellationToken)
    {
        await output.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(value), cancellationToken);
        await output.WriteAsync(NewLine, cancellationToken);
        await output.FlushAsync(cancellationToken);
    }

    private static async Task TryWriteErrorAsync(Stream output, string message)
    {
        try
        {
            await WriteJsonLineAsync(output, new Dictionary<string, string> { ["error"] = message }, CancellationToken.None);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
        }
    }

    private static string BuildTitle(string query)
    {
        var singleLine = string.Join(' ', query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var runes = singleLine.EnumerateRunes().ToArray();
        return runes.Length <= TitleLength
            ? singleLine
            : string.Concat(runes.Take(TitleLength).Select(r => r.ToString())) + "…";
    }

    private static ChatConversationDto ToDto(ChatConversation conversation)
        => new(conversation.Id, conversation.Title, conversation.CreatedAt, conversation.LastMessageAt);

    private static ChatMessageDto ToDto(ChatMessage message)
    {
        JsonElement? references = null;
        if (!string.IsNullOrEmpty(message.References))
        {
            using var document = JsonDocument.Parse(message.References);
            references = document.RootElement.Clone();
        }

        return new ChatMessageDto(message.Id, message.Role, message.Content, message.Mode, references, message.Status, message.CreatedAt);
    }

    private readonly record struct ParsedLine(string? Response, string? References, bool IsError);
}

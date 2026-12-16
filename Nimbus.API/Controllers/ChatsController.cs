using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nimbus.API.Authorization;
using Nimbus.Domain.Common;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Dtos.Chats;
using Nimbus.Domain.Enums;
using Nimbus.Domain.Exceptions;
using Nimbus.Infrastructure.Services.Interfaces;

namespace Nimbus.API.Controllers;

[ApiController]
[Route("api/chats")]
[RequirePermission(PermissionFunction.Files, PermissionAction.Read)]
public sealed class ChatsController(IChatService chatService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedApiResponse<ChatConversationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery] ChatConversationSearchRequest request, CancellationToken cancellationToken)
    {
        var (items, total) = await chatService.SearchConversationsAsync(CurrentUserId(), request, cancellationToken);
        var totalPage = (int)Math.Ceiling(total / (double)request.PageSize);
        return Ok(PagedApiResponse<ChatConversationDto>.Success(items, total, totalPage));
    }

    [HttpPost]
    [ProducesResponseType<ApiResponse<ChatConversationDto>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateChatConversationRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created,
            ApiResponse<ChatConversationDto>.Success(
                await chatService.CreateConversationAsync(CurrentUserId(), request, cancellationToken),
                StatusCodes.Status201Created));

    [HttpPut("{conversationId:guid}")]
    [ProducesResponseType<ApiResponse<ChatConversationDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<string>>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Rename(Guid conversationId, [FromBody] RenameChatConversationRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<ChatConversationDto>.Success(
            await chatService.RenameConversationAsync(CurrentUserId(), conversationId, request, cancellationToken)));

    [HttpDelete("{conversationId:guid}")]
    [ProducesResponseType<ApiResponse<bool>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<string>>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid conversationId, CancellationToken cancellationToken)
    {
        await chatService.DeleteConversationAsync(CurrentUserId(), conversationId, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    [HttpGet("{conversationId:guid}/messages")]
    [ProducesResponseType<ApiResponse<IReadOnlyList<ChatMessageDto>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<string>>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMessages(Guid conversationId, [FromQuery] ChatMessagesRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<IReadOnlyList<ChatMessageDto>>.Success(
            await chatService.GetMessagesAsync(CurrentUserId(), conversationId, request, cancellationToken)));

    [HttpPost("{conversationId:guid}/messages/stream")]
    [ProducesResponseType(typeof(void), StatusCodes.Status200OK, "application/x-ndjson")]
    [ProducesResponseType<ApiResponse<string>>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiResponse<string>>(StatusCodes.Status502BadGateway)]
    public async Task Stream(Guid conversationId, [FromBody] SendChatMessageRequest request, CancellationToken cancellationToken)
    {
        Response.ContentType = "application/x-ndjson; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";
        await chatService.StreamReplyAsync(CurrentUserId(), conversationId, request, Response.Body, cancellationToken);
    }

    private Guid CurrentUserId()
        => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
            ? userId
            : throw new AppException(ReturnCodes.Unauthorized);
}

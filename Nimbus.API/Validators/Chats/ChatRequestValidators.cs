using FluentValidation;
using Nimbus.Domain.Dtos.Chats;

namespace Nimbus.API.Validators.Chats;

public class CreateChatConversationRequestValidator : AbstractValidator<CreateChatConversationRequest>
{
    public CreateChatConversationRequestValidator()
    {
        RuleFor(x => x.Title).MaximumLength(200);
    }
}

public class RenameChatConversationRequestValidator : AbstractValidator<RenameChatConversationRequest>
{
    public RenameChatConversationRequestValidator()
    {
        RuleFor(x => x.Title)
            .Must(title => !string.IsNullOrWhiteSpace(title)).WithMessage("'Title' must not be empty.")
            .MaximumLength(200);
    }
}

public class SendChatMessageRequestValidator : AbstractValidator<SendChatMessageRequest>
{
    public SendChatMessageRequestValidator()
    {
        RuleFor(x => x.Query)
            .Must(query => !string.IsNullOrWhiteSpace(query)).WithMessage("'Query' must not be empty.")
            .MaximumLength(4000);

        RuleFor(x => x.Mode)
            .Must(mode => mode is not null && ChatModes.All.Contains(mode))
            .WithMessage($"'Mode' must be one of: {string.Join(", ", ChatModes.All)}.");
    }
}

public class ChatConversationSearchRequestValidator : AbstractValidator<ChatConversationSearchRequest>
{
    public ChatConversationSearchRequestValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public class ChatMessagesRequestValidator : AbstractValidator<ChatMessagesRequest>
{
    public ChatMessagesRequestValidator()
    {
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

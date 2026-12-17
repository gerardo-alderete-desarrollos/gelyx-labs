namespace GelyxLabs.Application.Features.GelyxAi;

using FluentValidation;

public sealed class UpdateAgentCommandValidator : AbstractValidator<UpdateAgentCommand>
{
    public UpdateAgentCommandValidator()
    {
        RuleFor(command => command.Key).NotEmpty().MaximumLength(50);
        RuleFor(command => command.SystemPrompt).NotEmpty().MaximumLength(20000);
        RuleFor(command => command.Model).MaximumLength(100);
        RuleFor(command => command.Temperature).InclusiveBetween(0m, 2m).When(command => command.Temperature is not null);
        RuleFor(command => command.MaxToolIterations).InclusiveBetween(1, 10);
        RuleFor(command => command.Tools).Must(tools => tools is null || tools.Count <= 50);
    }
}

public sealed class SendChatMessageCommandValidator : AbstractValidator<SendChatMessageCommand>
{
    public SendChatMessageCommandValidator()
    {
        RuleFor(command => command.AgentKey).NotEmpty().MaximumLength(50);
        RuleFor(command => command.Message).NotEmpty().MaximumLength(4000);
    }
}

public sealed class CreateKnowledgeCommandValidator : AbstractValidator<CreateKnowledgeCommand>
{
    public CreateKnowledgeCommandValidator()
    {
        RuleFor(command => command.Title).NotEmpty().MaximumLength(300);
        RuleFor(command => command.Content).NotEmpty().MaximumLength(100000);
    }
}

public sealed class GetConversationsQueryValidator : AbstractValidator<GetConversationsQuery>
{
    public GetConversationsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

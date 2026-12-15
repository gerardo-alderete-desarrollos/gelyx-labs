namespace GelyxLabs.Application.Features.Nps;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Domain.Errors;

public sealed record SendNpsSurveyCommand(Guid ClientProjectId) : ICommand<NpsSurveyDto>;
public sealed record GetNpsQuery : IQuery<NpsSummaryDto>;
public sealed record GetPublicNpsQuery(string Token) : IQuery<PublicNpsDto>;
public sealed record SubmitNpsCommand(string Token, int Score, string? Comment) : ICommand<PublicNpsDto>;

public sealed record NpsSurveyDto(
    Guid Id,
    Guid ClientProjectId,
    string ProjectName,
    string Email,
    string? Name,
    string Status,
    int? Score,
    string? Comment,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? AnsweredAt);

public sealed record NpsSummaryDto(
    int Total,
    int Answered,
    int Promoters,
    int Passives,
    int Detractors,
    int Score,
    IReadOnlyList<NpsSurveyDto> Surveys);

public sealed record PublicNpsDto(string ProjectName, string? Name, string Status, int? Score, string? Comment);

public interface INpsRepository
{
    Task<GelyxLabs.Domain.Entities.ClientProject?> FindProjectAsync(Guid id, CancellationToken cancellationToken);
    Task<GelyxLabs.Domain.Entities.Lead?> FindLeadAsync(Guid id, CancellationToken cancellationToken);
    Task<GelyxLabs.Domain.Entities.NpsSurvey?> FindByTokenAsync(string token, CancellationToken cancellationToken);
    Task<GelyxLabs.Domain.Entities.NpsSurvey?> FindByProjectAsync(Guid projectId, CancellationToken cancellationToken);
    Task AddAsync(GelyxLabs.Domain.Entities.NpsSurvey survey, CancellationToken cancellationToken);
    Task<IReadOnlyList<NpsSurveyDto>> GetAllAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public static class NpsScore
{
    public const int PromoterThreshold = 9;
    public const int DetractorThreshold = 6;

    /// <summary>
    /// NPS = % promoters (9-10) - % detractors (0-6), rounded away from zero.
    /// Passives (7-8) count in the denominator only.
    /// </summary>
    public static int Calculate(IReadOnlyCollection<int> scores)
    {
        if (scores.Count == 0) return 0;
        var promoters = scores.Count(score => score >= PromoterThreshold);
        var detractors = scores.Count(score => score <= DetractorThreshold);
        return (int)Math.Round((promoters - detractors) * 100d / scores.Count, MidpointRounding.AwayFromZero);
    }
}

public static class NpsError
{
    public static readonly Error NotFound = new("nps_not_found", "The NPS survey was not found.");
    public static readonly Error AlreadyAnswered = new("nps_already_answered", "This survey was already answered.");
    public static readonly Error InvalidScore = new("nps_invalid_score", "The score must be between 0 and 10.");
    public static readonly Error EmailRequired = new("nps_email_required", "The project has no contact email for the survey.");
}

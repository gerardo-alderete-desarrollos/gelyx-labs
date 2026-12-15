namespace GelyxLabs.Application.Features.Nps;

using System.Security.Cryptography;
using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;

public sealed class SendNpsSurveyHandler(
    INpsRepository repository,
    IEmailQueue emailQueue,
    IConfiguration configuration,
    IAuditLogger auditLogger) : ICommandHandler<SendNpsSurveyCommand, NpsSurveyDto>
{
    public async Task<Result<NpsSurveyDto>> Handle(SendNpsSurveyCommand command, CancellationToken cancellationToken)
    {
        var project = await repository.FindProjectAsync(command.ClientProjectId, cancellationToken);
        if (project is null) return Result.Failure<NpsSurveyDto>(ClientProjectsError.ProjectNotFound);

        var lead = project.LeadId is null ? null : await repository.FindLeadAsync(project.LeadId.Value, cancellationToken);
        if (string.IsNullOrWhiteSpace(lead?.Email)) return Result.Failure<NpsSurveyDto>(NpsError.EmailRequired);

        var survey = await repository.FindByProjectAsync(project.Id, cancellationToken);
        if (survey?.Status == "answered") return Result.Failure<NpsSurveyDto>(NpsError.AlreadyAnswered);
        if (survey is null)
        {
            survey = new NpsSurvey
            {
                ClientProjectId = project.Id,
                Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(),
                Email = lead.Email,
                Name = lead.Name
            };
            await repository.AddAsync(survey, cancellationToken);
        }

        survey.SentAt = DateTimeOffset.UtcNow;
        await repository.SaveChangesAsync(cancellationToken);

        var baseUrl = (configuration["Web:PublicBaseUrl"] ?? "https://gelyxs-labs.vercel.app").TrimEnd('/');
        var html = EmailLayout.Wrap(
            "¿Cómo calificas tu experiencia?",
            $"""
            <p>Hola {System.Net.WebUtility.HtmlEncode(lead.Name)}:</p>
            <p>Nos encantaría saber cómo fue tu experiencia con <strong>{System.Net.WebUtility.HtmlEncode(project.Name)}</strong>. Solo toma un minuto.</p>
            """,
            "Responder encuesta", $"{baseUrl}/nps/{survey.Token}");
        await emailQueue.EnqueueAsync(
            new EmailMessage(lead.Email, $"¿Nos calificas? {project.Name} - GELYX Labs", html, "es"),
            cancellationToken);
        await auditLogger.LogAsync("nps.sent", "client_project", project.Id.ToString(),
            new Dictionary<string, object?> { ["surveyId"] = survey.Id, ["email"] = lead.Email }, cancellationToken);

        return Result.Success(new NpsSurveyDto(survey.Id, project.Id, project.Name, survey.Email, survey.Name,
            survey.Status, survey.Score, survey.Comment, survey.CreatedAt, survey.SentAt, survey.AnsweredAt));
    }
}

public sealed class GetNpsHandler(INpsRepository repository) : IQueryHandler<GetNpsQuery, NpsSummaryDto>
{
    public async Task<Result<NpsSummaryDto>> Handle(GetNpsQuery query, CancellationToken cancellationToken)
    {
        var surveys = await repository.GetAllAsync(cancellationToken);
        var scores = surveys.Where(survey => survey.Score is not null).Select(survey => survey.Score!.Value).ToArray();
        return Result.Success(new NpsSummaryDto(
            surveys.Count,
            scores.Length,
            scores.Count(score => score >= NpsScore.PromoterThreshold),
            scores.Count(score => score is > NpsScore.DetractorThreshold and < NpsScore.PromoterThreshold),
            scores.Count(score => score <= NpsScore.DetractorThreshold),
            NpsScore.Calculate(scores),
            surveys));
    }
}

public sealed class GetPublicNpsHandler(INpsRepository repository) : IQueryHandler<GetPublicNpsQuery, PublicNpsDto>
{
    public async Task<Result<PublicNpsDto>> Handle(GetPublicNpsQuery query, CancellationToken cancellationToken)
    {
        var survey = await repository.FindByTokenAsync(query.Token, cancellationToken);
        if (survey is null) return Result.Failure<PublicNpsDto>(NpsError.NotFound);
        var project = await repository.FindProjectAsync(survey.ClientProjectId, cancellationToken);
        return Result.Success(new PublicNpsDto(project?.Name ?? "Proyecto", survey.Name, survey.Status, survey.Score, survey.Comment));
    }
}

public sealed class SubmitNpsHandler(INpsRepository repository) : ICommandHandler<SubmitNpsCommand, PublicNpsDto>
{
    public async Task<Result<PublicNpsDto>> Handle(SubmitNpsCommand command, CancellationToken cancellationToken)
    {
        if (command.Score is < 0 or > 10) return Result.Failure<PublicNpsDto>(NpsError.InvalidScore);

        var survey = await repository.FindByTokenAsync(command.Token, cancellationToken);
        if (survey is null) return Result.Failure<PublicNpsDto>(NpsError.NotFound);
        if (survey.Status == "answered") return Result.Failure<PublicNpsDto>(NpsError.AlreadyAnswered);

        survey.Score = command.Score;
        survey.Comment = string.IsNullOrWhiteSpace(command.Comment) ? null : command.Comment.Trim()[..Math.Min(command.Comment.Trim().Length, 2000)];
        survey.Status = "answered";
        survey.AnsweredAt = DateTimeOffset.UtcNow;
        await repository.SaveChangesAsync(cancellationToken);

        var project = await repository.FindProjectAsync(survey.ClientProjectId, cancellationToken);
        return Result.Success(new PublicNpsDto(project?.Name ?? "Proyecto", survey.Name, survey.Status, survey.Score, survey.Comment));
    }
}

namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.Nps;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class NpsRepository(AppDbContext context) : INpsRepository
{
    public Task<ClientProject?> FindProjectAsync(Guid id, CancellationToken cancellationToken) =>
        context.ClientProjects.SingleOrDefaultAsync(project => project.Id == id, cancellationToken);

    public Task<Lead?> FindLeadAsync(Guid id, CancellationToken cancellationToken) =>
        context.Leads.SingleOrDefaultAsync(lead => lead.Id == id, cancellationToken);

    public Task<NpsSurvey?> FindByTokenAsync(string token, CancellationToken cancellationToken) =>
        context.NpsSurveys.SingleOrDefaultAsync(survey => survey.Token == token, cancellationToken);

    public Task<NpsSurvey?> FindByProjectAsync(Guid projectId, CancellationToken cancellationToken) =>
        context.NpsSurveys.SingleOrDefaultAsync(survey => survey.ClientProjectId == projectId, cancellationToken);

    public async Task AddAsync(NpsSurvey survey, CancellationToken cancellationToken) =>
        await context.NpsSurveys.AddAsync(survey, cancellationToken);

    public async Task<IReadOnlyList<NpsSurveyDto>> GetAllAsync(CancellationToken cancellationToken) =>
        await (from survey in context.NpsSurveys.AsNoTracking()
               join project in context.ClientProjects on survey.ClientProjectId equals project.Id into projects
               from project in projects.DefaultIfEmpty()
               orderby survey.CreatedAt descending
               select new NpsSurveyDto(
                   survey.Id,
                   survey.ClientProjectId,
                   project != null ? project.Name : "-",
                   survey.Email,
                   survey.Name,
                   survey.Status,
                   survey.Score,
                   survey.Comment,
                   survey.CreatedAt,
                   survey.SentAt,
                   survey.AnsweredAt))
            .ToArrayAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        context.SaveChangesAsync(cancellationToken);
}

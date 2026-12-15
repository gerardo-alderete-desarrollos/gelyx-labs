namespace GelyxLabs.Application.Features.Catalog;

using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;

public sealed class GetCatalogHandler(ICatalogRepository repository)
    : IQueryHandler<GetCatalogQuery, IReadOnlyList<CatalogItemDto>>
{
    public async Task<Result<IReadOnlyList<CatalogItemDto>>> Handle(GetCatalogQuery query, CancellationToken cancellationToken) =>
        Result.Success(await repository.GetAllAsync(cancellationToken));
}

public sealed class GetPublicCatalogHandler(ICatalogRepository repository)
    : IQueryHandler<GetPublicCatalogQuery, PublicCatalogDto>
{
    public async Task<Result<PublicCatalogDto>> Handle(GetPublicCatalogQuery query, CancellationToken cancellationToken)
    {
        var active = await repository.GetActiveAsync(cancellationToken);
        return Result.Success(new PublicCatalogDto(
            Entries(active, CatalogKinds.Package),
            Entries(active, CatalogKinds.Extra),
            Entries(active, CatalogKinds.Support)));
    }

    private static IReadOnlyList<PublicCatalogEntryDto> Entries(IReadOnlyList<CatalogItemDto> items, string kind) =>
        items.Where(item => item.Kind == kind)
            .OrderBy(item => item.SortOrder)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .Select(item => new PublicCatalogEntryDto(item.Key, item.Name, item.Price))
            .ToArray();
}

public sealed class UpdateCatalogHandler(ICatalogRepository repository, IAuditLogger auditLogger)
    : ICommandHandler<UpdateCatalogCommand, IReadOnlyList<CatalogItemDto>>
{
    public async Task<Result<IReadOnlyList<CatalogItemDto>>> Handle(UpdateCatalogCommand command, CancellationToken cancellationToken)
    {
        var normalized = command.Items
            .Select(item => item with
            {
                Kind = item.Kind.Trim().ToLowerInvariant(),
                Key = item.Key.Trim().ToLowerInvariant(),
                Name = item.Name.Trim()
            })
            .ToArray();

        var error = CatalogRules.Validate(normalized);
        if (error is not null) return Result.Failure<IReadOnlyList<CatalogItemDto>>(error);

        var saved = await repository.ReplaceAsync(normalized, cancellationToken);
        await auditLogger.LogAsync(
            "catalog.updated",
            "catalog",
            null,
            new Dictionary<string, object?>
            {
                ["items"] = saved.Count,
                ["packages"] = saved.Count(item => item.Kind == CatalogKinds.Package),
                ["extras"] = saved.Count(item => item.Kind == CatalogKinds.Extra),
                ["supportPlans"] = saved.Count(item => item.Kind == CatalogKinds.Support)
            },
            cancellationToken);
        return Result.Success(saved);
    }
}

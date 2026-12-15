namespace GelyxLabs.Application.Features.Catalog;

using GelyxLabs.Application.Abstractions.Cqrs;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Domain.Errors;

public sealed record CatalogItemDto(
    Guid Id,
    string Kind,
    string Key,
    string Name,
    decimal Price,
    bool IsActive,
    int SortOrder);

public sealed record CatalogItemInput(
    string Kind,
    string Key,
    string Name,
    decimal Price,
    bool IsActive,
    int SortOrder);

public sealed record PublicCatalogEntryDto(string Id, string Name, decimal Price);

public sealed record PublicCatalogDto(
    IReadOnlyList<PublicCatalogEntryDto> Packages,
    IReadOnlyList<PublicCatalogEntryDto> Extras,
    IReadOnlyList<PublicCatalogEntryDto> SupportPlans);

public sealed record GetCatalogQuery : IQuery<IReadOnlyList<CatalogItemDto>>;
public sealed record GetPublicCatalogQuery : IQuery<PublicCatalogDto>;
public sealed record UpdateCatalogCommand(IReadOnlyList<CatalogItemInput> Items) : ICommand<IReadOnlyList<CatalogItemDto>>;

public interface ICatalogRepository
{
    Task<IReadOnlyList<CatalogItemDto>> GetAllAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CatalogItemDto>> GetActiveAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CatalogItemDto>> ReplaceAsync(IReadOnlyList<CatalogItemInput> items, CancellationToken cancellationToken);
}

public static class CatalogError
{
    public static readonly Error Invalid =
        new("catalog_invalid", "The catalog payload is invalid.");

    public static readonly Error DuplicateKey =
        new("catalog_key_duplicated", "Each catalog entry needs a unique kind and key.");

    public static readonly Error PackageRequired =
        new("catalog_package_required", "The catalog needs at least one active package.");
}

public static class CatalogRules
{
    public const int MaxItems = 200;
    public const decimal MaxPrice = 1_000_000m;

    /// <summary>
    /// Extras generated from the selected support plan. They are not stored in
    /// the catalog, so an admin cannot create an entry with the same key.
    /// </summary>
    public static readonly IReadOnlySet<string> ReservedExtraKeys =
        new HashSet<string>(["plan-mensual", "plan-anual"], StringComparer.OrdinalIgnoreCase);

    private static readonly System.Text.RegularExpressions.Regex KeyPattern =
        new("^[a-z0-9][a-z0-9-]*$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    public static Error? Validate(IReadOnlyList<CatalogItemInput> items)
    {
        if (items.Count is 0 or > MaxItems) return CatalogError.Invalid;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (!CatalogKinds.All.Contains(item.Kind)) return CatalogError.Invalid;
            if (item.Key.Length is 0 or > 100 || !KeyPattern.IsMatch(item.Key)) return CatalogError.Invalid;
            if (string.IsNullOrWhiteSpace(item.Name) || item.Name.Length > 200) return CatalogError.Invalid;
            if (item.Price < 0 || item.Price > MaxPrice) return CatalogError.Invalid;
            if (item.SortOrder < 0) return CatalogError.Invalid;
            if (item.Kind == CatalogKinds.Extra && ReservedExtraKeys.Contains(item.Key)) return CatalogError.Invalid;
            if (!seen.Add($"{item.Kind}:{item.Key}")) return CatalogError.DuplicateKey;
        }

        if (!items.Any(item => item.Kind == CatalogKinds.Package && item.IsActive)) return CatalogError.PackageRequired;
        return null;
    }
}

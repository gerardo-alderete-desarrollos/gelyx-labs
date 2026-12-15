namespace GelyxLabs.Application.Features.Leads;

using GelyxLabs.Application.Features.Catalog;
using GelyxLabs.Domain.Entities;

/// <summary>
/// Server-side source of truth for the landing cotizador. The client sends its
/// selection, but names and prices are always taken from the catalog in the
/// database: the payload is never trusted.
/// </summary>
public static class QuoteCatalog
{
    public sealed record Package(string Id, string Name, decimal Price);
    public sealed record Extra(string Id, string Label, decimal Price);
    public sealed record SupportPlan(string Id, string Name, decimal Monthly);

    public const string MonthlySupportKey = "plan-mensual";
    public const string AnnualSupportKey = "plan-anual";

    /// <summary>
    /// Rebuilds the quote with catalog prices. Returns null when there is no
    /// recognizable package (the lead is still captured, only the quote is dropped).
    /// </summary>
    public static LeadQuoteDto? Normalize(LeadQuoteDto? quote, IEnumerable<CatalogItemDto> catalog)
    {
        if (quote is null || string.IsNullOrWhiteSpace(quote.PackageId)) return null;

        var active = catalog.Where(item => item.IsActive).ToArray();
        var packages = active.Where(item => item.Kind == CatalogKinds.Package)
            .ToDictionary(item => item.Key, item => new Package(item.Key, item.Name, item.Price), StringComparer.OrdinalIgnoreCase);
        var catalogExtras = active.Where(item => item.Kind == CatalogKinds.Extra)
            .ToDictionary(item => item.Key, item => new Extra(item.Key, item.Name, item.Price), StringComparer.OrdinalIgnoreCase);
        var supportPlans = active.Where(item => item.Kind == CatalogKinds.Support)
            .ToDictionary(item => item.Key, item => new SupportPlan(item.Key, item.Name, item.Price), StringComparer.OrdinalIgnoreCase);

        if (!packages.TryGetValue(quote.PackageId, out var package)) return null;

        var supportPlan = quote.SupportPlanId is not null && supportPlans.TryGetValue(quote.SupportPlanId, out var plan)
            ? plan
            : null;

        var extras = new List<QuoteItemDto>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var extra in quote.Extras ?? [])
        {
            var id = extra.Id?.Trim();
            if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) continue;
            if (catalogExtras.TryGetValue(id, out var catalogExtra))
            {
                extras.Add(new QuoteItemDto(id, catalogExtra.Label, catalogExtra.Price));
            }
            else if (supportPlan is not null && id.Equals(MonthlySupportKey, StringComparison.OrdinalIgnoreCase))
            {
                extras.Add(new QuoteItemDto(MonthlySupportKey, $"Plan mantenimiento mensual ({supportPlan.Name})", supportPlan.Monthly));
            }
            else if (supportPlan is not null && id.Equals(AnnualSupportKey, StringComparison.OrdinalIgnoreCase))
            {
                extras.Add(new QuoteItemDto(AnnualSupportKey, $"Plan soporte anual ({supportPlan.Name})", Math.Round(supportPlan.Monthly * 12 * 0.9m)));
            }
            // Unknown extras are dropped.
        }

        var hasSupport = extras.Any(extra => extra.Id is MonthlySupportKey or AnnualSupportKey);
        var scope = (quote.Scope ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim())
            .Where(item => item.Length <= 200)
            .Take(20)
            .ToArray();

        return new LeadQuoteDto(
            package.Id,
            package.Name,
            package.Price,
            extras,
            scope,
            hasSupport ? supportPlan?.Id : null,
            hasSupport ? supportPlan?.Name : null,
            extras.Any(extra => extra.Id == AnnualSupportKey) ? true : null,
            package.Price + extras.Sum(extra => extra.Price),
            "MXN",
            DateTimeOffset.UtcNow);
    }
}

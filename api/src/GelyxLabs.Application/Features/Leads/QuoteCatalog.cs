namespace GelyxLabs.Application.Features.Leads;

/// <summary>
/// Server-side source of truth for the landing cotizador. The client sends its
/// selection, but prices are always taken from here: the payload is never trusted.
/// </summary>
public static class QuoteCatalog
{
    public sealed record Package(string Id, string Name, decimal Price);

    private static readonly Dictionary<string, Package> Packages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["landing"] = new("landing", "Landing Express", 2990),
        ["web"] = new("web", "Web Corporativa", 6990),
        ["ecommerce"] = new("ecommerce", "Tienda en línea", 9990),
        ["sistema"] = new("sistema", "Software a la medida", 29900)
    };

    private static readonly Dictionary<string, string> FixedExtras = new(StringComparer.OrdinalIgnoreCase)
    {
        ["bloques"] = "Landing Negocio (hasta 8 bloques)",
        ["blog"] = "Blog / sección de noticias",
        ["seo"] = "SEO inicial + analítica",
        ["copy"] = "Redacción de textos",
        ["wa"] = "Chat WhatsApp Pro / automatización",
        ["catalog"] = "Carga extra de catálogo (+20 prod.)",
        ["dominio-com"] = "Dominio .com (primer año)",
        ["dominio-commx"] = "Dominio .com.mx (primer año)",
        ["logo"] = "Diseño de logo (opcional)"
    };

    private static readonly Dictionary<string, decimal> FixedExtraPrices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["bloques"] = 2000,
        ["blog"] = 1500,
        ["seo"] = 1200,
        ["copy"] = 1500,
        ["wa"] = 1200,
        ["catalog"] = 2000,
        ["dominio-com"] = 230,
        ["dominio-commx"] = 345,
        ["logo"] = 5000
    };

    private static readonly Dictionary<string, (string Name, decimal Monthly)> SupportPlans = new(StringComparer.OrdinalIgnoreCase)
    {
        ["esencial"] = ("Esencial", 490),
        ["negocio"] = ("Negocio", 890),
        ["premium"] = ("Premium", 1790)
    };

    /// <summary>
    /// Rebuilds the quote with catalog prices. Returns null when there is no
    /// recognizable package (the lead is still captured, only the quote is dropped).
    /// </summary>
    public static LeadQuoteDto? Normalize(LeadQuoteDto? quote)
    {
        if (quote is null || string.IsNullOrWhiteSpace(quote.PackageId)) return null;
        if (!Packages.TryGetValue(quote.PackageId, out var package)) return null;

        var supportPlan = quote.SupportPlanId is not null && SupportPlans.TryGetValue(quote.SupportPlanId, out var plan)
            ? (Name: plan.Name, Monthly: plan.Monthly)
            : ((string Name, decimal Monthly)?)null;

        var extras = new List<QuoteItemDto>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var extra in quote.Extras ?? [])
        {
            var id = extra.Id?.Trim();
            if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) continue;
            if (FixedExtras.TryGetValue(id, out var label))
            {
                extras.Add(new QuoteItemDto(id, label, FixedExtraPrices[id]));
            }
            else if (supportPlan is not null && id.Equals("plan-mensual", StringComparison.OrdinalIgnoreCase))
            {
                extras.Add(new QuoteItemDto("plan-mensual", $"Plan mantenimiento mensual ({supportPlan.Value.Name})", supportPlan.Value.Monthly));
            }
            else if (supportPlan is not null && id.Equals("plan-anual", StringComparison.OrdinalIgnoreCase))
            {
                extras.Add(new QuoteItemDto("plan-anual", $"Plan soporte anual ({supportPlan.Value.Name})", Math.Round(supportPlan.Value.Monthly * 12 * 0.9m)));
            }
            // Unknown extras are dropped.
        }

        var hasSupport = extras.Any(e => e.Id is "plan-mensual" or "plan-anual");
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
            hasSupport ? quote.SupportPlanId : null,
            hasSupport ? supportPlan?.Name : null,
            extras.Any(e => e.Id == "plan-anual") ? true : null,
            package.Price + extras.Sum(e => e.Price),
            "MXN",
            DateTimeOffset.UtcNow);
    }
}

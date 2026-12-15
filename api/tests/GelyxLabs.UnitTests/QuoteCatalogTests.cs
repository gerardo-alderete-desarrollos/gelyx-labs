using GelyxLabs.Application.Features.Catalog;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Domain.Entities;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class QuoteCatalogTests
{
    private static IReadOnlyList<CatalogItemDto> DefaultCatalog(params CatalogItemInput[] replacements) =>
        CatalogDefaults.Items
            .Where(item => replacements.All(replacement => replacement.Kind != item.Kind || replacement.Key != item.Key))
            .Concat(replacements)
            .Select(item => new CatalogItemDto(Guid.NewGuid(), item.Kind, item.Key, item.Name, item.Price, item.IsActive, item.SortOrder))
            .ToArray();

    [Fact]
    public void Normalize_IgnoresTamperedPricesAndRecomputesTheTotal()
    {
        var tampered = new LeadQuoteDto(
            "landing", "Landing Express", 1,
            [new QuoteItemDto("seo", "SEO inicial + analítica", 1)],
            ["Hasta 5 bloques"],
            null, null, null,
            2,
            "MXN",
            DateTimeOffset.UtcNow);

        var normalized = QuoteCatalog.Normalize(tampered, DefaultCatalog());

        Assert.NotNull(normalized);
        Assert.Equal(2990, normalized!.BasePrice);
        Assert.Equal(1200, normalized.Extras!.Single().Price);
        Assert.Equal(4190, normalized.Subtotal);
        Assert.Equal("Landing Express", normalized.PackageName);
    }

    [Fact]
    public void Normalize_DropsUnknownExtrasAndDuplicates()
    {
        var quote = new LeadQuoteDto(
            "web", "Hack", 99999,
            [
                new QuoteItemDto("seo", "SEO", 1),
                new QuoteItemDto("seo", "SEO repetido", 1),
                new QuoteItemDto("hack", "Extra inventado", 999999)
            ],
            [], null, null, null, 999999, "MXN", null);

        var normalized = QuoteCatalog.Normalize(quote, DefaultCatalog());

        Assert.NotNull(normalized);
        Assert.Single(normalized!.Extras!);
        Assert.Equal(6990 + 1200, normalized.Subtotal);
    }

    [Fact]
    public void Normalize_PricesSupportExtrasFromTheSelectedPlan()
    {
        var monthly = QuoteCatalog.Normalize(new LeadQuoteDto(
            "landing", "x", 0, [new QuoteItemDto("plan-mensual", "x", 1)], [], "premium", "Hack", null, 0, "MXN", null), DefaultCatalog());
        Assert.Equal(1790, monthly!.Extras!.Single().Price);
        Assert.Equal("Premium", monthly.SupportPlanName);

        var annual = QuoteCatalog.Normalize(new LeadQuoteDto(
            "landing", "x", 0, [new QuoteItemDto("plan-anual", "x", 1)], [], "negocio", "Hack", null, 0, "MXN", null), DefaultCatalog());
        Assert.Equal(9612, annual!.Extras!.Single().Price); // 890 * 12 * 0.9
        Assert.True(annual.AnnualSupport);

        var invalidPlan = QuoteCatalog.Normalize(new LeadQuoteDto(
            "landing", "x", 0, [new QuoteItemDto("plan-mensual", "x", 1)], [], "inventado", "Inventado", null, 0, "MXN", null), DefaultCatalog());
        Assert.Empty(invalidPlan!.Extras!);
        Assert.Null(invalidPlan.SupportPlanName);
    }

    [Fact]
    public void Normalize_UsesThePricesStoredInTheCatalog()
    {
        var normalized = QuoteCatalog.Normalize(
            new LeadQuoteDto("landing", "x", 0, [new QuoteItemDto("seo", "x", 1)], [], null, null, null, 0, "MXN", null),
            DefaultCatalog(
                new CatalogItemInput(CatalogKinds.Package, "landing", "Landing Editada", 3500, true, 10),
                new CatalogItemInput(CatalogKinds.Extra, "seo", "SEO editado", 1500, true, 30)));

        Assert.Equal(3500, normalized!.BasePrice);
        Assert.Equal("Landing Editada", normalized.PackageName);
        Assert.Equal("SEO editado", normalized.Extras!.Single().Label);
        Assert.Equal(5000, normalized.Subtotal);
    }

    [Fact]
    public void Normalize_DropsInactiveCatalogEntries()
    {
        var normalized = QuoteCatalog.Normalize(
            new LeadQuoteDto("landing", "x", 0, [new QuoteItemDto("seo", "x", 1)], [], "esencial", "x", null, 0, "MXN", null),
            DefaultCatalog(
                new CatalogItemInput(CatalogKinds.Extra, "seo", "SEO", 1200, false, 30),
                new CatalogItemInput(CatalogKinds.Support, "esencial", "Esencial", 490, false, 10)));

        Assert.Empty(normalized!.Extras!);
        Assert.Null(normalized.SupportPlanId);
        Assert.Equal(2990, normalized.Subtotal);
    }

    [Fact]
    public void Normalize_ReturnsNullForUnknownPackage()
    {
        Assert.Null(QuoteCatalog.Normalize(null, DefaultCatalog()));
        Assert.Null(QuoteCatalog.Normalize(new LeadQuoteDto("inventado", "x", 1, [], [], null, null, null, 1, "MXN", null), DefaultCatalog()));
    }
}

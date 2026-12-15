using GelyxLabs.Application.Features.Leads;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class QuoteCatalogTests
{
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

        var normalized = QuoteCatalog.Normalize(tampered);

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

        var normalized = QuoteCatalog.Normalize(quote);

        Assert.NotNull(normalized);
        Assert.Single(normalized!.Extras!);
        Assert.Equal(6990 + 1200, normalized.Subtotal);
    }

    [Fact]
    public void Normalize_PricesSupportExtrasFromTheSelectedPlan()
    {
        var monthly = QuoteCatalog.Normalize(new LeadQuoteDto(
            "landing", "x", 0, [new QuoteItemDto("plan-mensual", "x", 1)], [], "premium", "Hack", null, 0, "MXN", null));
        Assert.Equal(1790, monthly!.Extras!.Single().Price);
        Assert.Equal("Premium", monthly.SupportPlanName);

        var annual = QuoteCatalog.Normalize(new LeadQuoteDto(
            "landing", "x", 0, [new QuoteItemDto("plan-anual", "x", 1)], [], "negocio", "Hack", null, 0, "MXN", null));
        Assert.Equal(9612, annual!.Extras!.Single().Price); // 890 * 12 * 0.9
        Assert.True(annual.AnnualSupport);

        var invalidPlan = QuoteCatalog.Normalize(new LeadQuoteDto(
            "landing", "x", 0, [new QuoteItemDto("plan-mensual", "x", 1)], [], "inventado", "Inventado", null, 0, "MXN", null));
        Assert.Empty(invalidPlan!.Extras!);
        Assert.Null(invalidPlan.SupportPlanName);
    }

    [Fact]
    public void Normalize_ReturnsNullForUnknownPackage()
    {
        Assert.Null(QuoteCatalog.Normalize(null));
        Assert.Null(QuoteCatalog.Normalize(new LeadQuoteDto("inventado", "x", 1, [], [], null, null, null, 1, "MXN", null)));
    }
}

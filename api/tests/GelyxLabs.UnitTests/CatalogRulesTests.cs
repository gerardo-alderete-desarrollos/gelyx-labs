using GelyxLabs.Application.Features.Catalog;
using GelyxLabs.Domain.Entities;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class CatalogRulesTests
{
    private static CatalogItemInput Item(
        string kind = CatalogKinds.Extra,
        string key = "seo",
        string name = "SEO",
        decimal price = 1200,
        bool isActive = true,
        int sortOrder = 10) => new(kind, key, name, price, isActive, sortOrder);

    [Fact]
    public void Validate_AcceptsTheDefaultCatalog()
    {
        Assert.Null(CatalogRules.Validate(CatalogDefaults.Items));
    }

    [Fact]
    public void Validate_RejectsEmptyAndOversizedCatalogs()
    {
        Assert.Equal("catalog_invalid", CatalogRules.Validate([])!.Code);
        Assert.Equal(
            "catalog_invalid",
            CatalogRules.Validate(Enumerable.Range(0, CatalogRules.MaxItems + 1)
                .Select(index => Item(key: $"extra-{index}"))
                .ToArray())!.Code);
    }

    [Fact]
    public void Validate_RequiresAtLeastOneActivePackage()
    {
        Assert.Equal("catalog_package_required", CatalogRules.Validate([Item(kind: CatalogKinds.Support)])!.Code);
        Assert.Equal(
            "catalog_package_required",
            CatalogRules.Validate([Item(kind: CatalogKinds.Package, key: "landing", isActive: false)])!.Code);
    }

    [Fact]
    public void Validate_RejectsDuplicatedKindAndKey()
    {
        Assert.Equal(
            "catalog_key_duplicated",
            CatalogRules.Validate([
                Item(kind: CatalogKinds.Package, key: "landing"),
                Item(kind: CatalogKinds.Package, key: "landing")
            ])!.Code);

        // The same key in a different kind is valid.
        Assert.Null(CatalogRules.Validate([
            Item(kind: CatalogKinds.Package, key: "landing"),
            Item(kind: CatalogKinds.Extra, key: "landing")
        ]));
    }

    [Fact]
    public void Validate_RejectsReservedSupportExtraKeys()
    {
        Assert.Equal("catalog_invalid", CatalogRules.Validate([Item(key: "plan-mensual")])!.Code);
        Assert.Equal("catalog_invalid", CatalogRules.Validate([Item(key: "plan-anual")])!.Code);
    }

    [Theory]
    [InlineData(CatalogKinds.Extra, "SEO", "SEO", 1200)]          // uppercase key
    [InlineData(CatalogKinds.Extra, "con espacio", "SEO", 1200)]  // invalid characters
    [InlineData("inventado", "seo", "SEO", 1200)]                 // unknown kind
    [InlineData(CatalogKinds.Extra, "seo", "", 1200)]             // missing name
    [InlineData(CatalogKinds.Extra, "seo", "SEO", -1)]            // negative price
    public void Validate_RejectsInvalidEntries(string kind, string key, string name, decimal price)
    {
        Assert.Equal("catalog_invalid", CatalogRules.Validate([Item(kind, key, name, price)])!.Code);
    }
}

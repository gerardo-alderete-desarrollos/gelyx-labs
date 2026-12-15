namespace GelyxLabs.Domain.Entities;

/// <summary>
/// An entry of the commercial catalog used by the landing quote calculator.
/// The landing sends its selection, but the API always prices it from here.
/// </summary>
public class CatalogItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Kind { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }
}

public static class CatalogKinds
{
    public const string Package = "package";
    public const string Extra = "extra";
    public const string Support = "support";

    public static readonly IReadOnlySet<string> All =
        new HashSet<string>([Package, Extra, Support], StringComparer.Ordinal);
}

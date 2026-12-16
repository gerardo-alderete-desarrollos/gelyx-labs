namespace GelyxLabs.Application.Features.Catalog;

using GelyxLabs.Domain.Entities;

/// <summary>
/// Initial catalog, mirroring the prices the landing calculator used to ship
/// hardcoded. It is only seeded into an empty catalog so admin edits survive.
/// </summary>
public static class CatalogDefaults
{
    public static IReadOnlyList<CatalogItemInput> Items { get; } =
    [
        new(CatalogKinds.Package, "landing", "Landing Express", 2990, true, 10),
        new(CatalogKinds.Package, "web", "Web Corporativa", 6990, true, 20),
        new(CatalogKinds.Package, "ecommerce", "Tienda en línea", 9990, true, 30),
        new(CatalogKinds.Package, "sistema", "Software a la medida", 29900, true, 40),

        new(CatalogKinds.Extra, "bloques", "Landing Negocio (hasta 8 bloques)", 2000, true, 10),
        new(CatalogKinds.Extra, "blog", "Blog / sección de noticias", 1500, true, 20),
        new(CatalogKinds.Extra, "seo", "SEO inicial + analítica", 1200, true, 30),
        new(CatalogKinds.Extra, "copy", "Redacción de textos", 1500, true, 40),
        new(CatalogKinds.Extra, "wa", "Chat WhatsApp Pro / automatización", 1200, true, 50),
        new(CatalogKinds.Extra, "catalog", "Carga extra de catálogo (+20 prod.)", 2000, true, 60),
        new(CatalogKinds.Extra, "dominio-com", "Dominio .com (primer año)", 230, true, 70),
        new(CatalogKinds.Extra, "dominio-commx", "Dominio .com.mx (primer año)", 345, true, 80),
        new(CatalogKinds.Extra, "logo", "Diseño de logo (opcional)", 5000, true, 90),
        new(CatalogKinds.Extra, "ai-agents", "Integración de agentes de IA", 4900, true, 100),

        new(CatalogKinds.Support, "esencial", "Esencial", 490, true, 10),
        new(CatalogKinds.Support, "negocio", "Negocio", 890, true, 20),
        new(CatalogKinds.Support, "premium", "Premium", 1790, true, 30)
    ];
}

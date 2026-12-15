namespace GelyxLabs.Application.Features.ClientProjects;

using GelyxLabs.Domain.Entities;

/// <summary>
/// Default onboarding intake: the inputs needed to start development.
/// Category labels live in the web UI.
/// </summary>
public static class IntakeTemplate
{
    public static readonly (string Category, string Key, string Label, bool IsRequired)[] DefaultItems =
    [
        ("identity", "logo_vector", "Logotipo vectorial (SVG, AI o PDF)", true),
        ("identity", "brand_colors", "Paleta de colores de la marca", true),
        ("identity", "fonts", "Tipografías o fuentes de la marca", false),
        ("identity", "brand_manual", "Manual de marca (si existe)", false),
        ("texts", "section_content", "Textos de cada sección del sitio", true),
        ("texts", "legal_texts", "Aviso de privacidad y términos", false),
        ("images", "product_photos", "Fotos de productos o servicios", true),
        ("images", "team_photos", "Fotos del equipo o instalaciones", false),
        ("images", "video", "Video promocional (si existe)", false),
        ("products", "catalog", "Catálogo: nombres, precios y descripciones", true),
        ("products", "shipping", "Costos y zonas de envío", false),
        ("domain", "domain_name", "Dominio deseado (.com / .com.mx)", true),
        ("domain", "dns_access", "Acceso al DNS o titularidad del dominio", false),
        ("access", "email", "Correo de contacto del negocio", true),
        ("access", "socials", "Redes sociales del negocio", false),
        ("access", "payments", "Pasarela de pagos (si aplica)", false),
        ("access", "analytics", "Analítica existente (si aplica)", false),
        ("references", "liked_sites", "Sitios de referencia que te gusten", false),
        ("references", "competitors", "Competencia a revisar", false),
        ("references", "tone", "Tono de comunicación de la marca", false),
        ("functionality", "features", "Funcionalidades que necesitas", true),
        ("functionality", "users", "Usuarios o roles que usarán el sistema", false)
    ];

    public static IReadOnlyList<ProjectIntakeItem> CreateItems(Guid intakeId) =>
        DefaultItems.Select((item, index) => new ProjectIntakeItem
        {
            IntakeId = intakeId,
            Category = item.Category,
            Key = item.Key,
            Label = item.Label,
            IsRequired = item.IsRequired,
            SortOrder = (index + 1) * 10
        }).ToArray();

    public static (int RequiredTotal, int RequiredDone) Progress(IReadOnlyCollection<ProjectIntakeItem> items)
    {
        var required = items.Where(i => i.IsRequired).ToArray();
        return (required.Length, required.Count(i => i.Status is "received" or "approved"));
    }

    public static string CreateToken() =>
        Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
}

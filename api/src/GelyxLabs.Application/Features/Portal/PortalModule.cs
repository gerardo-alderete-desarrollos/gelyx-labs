namespace GelyxLabs.Application.Features.Portal;

using GelyxLabs.Domain.Entities;

public sealed class ClientPortalModule : IModuleDefinition
{
    public string Key => "client-portal";
    public string Name => "Portal del cliente";
    public string? Description => "Acceso del cliente a sus proyectos, cotizaciones y encuestas";
    public IReadOnlyDictionary<string, ModuleTranslation> Translations => new Dictionary<string, ModuleTranslation>
    {
        ["es"] = new() { Name = "Portal del cliente", Description = "Acceso del cliente a sus proyectos, cotizaciones y encuestas" },
        ["en"] = new() { Name = "Client portal", Description = "Client access to their projects, quotes and surveys" }
    };
    public string? Icon => "users";
    public string? Route => "/portal";
    public int SortOrder => 70;
    public bool IsSystem => false;

    public IEnumerable<(string Permission, string Description)> GetPermissions()
    {
        yield return ("client-portal.access", "Acceso al portal del cliente");
        yield return ("client-portal.read", "Leer la información del portal del cliente");
    }
}

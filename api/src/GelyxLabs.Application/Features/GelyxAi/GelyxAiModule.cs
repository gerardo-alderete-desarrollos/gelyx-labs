namespace GelyxLabs.Application.Features.GelyxAi;

using GelyxLabs.Application;
using GelyxLabs.Domain.Entities;

public class GelyxAiModule : IModuleDefinition
{
    public string Key => "gelyx-ai";

    public string Name => "Gelyx AI";

    public string? Description => "Agentes de IA, conversaciones y base de conocimiento";

    public IReadOnlyDictionary<string, ModuleTranslation> Translations => new Dictionary<string, ModuleTranslation>
    {
        ["es"] = new() { Name = "Gelyx AI", Description = "Agentes de IA, conversaciones y base de conocimiento" },
        ["en"] = new() { Name = "Gelyx AI", Description = "AI agents, conversations and knowledge base" }
    };

    public string? Icon => "sparkles";

    public string? Route => "/dashboard/gelyx-ai";

    public int SortOrder => 58;

    public bool IsSystem => false;

    public IEnumerable<(string Permission, string Description)> GetPermissions()
    {
        yield return ("gelyx-ai.access", "Acceso al módulo de Gelyx AI");
        yield return ("gelyx-ai.read", "Leer agentes, conversaciones y conocimiento");
        yield return ("gelyx-ai.use", "Usar el asistente y los agentes de IA");
        yield return ("gelyx-ai.manage", "Administrar agentes, herramientas y conocimiento");
    }
}

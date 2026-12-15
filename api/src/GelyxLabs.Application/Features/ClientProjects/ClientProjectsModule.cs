namespace GelyxLabs.Application.Features.ClientProjects;

using GelyxLabs.Application;
using GelyxLabs.Domain.Entities;
using System.Collections.Generic;

public class ClientProjectsModule : IModuleDefinition
{
    public string Key => "client-projects";
    public string Name => "Proyectos de clientes";
    public string? Description => "Insumos y seguimiento de proyectos contratados";
    public IReadOnlyDictionary<string, ModuleTranslation> Translations => new Dictionary<string, ModuleTranslation>
    {
        ["es"] = new() { Name = "Proyectos de clientes", Description = "Insumos y seguimiento de proyectos contratados" },
        ["en"] = new() { Name = "Client projects", Description = "Client intake and project tracking" }
    };
    public string? Icon => "folder";
    public string? Route => "/dashboard/client-projects";
    public int SortOrder => 57;
    public bool IsSystem => false;

    public IEnumerable<(string Permission, string Description)> GetPermissions()
    {
        yield return ("client-projects.access", "Acceso al módulo de proyectos de clientes");
        yield return ("client-projects.read", "Leer proyectos de clientes");
        yield return ("client-projects.create", "Crear proyectos de clientes");
        yield return ("client-projects.update", "Actualizar proyectos e insumos");
        yield return ("client-projects.delete", "Eliminar proyectos de clientes");
        yield return ("client-projects.sign", "Firmar cotizaciones por GELYX Labs (solo Admin por defecto)");
    }
}

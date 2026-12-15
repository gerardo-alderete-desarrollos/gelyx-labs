namespace GelyxLabs.Application.Features.Meetings;

using GelyxLabs.Application;
using GelyxLabs.Domain.Entities;
using System.Collections.Generic;

public class MeetingsModule : IModuleDefinition
{
    public string Key => "meetings";
    public string Name => "Reuniones";
    public string? Description => "Agendamiento y seguimiento de reuniones";
    public IReadOnlyDictionary<string, ModuleTranslation> Translations => new Dictionary<string, ModuleTranslation>
    {
        ["es"] = new() { Name = "Reuniones", Description = "Agendamiento y seguimiento de reuniones" },
        ["en"] = new() { Name = "Meetings", Description = "Meeting scheduling and tracking" }
    };
    public string? Icon => "calendar";
    public string? Route => "/dashboard/meetings";
    public int SortOrder => 56;
    public bool IsSystem => false;

    public IEnumerable<(string Permission, string Description)> GetPermissions()
    {
        yield return ("meetings.access", "Acceso al módulo de reuniones");
        yield return ("meetings.read", "Leer reuniones");
        yield return ("meetings.create", "Crear invitaciones y reuniones");
        yield return ("meetings.update", "Actualizar o cancelar reuniones");
        yield return ("meetings.delete", "Eliminar reuniones");
        yield return ("meetings.read-all", "Ver y gestionar las reuniones de todos los asesores");
    }
}

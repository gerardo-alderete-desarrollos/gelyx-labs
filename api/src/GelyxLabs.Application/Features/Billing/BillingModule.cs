namespace GelyxLabs.Application.Features.Billing;

using GelyxLabs.Application;
using GelyxLabs.Domain.Entities;

public class BillingModule : IModuleDefinition
{
    public string Key => "billing";

    public string Name => "Facturación";

    public string? Description => "Facturas CFDI de los pagos de clientes";

    public IReadOnlyDictionary<string, ModuleTranslation> Translations => new Dictionary<string, ModuleTranslation>
    {
        ["es"] = new() { Name = "Facturación", Description = "Facturas CFDI de los pagos de clientes" },
        ["en"] = new() { Name = "Billing", Description = "CFDI invoices for client payments" }
    };

    public string? Icon => "receipt";

    public string? Route => "/dashboard/billing";

    public int SortOrder => 59;

    public bool IsSystem => false;

    public IEnumerable<(string Permission, string Description)> GetPermissions()
    {
        yield return ("billing.access", "Acceso al módulo de facturación");
        yield return ("billing.read", "Leer facturas y datos fiscales");
        yield return ("billing.create", "Emitir facturas de pagos verificados");
        yield return ("billing.cancel", "Cancelar facturas timbradas");
    }
}

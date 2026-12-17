namespace GelyxLabs.Infrastructure.Services.Billing;

using System.Globalization;
using System.Net;
using System.Text;
using GelyxLabs.Application.Features.Billing;
using GelyxLabs.Domain.Common;

/// <summary>
/// Sandbox PAC: builds a CFDI 4.0-shaped XML with a fake UUID and no real seal.
/// It is replaced by the real PAC adapter when the account is contracted.
/// </summary>
public sealed class SandboxPacService : IPacService
{
    public const string Marker = "SANDBOX";

    public string Name => "sandbox";

    public Task<Result<PacStampResult>> StampAsync(CfdiDocument document, CancellationToken cancellationToken)
    {
        var uuid = Guid.NewGuid().ToString().ToUpperInvariant();
        var stampedAt = DateTimeOffset.UtcNow;
        return Task.FromResult(Result.Success(new PacStampResult(uuid, BuildXml(document, uuid, stampedAt), stampedAt, Name)));
    }

    public Task<Result> CancelAsync(string uuid, string reason, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success());

    private static string BuildXml(CfdiDocument document, string uuid, DateTimeOffset stampedAt)
    {
        static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
        static string Text(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

        var retained = document.RetentionIsr + document.RetentionIva;
        var xml = new StringBuilder();
        xml.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        xml.AppendLine($"<cfdi:Comprobante xmlns:cfdi=\"http://www.sat.gob.mx/cfd/4\" Version=\"4.0\" Serie=\"{Text(document.Series)}\" Folio=\"{document.Folio}\" Fecha=\"{stampedAt:yyyy-MM-ddTHH:mm:ss}\" Moneda=\"{Text(document.Currency)}\" SubTotal=\"{Money(document.Subtotal)}\" Total=\"{Money(document.Total)}\" MetodoPago=\"{Text(document.PaymentMethod)}\" FormaPago=\"{Text(document.PaymentForm)}\" TipoDeComprobante=\"I\" Exportacion=\"01\" LugarExpedicion=\"{Text(document.IssuerPostalCode)}\" NoCertificado=\"{Marker}\" Sello=\"{Marker}\">");
        xml.AppendLine($"  <cfdi:Emisor Rfc=\"{Text(document.IssuerRfc)}\" Nombre=\"{Text(document.IssuerName)}\" RegimenFiscal=\"{Text(document.IssuerTaxRegime)}\"/>");
        xml.AppendLine($"  <cfdi:Receptor Rfc=\"{Text(document.ReceiverRfc)}\" Nombre=\"{Text(document.ReceiverName)}\" DomicilioFiscalReceptor=\"{Text(document.ReceiverPostalCode)}\" RegimenFiscalReceptor=\"{Text(document.ReceiverTaxRegime)}\" UsoCFDI=\"{Text(document.CfdiUse)}\"/>");
        xml.AppendLine("  <cfdi:Conceptos>");
        foreach (var concept in document.Concepts)
        {
            xml.AppendLine($"    <cfdi:Concepto ClaveProdServ=\"{Text(concept.ProductKey)}\" Cantidad=\"{concept.Quantity.ToString(CultureInfo.InvariantCulture)}\" ClaveUnidad=\"{Text(concept.UnitKey)}\" Descripcion=\"{Text(concept.Description)}\" ValorUnitario=\"{Money(concept.UnitPrice)}\" Importe=\"{Money(concept.Quantity * concept.UnitPrice)}\" ObjetoImp=\"02\"/>");
        }
        xml.AppendLine("  </cfdi:Conceptos>");
        xml.AppendLine($"  <cfdi:Impuestos TotalImpuestosTrasladados=\"{Money(document.Tax)}\"{(retained > 0 ? $" TotalImpuestosRetenidos=\"{Money(retained)}\"" : string.Empty)}>");
        if (retained > 0)
        {
            xml.AppendLine("    <cfdi:Retenciones>");
            if (document.RetentionIsr > 0) xml.AppendLine($"      <cfdi:Retencion Impuesto=\"001\" Importe=\"{Money(document.RetentionIsr)}\"/>");
            if (document.RetentionIva > 0) xml.AppendLine($"      <cfdi:Retencion Impuesto=\"002\" Importe=\"{Money(document.RetentionIva)}\"/>");
            xml.AppendLine("    </cfdi:Retenciones>");
        }
        xml.AppendLine("    <cfdi:Traslados>");
        xml.AppendLine($"      <cfdi:Traslado Base=\"{Money(document.Subtotal)}\" Impuesto=\"002\" TipoFactor=\"Tasa\" TasaOCuota=\"0.160000\" Importe=\"{Money(document.Tax)}\"/>");
        xml.AppendLine("    </cfdi:Traslados>");
        xml.AppendLine("  </cfdi:Impuestos>");
        xml.AppendLine("  <cfdi:Complemento>");
        xml.AppendLine($"    <tfd:TimbreFiscalDigital xmlns:tfd=\"http://www.sat.gob.mx/TimbreFiscalDigital\" Version=\"1.1\" UUID=\"{uuid}\" FechaTimbrado=\"{stampedAt:yyyy-MM-ddTHH:mm:ss}\" RfcProvCertif=\"{Marker}\" SelloCFD=\"{Marker}\" NoCertificadoSAT=\"00000000000000000000\" SelloSAT=\"{Marker}\"/>");
        xml.AppendLine("  </cfdi:Complemento>");
        xml.AppendLine("</cfdi:Comprobante>");
        return xml.ToString();
    }
}

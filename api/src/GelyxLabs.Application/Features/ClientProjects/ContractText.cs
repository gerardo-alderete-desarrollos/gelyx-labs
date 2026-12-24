namespace GelyxLabs.Application.Features.ClientProjects;

using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Domain.Entities;

public sealed record ContractData(
    FinalQuote Quote,
    IReadOnlyList<PaymentMilestone> Milestones,
    LeadQuoteDto? LeadQuote,
    string ClientName,
    string? ClientRfc,
    string? ClientCompany,
    string? ClientEmail,
    string? SupportPlanName,
    bool AnnualSupport,
    string? CompanyRfc,
    string ContactEmail,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<string>? BankLines = null,
    string? PrivacyUrl = null,
    string? ContactWhatsapp = null);

/// <summary>
/// Renders the service contract that accompanies the final quote: parties, scope,
/// deliverables, delivery dates, payment conditions and support/warranty terms.
/// </summary>
public static class ContractText
{
    /// <summary>Default company contact e-mail shown in the contract parties section.</summary>
    public const string CompanyEmail = "gelyxlabs@gmail.com";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-MX");

    private sealed record Item(string Concept, int Quantity, decimal UnitPrice);

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private static string Money(decimal value) => $"{value:N2}";

    private static string Date(DateTimeOffset value) => value.ToString("dd 'de' MMMM 'de' yyyy", Culture);

    private static string TriggerLabel(PaymentMilestone milestone) => milestone.TriggerType switch
    {
        "status" => milestone.TriggerStatus switch
        {
            "quoted" => "al cotizar el proyecto",
            "accepted" => "al aceptar la propuesta",
            "intake" => "al iniciar (recepción de insumos)",
            "in_development" => "al iniciar el desarrollo",
            "first_review" => "en la primera revisión",
            "delivery" => "a la entrega",
            "done" => "al cierre del proyecto",
            _ => "al avanzar el proyecto"
        },
        "date" => milestone.DueAt is null ? "a la fecha acordada" : $"a más tardar el {Date(milestone.DueAt.Value)}",
        _ => "por acuerdo entre las partes"
    };

    public static string Build(ContractData data)
    {
        var quote = data.Quote;
        var items = ParseItems(quote.ItemsJson);
        var scope = data.LeadQuote?.Scope?.Where(entry => !string.IsNullOrWhiteSpace(entry)).ToArray() ?? [];
        var extras = data.LeadQuote?.Extras?.Where(entry => !string.IsNullOrWhiteSpace(entry.Label)).ToArray() ?? [];
        var ordered = data.Milestones.OrderBy(m => m.SortOrder).ToArray();
        var paid = ordered.Where(m => m.Status == "paid").Sum(m => m.Amount);
        var hasSupportPlan = !string.IsNullOrWhiteSpace(data.SupportPlanName);
        var clientRfc = string.IsNullOrWhiteSpace(data.ClientRfc) ? null : data.ClientRfc.Trim().ToUpperInvariant();

        var sb = new StringBuilder();
        sb.Append(Styles);
        sb.AppendLine();
        sb.Append("<body>");
        sb.AppendLine();
        sb.Append("<h1>GELYX Labs</h1>");
        sb.AppendLine();
        sb.Append($"<p class=\"muted\">Contrato de prestación de servicios profesionales de desarrollo digital<br>");
        sb.Append($"Cotización final {E(quote.Folio)} · versión {quote.Version} · emitido el {Date(data.GeneratedAt)}</p>");
        sb.AppendLine();
        sb.AppendLine("<h2>I. Partes</h2>");
        sb.AppendLine();
        sb.Append("<p><strong>PRESTADOR:</strong> GELYX Labs");
        if (!string.IsNullOrWhiteSpace(data.CompanyRfc)) sb.Append($"[, RFC {E(data.CompanyRfc)}]");
        sb.Append(", con correo de contacto <strong>");
        sb.Append(E(data.ContactEmail));
        sb.Append("</strong>. En lo sucesivo «EL PRESTADOR».</p>");
        sb.AppendLine();
        sb.Append("<p><strong>CLIENTE:</strong> ");
        sb.Append(E(data.ClientName));
        if (!string.IsNullOrWhiteSpace(data.ClientCompany)) sb.Append($" · {E(data.ClientCompany)}");
        if (clientRfc is not null) sb.Append($" · RFC {E(clientRfc)}");
        if (!string.IsNullOrWhiteSpace(data.ClientEmail)) sb.Append($" · correo {E(data.ClientEmail)}");
        sb.Append(". En lo sucesivo «EL CLIENTE».</p>");
        sb.AppendLine();
        sb.AppendLine("<h2>II. Declaraciones</h2>");
        sb.AppendLine();
        sb.Append("<p>Ambas partes declaran contar con la capacidad legal para contratar y obligarse en los términos de este contrato, y reconocen que la cotización final identificada arriba forma parte integral del mismo.</p>");
        sb.AppendLine();
        sb.AppendLine("<h2>III. Cláusulas</h2>");
        sb.AppendLine();
        sb.Append("<h3>Primera. Objeto</h3>");
        sb.AppendLine();
        sb.Append("<p>EL PRESTADOR se obliga a prestar a EL CLIENTE los servicios profesionales de diseño, desarrollo e implementación digital descritos en la cláusula segunda, con el alcance, los entregables y las condiciones pactadas en este documento y en la cotización final adjunta.</p>");
        sb.AppendLine();
        sb.Append("<h3>Segunda. Alcance y entregables</h3>");
        sb.AppendLine();
        sb.Append(ItemsTable(items, quote));
        sb.AppendLine();
        if (scope.Length > 0)
        {
            sb.Append("<p><strong>Alcance del paquete");
            if (!string.IsNullOrWhiteSpace(data.LeadQuote?.PackageName)) sb.Append($" «{E(data.LeadQuote.PackageName)}»");
            sb.Append(" y entregables incluidos:</strong></p>");
            sb.Append("<ul>");
            foreach (var entry in scope) sb.AppendLine($"  <li>{E(entry)}</li>");
            sb.AppendLine("  </ul>");
            sb.AppendLine();
        }
        if (extras.Length > 0)
        {
            sb.Append("<p><strong>Servicios adicionales contratados:</strong></p>");
            sb.Append("<ul>");
            foreach (var extra in extras) sb.AppendLine($"  <li>{E(extra.Label)} · {Money(extra.Price)}</li>");
            sb.AppendLine("  </ul>");
            sb.AppendLine();
        }
        sb.Append("<p>Los entregables se entregan en el repositorio o medio digital acordado, junto con las credenciales y la documentación básica de uso. Cualquier elemento no listado en esta cláusula se considera fuera del alcance y requerirá una cotización adicional por escrito.</p>");
        sb.AppendLine();
        sb.Append("<h3>Tercera. Plazo y fechas de entrega</h3>");
        sb.AppendLine();
        if (quote.EstimatedDeliveryAt is { } delivery)
        {
            sb.Append($"<p>El inicio del proyecto ocurre una vez recibidos el anticipo y los insumos completos. La <strong>fecha estimada de entrega final es el {Date(delivery)}</strong>, salvo demoras atribuibles a EL CLIENTE (retrasos en insumos, accesos, pagos o retroalimentación) o por causa de fuerza mayor, en cuyo caso el plazo se extiende proporcionalmente.</p>");
        }
        else
        {
            sb.Append("<p>El inicio del proyecto ocurre una vez recibidos el anticipo y los insumos completos. La fecha estimada de entrega se fijará por escrito al inicio del proyecto y se notificará por correo.</p>");
        }
        sb.AppendLine();
        sb.Append("<p>Las entregas se realizan por etapas conforme al plan de pagos: cada etapa se entrega para revisión de EL CLIENTE y los ajustes incluidos en el alcance se atienden antes de la entrega final.</p>");
        sb.AppendLine();
        sb.Append("<h3>Cuarta. Precio y condiciones de pago</h3>");
        sb.AppendLine();
        sb.Append($"<p>El precio total de los servicios es de <strong>{Money(quote.Total)}</strong> ({Money(quote.Subtotal)} de subtotal más {Money(quote.Tax)} de IVA trasladado). Moneda: pesos mexicanos.</p>");
        sb.AppendLine();
        sb.Append(MilestonesTable(ordered, paid));
        sb.AppendLine();
        sb.Append("<p>Los pagos se realizan por transferencia electrónica (SPEI) a la cuenta que EL PRESTADOR indique en la cotización. Los comprobantes se registran en el portal del cliente. Si un pago se retrasa más de cinco (5) días hábiles, EL PRESTADOR podrá pausar los trabajos hasta su regularización sin penalización.</p>");
        sb.AppendLine();
        if (!string.IsNullOrWhiteSpace(quote.Conditions))
        {
            sb.Append("<div class=\"box\"><strong>Condiciones particulares acordadas:</strong><br>");
            sb.Append(E(quote.Conditions).Replace("\n", "<br>"));
            sb.AppendLine("</div>");
            sb.AppendLine();
        }
        sb.Append("<h3>Quinta. Revisiones y cambios</h3>");
        sb.AppendLine();
        sb.Append("<p>Las rondas de ajustes incluidas son las indicadas en el alcance. Una solicitud que modifique alcance, estructura o concepto se considera un cambio y se cotiza por separado antes de implementarse. La retroalimentación de EL CLIENTE se concentra en un solo canal y por escrito.</p>");
        sb.AppendLine();
        sb.Append("<h3>Sexta. Obligaciones del cliente</h3>");
        sb.AppendLine();
        sb.Append("<ul>");
        sb.AppendLine("  <li>Entregar los insumos del proyecto (textos, imágenes, accesos, dominios, licencias) en el plazo acordado.</li>");
        sb.AppendLine("  <li>Revisar y responder cada entrega en un máximo de cinco (5) días hábiles.</li>");
        sb.AppendLine("  <li>Cubrir los pagos en tiempo y forma.</li>");
        sb.AppendLine("  <li>Contar con las licencias o cuentas de terceros necesarias (dominio, hosting, pasarelas, cuentas de IA), salvo que se hayan contratado como extra.</li>");
        sb.AppendLine("  </ul>");
        sb.AppendLine();
        sb.Append("<h3>Séptima. Propiedad intelectual</h3>");
        sb.AppendLine();
        sb.Append("<p>Una vez cubierto el total acordado, EL PRESTADOR cede a EL CLIENTE los derechos patrimoniales sobre los entregables desarrollados específicamente para este proyecto. Quedan excluidos los componentes, bibliotecas, herramientas y know-how propios de EL PRESTADOR, que se licencian de forma no exclusiva para el uso del proyecto. Las licencias de terceros se rigen por sus propios términos.</p>");
        sb.AppendLine();
        sb.Append("<h3>Octava. Soporte y garantía</h3>");
        sb.AppendLine();
        if (hasSupportPlan)
        {
            sb.Append($"<p>EL CLIENTE contrató el <strong>plan de soporte «{E(data.SupportPlanName)}»</strong> en modalidad <strong>{(data.AnnualSupport ? "anual" : "mensual")}</strong>, que se renueva conforme a lo pactado y cubre mantenimiento preventivo, actualizaciones menores y atención de incidencias dentro de su horario de servicio.</p>");
        }
        else
        {
            sb.Append("<p><strong>No se incluye plan de soporte.</strong> EL PRESTADOR otorga una garantía de noventa (90) días naturales contados a partir de la entrega final para la corrección de errores atribuibles al desarrollo. Transcurrido ese plazo, o si EL CLIENTE decide no contratar un plan de soporte, el servicio de soporte concluye y cualquier intervención posterior se cotiza por separado.</p>");
        }
        sb.AppendLine();
        sb.Append("<p>La garantía no cubre cambios de alcance, contenidos, integraciones de terceros, caídas de proveedores externos ni modificaciones realizadas por EL CLIENTE o terceros.</p>");
        sb.AppendLine();
        sb.Append("<h3>Novena. Confidencialidad</h3>");
        sb.AppendLine();
        sb.Append("<p>Las partes se obligan a mantener confidencial la información comercial, técnica y de acceso compartida para la ejecución del proyecto, y a usarla únicamente para ese fin durante la vigencia del contrato y los dos (2) años siguientes.</p>");
        sb.AppendLine();
        sb.Append("<h3>Décima. Límite de responsabilidad</h3>");
        sb.AppendLine();
        sb.Append("<p>Salvo dolo o mala fe, la responsabilidad total de EL PRESTADOR frente a EL CLIENTE se limita al monto efectivamente pagado por los servicios contratados en este documento. Ninguna parte responde por daños indirectos o lucro cesante.</p>");
        sb.AppendLine();
        sb.Append("<h3>Décima primera. Terminación</h3>");
        sb.AppendLine();
        sb.Append("<p>EL CLIENTE puede terminar el contrato avisando por escrito; en ese caso se conservarán las cantidades ya pagadas por trabajos entregados o en curso y solo se devolverá lo no devengado. EL PRESTADOR puede terminar por incumplimiento grave de EL CLIENTE (incluido el retraso de pagos), previa notificación. En ambos casos se entrega lo trabajado a la fecha.</p>");
        sb.AppendLine();
        sb.Append("<h3>Décima segunda. Comunicaciones y firma electrónica</h3>");
        sb.AppendLine();
        sb.Append("<p>Las partes aceptan que las comunicaciones por correo electrónico y los registros del portal del cliente tienen pleno valor probatorio. La firma electrónica de este contrato y de la cotización se realiza mediante el mecanismo de verificación del portal, con registro de fecha, correo, IP y huella del documento, y es válida en términos de la legislación aplicable en México.</p>");
        sb.AppendLine();
        sb.Append("<h3>Décima tercera. Legislación y jurisdicción</h3>");
        sb.AppendLine();
        sb.Append("<p>Este contrato se rige por las leyes de los Estados Unidos Mexicanos. Para cualquier controversia, las partes se someten a los tribunales competentes del domicilio de EL PRESTADOR, renunciando a cualquier otro fuero.</p>");
        sb.AppendLine();
        sb.Append("<h2>IV. Firmas</h2>");
        sb.AppendLine();
        sb.Append("<p>Enteradas las partes del contenido y alcance de este contrato, lo firman electrónicamente a través del portal.</p>");
        sb.AppendLine();
        sb.Append("<div class=\"signatures\">");
        sb.AppendLine("  <div>GELYX Labs<br>EL PRESTADOR</div>");
        sb.AppendLine("  <div>");
        sb.Append(E(data.ClientName));
        if (clientRfc is not null) sb.Append($"<br>RFC {E(clientRfc)}");
        sb.AppendLine("  </div>");
        sb.AppendLine("  </div>");
        sb.AppendLine();
        sb.Append(Annex(data));
        sb.AppendLine();
        sb.Append($"<p class=\"foot\">Documento generado automáticamente a partir de la cotización final {E(quote.Folio)} (v{quote.Version}). Huella del documento: {E(quote.DocumentHash)} · Generado: {Date(data.GeneratedAt)}.</p>");
        sb.AppendLine();
        sb.Append("</body>");
        sb.AppendLine("</html>");
        sb.AppendLine();
        return sb.ToString();
    }

    /// <summary>
    /// Informational annex: operational details that are deliberately excluded from the
    /// signature document hash, so bank/contact changes never invalidate a signed contract.
    /// </summary>
    private static string Annex(ContractData data)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<h2 class=\"annex\">Anexo informativo</h2>");
        sb.Append("<p class=\"muted\">Este anexo es únicamente informativo, no modifica las cláusulas del contrato y <strong>no forma parte de la huella del documento firmado</strong>.</p>");
        sb.AppendLine();
        if (data.BankLines is { Count: > 0 })
        {
            sb.Append("<p><strong>Datos para transferencia (SPEI):</strong></p>");
            sb.Append("<ul>");
            foreach (var line in data.BankLines) sb.AppendLine($"  <li>{E(line)}</li>");
            sb.AppendLine("  </ul>");
            sb.AppendLine();
        }
        sb.Append("<p><strong>Contacto y canales de atención:</strong> ");
        sb.Append(E(data.ContactEmail));
        if (!string.IsNullOrWhiteSpace(data.ContactWhatsapp)) sb.Append($" · WhatsApp {E(data.ContactWhatsapp)}");
        sb.Append(".</p>");
        sb.AppendLine();
        if (!string.IsNullOrWhiteSpace(data.PrivacyUrl))
            sb.Append($"<p><strong>Aviso de privacidad:</strong> {E(data.PrivacyUrl)}</p>");
        sb.AppendLine();
        sb.Append("<p class=\"muted\">Cualquier cambio de datos bancarios o de contacto se notificará por correo y en el portal del cliente; la información vigente se muestra también en la página de la cotización.</p>");
        return sb.ToString();
    }

    private static string ItemsTable(IReadOnlyList<Item> items, FinalQuote quote)
    {
        if (items.Count == 0) return "<p class=\"muted\">Sin partidas registradas en la cotización.</p>";
        var sb = new StringBuilder();
        sb.Append("<table><thead><tr><th>Servicio</th><th class=\"num\">Cant.</th><th class=\"num\">P. unitario</th><th class=\"num\">Importe</th></tr></thead><tbody>");
        foreach (var item in items)
        {
            sb.Append($"<tr><td>{E(item.Concept)}</td><td class=\"num\">{item.Quantity}</td><td class=\"num\">{Money(item.UnitPrice)}</td><td class=\"num\">{Money(item.Quantity * item.UnitPrice)}</td></tr>");
        }
        sb.Append($"<tr><td colspan=\"3\" class=\"num\"><strong>Subtotal</strong></td><td class=\"num\"><strong>{Money(quote.Subtotal)}</strong></td></tr>");
        sb.Append($"<tr><td colspan=\"3\" class=\"num\"><strong>IVA</strong></td><td class=\"num\"><strong>{Money(quote.Tax)}</strong></td></tr>");
        sb.Append($"<tr><td colspan=\"3\" class=\"num\"><strong>Total</strong></td><td class=\"num\"><strong>{Money(quote.Total)}</strong></td></tr>");
        sb.Append("</tbody></table>");
        return sb.ToString();
    }

    private static string MilestonesTable(IReadOnlyList<PaymentMilestone> milestones, decimal paidTotal)
    {
        if (milestones.Count == 0) return "<p class=\"muted\">Sin hitos de pago definidos.</p>";
        var sb = new StringBuilder();
        sb.Append("<table><thead><tr><th>Hito</th><th class=\"num\">%</th><th class=\"num\">Monto</th><th>Se cobra</th><th>Estado</th></tr></thead><tbody>");
        foreach (var milestone in milestones)
        {
            sb.Append($"<tr><td>{E(milestone.Concept)}</td><td class=\"num\">{milestone.Percentage:0.##}%</td><td class=\"num\">{Money(milestone.Amount)}</td><td>{E(TriggerLabel(milestone))}</td><td>{(milestone.Status == "paid" ? "Pagado" : milestone.Status == "waived" ? "Condonado" : "Pendiente")}</td></tr>");
        }
        sb.Append($"<tr><td colspan=\"2\" class=\"num\"><strong>Total</strong></td><td class=\"num\"><strong>{Money(milestones.Sum(m => m.Amount))}</strong></td><td colspan=\"2\">Pagado a la fecha: {Money(paidTotal)}</td></tr>");
        sb.Append("</tbody></table>");
        return sb.ToString();
    }

    private static List<Item> ParseItems(string itemsJson)
    {
        try
        {
            return JsonSerializer.Deserialize<List<Item>>(itemsJson, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private const string Styles = """
        <!doctype html>
        <html lang="es">
        <head>
        <meta charset="utf-8">
        <style>
          body { font-family: Arial, Helvetica, sans-serif; max-width: 820px; margin: 24px auto; padding: 0 24px; color: #111; line-height: 1.5; font-size: 13px; }
          h1 { font-size: 20px; margin: 0 0 4px; }
          h2 { font-size: 14px; margin: 22px 0 6px; text-transform: uppercase; letter-spacing: .04em; }
          h3 { font-size: 13px; margin: 14px 0 4px; }
          p { margin: 0 0 8px; }
          ul, ol { margin: 4px 0 8px 20px; padding: 0; }
          li { margin-bottom: 3px; }
          table { width: 100%; border-collapse: collapse; margin: 8px 0 12px; }
          th, td { border: 1px solid #ccc; padding: 6px 8px; text-align: left; vertical-align: top; }
          th { background: #f3f4f6; font-weight: 600; }
          td.num, th.num { text-align: right; white-space: nowrap; }
          .muted { color: #555; }
          .box { border: 1px solid #ccc; border-radius: 8px; padding: 10px 14px; margin: 10px 0; }
          .signatures { display: flex; gap: 40px; margin-top: 40px; }
          .signatures div { flex: 1; border-top: 1px solid #333; padding-top: 6px; text-align: center; }
          .annex { margin-top: 24px; border-top: 1px dashed #aaa; padding-top: 10px; }
          .foot { margin-top: 28px; font-size: 10px; color: #666; word-break: break-all; }
          @media print {
            body { margin: 0; max-width: none; font-size: 11.5px; }
            h2 { page-break-after: avoid; }
            table, .box { page-break-inside: avoid; }
          }
        </style>
        </head>
        """;
}

namespace GelyxLabs.Application.Features.Leads;

using System.Globalization;
using System.Text;
using System.Text.Json;

/// <summary>
/// Builds the quote response template (email subject + plain-text body) from the
/// structured pre-quote captured by the landing cotizador.
/// </summary>
public static class QuoteTemplateBuilder
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static LeadQuoteDto? ParseQuote(string? quoteJson)
    {
        if (string.IsNullOrWhiteSpace(quoteJson)) return null;
        try
        {
            return JsonSerializer.Deserialize<LeadQuoteDto>(quoteJson, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public sealed record TemplateTexts(string PaymentTerms, string ValidityDays, string PreliminaryNotice, string MeetingHint);

    public static readonly TemplateTexts DefaultTexts = new(
        "50% para iniciar el proyecto, 30% tras la primera revisión con el cliente y 20% a la entrega final.",
        "15",
        "Este precio es una estimación inicial. En la reunión que agendes revisamos tu proyecto a detalle: ahí ajustamos el alcance si hace falta y te confirmamos por escrito el precio y alcance final.",
        "Si te parece, podemos agendar una videollamada de 60 minutos para revisar tu proyecto. Responde a este correo o escríbenos por WhatsApp al +52 56 6507 6883.");

    public static QuoteTemplateDto Build(string name, string? projectType, LeadQuoteDto quote, string? bookingUrl = null, TemplateTexts? texts = null)
    {
        texts ??= DefaultTexts;
        var kind = quote.PackageName ?? projectType ?? "desarrollo";
        var subject = $"Cotización GELYX Labs - {kind}";
        var sb = new StringBuilder();

        sb.AppendLine($"Hola {name},");
        sb.AppendLine();
        sb.AppendLine($"Gracias por solicitar tu cotización en GELYX Labs. Este es el resumen de lo que seleccionaste en nuestro cotizador:");
        sb.AppendLine();
        sb.AppendLine("PROPUESTA");
        sb.AppendLine($"- Paquete: {quote.PackageName ?? "Por definir"} (${Money(quote.BasePrice)} MXN)");
        if (quote.Extras is { Count: > 0 })
        {
            foreach (var extra in quote.Extras)
            {
                sb.AppendLine($"- Extra: {extra.Label} (${Money(extra.Price)} MXN)");
            }
        }
        if (!string.IsNullOrWhiteSpace(quote.SupportPlanName))
        {
            var support = quote.AnnualSupport == true
                ? $"Plan de soporte anual: {quote.SupportPlanName}"
                : $"Plan de mantenimiento mensual: {quote.SupportPlanName}";
            sb.AppendLine($"- {support}");
        }
        sb.AppendLine();
        sb.AppendLine($"PRECIO ESTIMADO: ${Money(quote.Subtotal)} MXN + IVA");
        sb.AppendLine();
        sb.AppendLine("COTIZACIÓN PRELIMINAR");
        sb.AppendLine(texts.PreliminaryNotice);
        sb.AppendLine();

        if (quote.Scope is { Count: > 0 })
        {
            sb.AppendLine("ALCANCE INCLUIDO");
            foreach (var item in quote.Scope)
            {
                sb.AppendLine($"- {item}");
            }
            sb.AppendLine();
        }

        sb.AppendLine("CONDICIONES");
        sb.AppendLine($"- {texts.PaymentTerms}");
        sb.AppendLine($"- Cotización válida por {texts.ValidityDays} días hábiles.");
        sb.AppendLine("- No incluye hosting, correo empresarial, licencias de terceros, comisiones de pasarela ni pauta, salvo indicación expresa.");
        sb.AppendLine();
        AppendBookingSection(sb, bookingUrl, texts.MeetingHint);
        sb.AppendLine();
        sb.AppendLine("PRÓXIMOS PASOS");
        sb.AppendLine("1. Agenda tu videollamada (o respóndenos con tus dudas).");
        sb.AppendLine("2. Revisamos tu proyecto juntos y ajustamos el alcance.");
        sb.AppendLine("3. Te enviamos la cotización final para tu firma.");
        sb.AppendLine();
        AppendFooter(sb);

        return new QuoteTemplateDto(subject, sb.ToString().Trim(), bookingUrl);
    }

    /// <summary>Builds the default response for leads without a structured quote selection (e.g. WhatsApp leads).</summary>
    public static QuoteTemplateDto BuildGeneral(string name, string? projectType, string? bookingUrl = null)
    {
        var kind = string.IsNullOrWhiteSpace(projectType) ? "desarrollo" : projectType;
        var subject = $"Reunión GELYX Labs - {kind}";
        var sb = new StringBuilder();
        sb.AppendLine($"Hola {name},");
        sb.AppendLine();
        sb.AppendLine($"Gracias por contactarnos en GELYX Labs. Revisamos tu solicitud para {kind}.");
        sb.AppendLine();
        sb.AppendLine("Si te parece, podemos agendar una videollamada de 60 minutos para revisar tu proyecto y preparar una propuesta a la medida.");
        sb.AppendLine();
        AppendBookingSection(sb, bookingUrl, DefaultTexts.MeetingHint);
        sb.AppendLine();
        AppendFooter(sb);
        return new QuoteTemplateDto(subject, sb.ToString().Trim(), bookingUrl);
    }

    /// <summary>Builds a short message focused on sharing the booking link by email and WhatsApp.</summary>
    public static QuoteTemplateDto BuildBookingMessage(string name, string? projectType, string bookingUrl)
    {
        var kind = string.IsNullOrWhiteSpace(projectType) ? "tu proyecto" : projectType;
        var subject = $"Agenda tu reunión con GELYX Labs - {kind}";
        var sb = new StringBuilder();
        sb.AppendLine($"Hola {name},");
        sb.AppendLine();
        sb.AppendLine("Gracias por contactarnos en GELYX Labs. Nos gustaría platicar contigo sobre tu proyecto.");
        sb.AppendLine();
        sb.AppendLine("Elige el día y la hora que prefieras para tu videollamada inicial de 60 minutos:");
        sb.AppendLine(bookingUrl);
        sb.AppendLine();
        sb.AppendLine("Si tienes dudas o prefieres otro horario, responde a este mensaje o escríbenos por WhatsApp al +52 56 6507 6883.");
        sb.AppendLine();
        sb.AppendLine("Saludos,");
        sb.AppendLine("Equipo GELYX Labs");
        return new QuoteTemplateDto(subject, sb.ToString().Trim(), bookingUrl);
    }

    private static void AppendBookingSection(StringBuilder sb, string? bookingUrl, string meetingHint)
    {
        if (!string.IsNullOrWhiteSpace(bookingUrl))
        {
            sb.AppendLine("AGENDA TU VIDEOLLAMADA (60 min)");
            sb.AppendLine($"Elige el día y la hora que prefieras aquí: {bookingUrl}");
        }
        else
        {
            sb.AppendLine(meetingHint);
        }
    }

    private static void AppendFooter(StringBuilder sb)
    {
        sb.AppendLine("¿Dudas? Responde este correo o escríbenos por WhatsApp al +52 56 6507 6883.");
        sb.AppendLine("Aviso de privacidad: https://gelyxs-labs.vercel.app/privacidad");
        sb.AppendLine();
        sb.AppendLine("Saludos,");
        sb.AppendLine("Equipo GELYX Labs");
        sb.AppendLine("gelyxlabs@gmail.com");
    }

    /// <summary>
    /// Converts the plain-text body into a simple HTML email body, preserving
    /// paragraphs and line breaks, if it is not already HTML.
    /// </summary>
    public static string ToHtml(string body)
    {
        if (body.TrimStart().StartsWith('<')) return body;
        var encoded = System.Net.WebUtility.HtmlEncode(body);
        var paragraphs = encoded
            .Replace("\r\n", "\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(p => $"<p>{p.Replace("\n", "<br/>")}</p>");
        return string.Concat(paragraphs);
    }

    private static string Money(decimal value) => value.ToString("N0", CultureInfo.GetCultureInfo("es-MX"));
}

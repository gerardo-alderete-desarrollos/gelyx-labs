namespace GelyxLabs.Application.Abstractions.Email;

/// <summary>
/// Shared branded shell for every outgoing email: header, content, optional
/// call-to-action button and footer.
/// </summary>
public static class EmailLayout
{
    public static string Wrap(string heading, string contentHtml, string? ctaText = null, string? ctaUrl = null, string? footerNote = null)
    {
        var cta = string.IsNullOrWhiteSpace(ctaText) || string.IsNullOrWhiteSpace(ctaUrl)
            ? string.Empty
            : $"""
               <p style="margin:28px 0 8px"><a href="{ctaUrl}" style="display:inline-block;background:#10152D;color:#ffffff;padding:12px 24px;border-radius:999px;text-decoration:none;font-weight:600">{ctaText}</a></p>
               <p style="margin:0;font-size:12px;color:#64748b;word-break:break-all">{ctaUrl}</p>
               """;
        var footer = string.IsNullOrWhiteSpace(footerNote) ? string.Empty : $"<br/>{footerNote}";
        return $"""
            <!doctype html>
            <html lang="es"><body style="margin:0;padding:0;background:#f4f6fb;font-family:Arial,Helvetica,sans-serif;color:#10152D">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f4f6fb;padding:24px 12px">
            <tr><td align="center">
            <table role="presentation" width="600" cellpadding="0" cellspacing="0" style="width:100%;max-width:600px;background:#ffffff;border-radius:16px;overflow:hidden">
            <tr><td style="background:#10152D;padding:20px 28px;color:#ffffff;font-size:18px;font-weight:700;letter-spacing:.5px">GELYX Labs</td></tr>
            <tr><td style="padding:28px;font-size:15px;line-height:1.6">
            <h1 style="margin:0 0 16px;font-size:22px;line-height:1.3">{heading}</h1>
            {contentHtml}
            {cta}
            </td></tr>
            <tr><td style="padding:18px 28px;background:#f8fafc;color:#64748b;font-size:12px;line-height:1.5">
            GELYX Labs · gelyxlabs@gmail.com · <a href="https://gelyxs-labs.vercel.app" style="color:#64748b">gelyxs-labs.vercel.app</a>{footer}
            </td></tr>
            </table>
            </td></tr></table>
            </body></html>
            """;
    }
}

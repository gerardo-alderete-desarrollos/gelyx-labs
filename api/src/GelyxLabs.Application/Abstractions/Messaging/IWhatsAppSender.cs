namespace GelyxLabs.Application.Abstractions.Messaging;

public interface IWhatsAppSender
{
    /// <summary>False when the Cloud API credentials are not configured (the UI falls back to wa.me).</summary>
    bool IsConfigured { get; }

    /// <summary>Sends a text message and returns the provider message id when available.</summary>
    Task<string?> SendTextAsync(string toPhone, string text, CancellationToken cancellationToken = default);
}

public static class WhatsAppPhone
{
    /// <summary>
    /// Normalizes a Mexican phone to international digits (52 + 10 digits).
    /// Returns null when there are not enough digits.
    /// </summary>
    public static string? Normalize(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length == 10) return "52" + digits;
        if (digits.Length == 13 && digits.StartsWith("521", StringComparison.Ordinal)) return "52" + digits[3..];
        if (digits.Length is 12 or 13 && digits.StartsWith("52", StringComparison.Ordinal)) return digits;
        return digits.Length >= 10 ? digits : null;
    }
}

namespace GelyxLabs.Api.Services.Email;

using Microsoft.Extensions.Options;

public sealed class EmailOptionsValidator : IValidateOptions<EmailOptions>
{
    public ValidateOptionsResult Validate(string? name, EmailOptions options)
    {
        if (!new[] { "Logging", "Resend", "Smtp", "GmailApi" }.Contains(options.Provider, StringComparer.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Fail("Email:Provider must be Logging, Resend, Smtp, or GmailApi.");
        }

        if (string.Equals(options.Provider, "Resend", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(options.ApiKey) || string.IsNullOrWhiteSpace(options.From))
            {
                return ValidateOptionsResult.Fail("Email:ApiKey and Email:From are required for the Resend provider.");
            }
        }

        if (string.Equals(options.Provider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(options.From) || string.IsNullOrWhiteSpace(options.SmtpHost))
            {
                return ValidateOptionsResult.Fail("Email:From and Email:SmtpHost are required for the Smtp provider.");
            }

            if (options.SmtpPort is < 1 or > 65535)
            {
                return ValidateOptionsResult.Fail("Email:SmtpPort must be between 1 and 65535.");
            }
        }

        if (string.Equals(options.Provider, "GmailApi", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(options.GmailAccount) ||
                string.IsNullOrWhiteSpace(options.GmailClientId) ||
                string.IsNullOrWhiteSpace(options.GmailClientSecret) ||
                string.IsNullOrWhiteSpace(options.GmailRefreshToken))
            {
                return ValidateOptionsResult.Fail("Email GmailApi provider requires GmailAccount, GmailClientId, GmailClientSecret, and GmailRefreshToken.");
            }
        }

        return ValidateOptionsResult.Success;
    }
}

namespace GelyxLabs.Application.Features.Auth;

using GelyxLabs.Domain.Errors;
using Microsoft.AspNetCore.Identity;

/// <summary>
/// Maps ASP.NET Identity password errors to precise API error codes so the web can
/// explain exactly why a password was rejected (length, missing uppercase/lowercase,
/// digit, special character or unique characters, or a wrong current password).
/// </summary>
public static class PasswordPolicyErrors
{
    public static Error From(IEnumerable<IdentityError> errors, string fallbackCode)
    {
        var list = errors.ToArray();
        // A wrong current password takes precedence: nothing else matters then.
        if (list.Any(error => error.Code is "PasswordMismatch" or "IncorrectPassword"))
        {
            return new Error("current_password_invalid", "The current password is not correct.");
        }

        foreach (var error in list)
        {
            var mapped = error.Code switch
            {
                "PasswordTooShort" => new Error("password_too_short", "The password is too short."),
                "PasswordRequiresUpper" => new Error("password_requires_uppercase", "The password needs at least one uppercase letter (A-Z)."),
                "PasswordRequiresLower" => new Error("password_requires_lowercase", "The password needs at least one lowercase letter (a-z)."),
                "PasswordRequiresDigit" => new Error("password_requires_digit", "The password needs at least one number."),
                "PasswordRequiresNonAlphanumeric" => new Error("password_requires_non_alphanumeric", "The password needs at least one special character."),
                "PasswordRequiresUniqueChars" => new Error("password_requires_unique_chars", "The password needs more different characters."),
                _ => null
            };
            if (mapped is not null) return mapped;
        }

        var descriptions = string.Join(", ", list.Select(error => error.Description));
        return new Error(fallbackCode, string.IsNullOrWhiteSpace(descriptions) ? "The password was rejected." : descriptions);
    }
}

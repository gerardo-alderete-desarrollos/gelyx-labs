using GelyxLabs.Application.Features.Auth;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class PasswordPolicyErrorsTests
{
    private static IdentityError E(string code, string description = "desc") => new() { Code = code, Description = description };

    [Fact]
    public void MapsIdentityPasswordRulesToSpecificCodes()
    {
        Assert.Equal("current_password_invalid", PasswordPolicyErrors.From([E("IncorrectPassword")], "fallback").Code);
        Assert.Equal("current_password_invalid", PasswordPolicyErrors.From([E("PasswordMismatch")], "fallback").Code);
        Assert.Equal("password_too_short", PasswordPolicyErrors.From([E("PasswordTooShort")], "fallback").Code);
        Assert.Equal("password_requires_uppercase", PasswordPolicyErrors.From([E("PasswordRequiresUpper")], "fallback").Code);
        Assert.Equal("password_requires_lowercase", PasswordPolicyErrors.From([E("PasswordRequiresLower")], "fallback").Code);
        Assert.Equal("password_requires_digit", PasswordPolicyErrors.From([E("PasswordRequiresDigit")], "fallback").Code);
        Assert.Equal("password_requires_non_alphanumeric", PasswordPolicyErrors.From([E("PasswordRequiresNonAlphanumeric")], "fallback").Code);
        Assert.Equal("password_requires_unique_chars", PasswordPolicyErrors.From([E("PasswordRequiresUniqueChars")], "fallback").Code);
    }

    [Fact]
    public void CurrentPasswordErrorWinsOverOtherRules()
    {
        var error = PasswordPolicyErrors.From([E("PasswordTooShort"), E("IncorrectPassword")], "fallback");
        Assert.Equal("current_password_invalid", error.Code);
    }

    [Fact]
    public void UnknownErrorsUseTheFallbackCodeWithTheirDescriptions()
    {
        var error = PasswordPolicyErrors.From([E("SomeNewRule", "Something new failed.")], "registration_failed");
        Assert.Equal("registration_failed", error.Code);
        Assert.Contains("Something new failed.", error.Description);
    }
}

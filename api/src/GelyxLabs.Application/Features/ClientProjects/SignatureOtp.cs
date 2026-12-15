namespace GelyxLabs.Application.Features.ClientProjects;

using GelyxLabs.Domain.Entities;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// One-time code emailed to the signer before the digital signature,
/// strengthening the evidence that the signer controls the email address.
/// </summary>
public static class SignatureOtp
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public const int MaxAttempts = 5;

    public static string Generate() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("000000");

    public static string Hash(Guid quoteId, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{quoteId}:{code.Trim()}"))).ToLowerInvariant();

    public static bool IsExpired(FinalQuote quote, DateTimeOffset now) =>
        quote.OtpExpiresAt is null || quote.OtpExpiresAt < now;

    public static bool IsValid(FinalQuote quote, string? code, DateTimeOffset now) =>
        !string.IsNullOrWhiteSpace(quote.OtpHash) &&
        !string.IsNullOrWhiteSpace(code) &&
        !IsExpired(quote, now) &&
        quote.OtpAttempts < MaxAttempts &&
        quote.OtpHash == Hash(quote.Id, code);
}

namespace GelyxLabs.Application.Features.GelyxAi;

using System.Text.RegularExpressions;

/// <summary>
/// Converts AI replies to plain text for WhatsApp: WhatsApp does not render
/// markdown (bold, italics, code, links), so those markers are removed.
/// </summary>
public static partial class WhatsAppText
{
    [GeneratedRegex(@"```([\s\S]*?)```")]
    private static partial Regex CodeBlockRegex();

    [GeneratedRegex(@"`([^`]*)`")]
    private static partial Regex InlineCodeRegex();

    [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)")]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"\*\*([^*]+)\*\*")]
    private static partial Regex BoldRegex();

    [GeneratedRegex(@"__([^_]+)__")]
    private static partial Regex BoldUnderscoreRegex();

    [GeneratedRegex(@"\*([^*]+)\*")]
    private static partial Regex ItalicRegex();

    [GeneratedRegex(@"_([^_]+)_")]
    private static partial Regex ItalicUnderscoreRegex();

    [GeneratedRegex(@"~~([^~]+)~~")]
    private static partial Regex StrikethroughRegex();

    [GeneratedRegex(@"^\s*[-*+]\s+")]
    private static partial Regex ListMarkerRegex();

    /// <summary>Strips WhatsApp-unsupported markdown so the text renders as plain text.</summary>
    public static string ToPlainText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var plain = CodeBlockRegex().Replace(text, "$1");
        plain = InlineCodeRegex().Replace(plain, "$1");
        plain = LinkRegex().Replace(plain, "$1");
        plain = BoldRegex().Replace(plain, "$1");
        plain = BoldUnderscoreRegex().Replace(plain, "$1");
        plain = ItalicRegex().Replace(plain, "$1");
        plain = ItalicUnderscoreRegex().Replace(plain, "$1");
        plain = StrikethroughRegex().Replace(plain, "$1");
        var lines = plain.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd();
            line = ListMarkerRegex().Replace(line, string.Empty);
            lines[i] = line;
        }
        return string.Join("\n", lines).Trim();
    }
}

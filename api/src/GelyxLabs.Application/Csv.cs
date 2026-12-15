namespace GelyxLabs.Application;

using System.Text;

/// <summary>Minimal RFC 4180 CSV writer.</summary>
public static class Csv
{
    public static string Row(params string?[] values)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < values.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(Escape(values[i]));
        }
        sb.Append("\r\n");
        return sb.ToString();
    }

    public static string Escape(string? value)
    {
        var text = value ?? string.Empty;
        if (text.IndexOfAny([',', '"', '\r', '\n']) < 0) return text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}

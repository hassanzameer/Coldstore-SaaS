using System.Globalization;
using System.Text;

namespace ColdStore.Api.Infrastructure;

/// <summary>Minimal RFC 4180 CSV writer for report exports, safe to open in Excel.</summary>
public static class Csv
{
    /// <summary>
    /// Builds a UTF-8 CSV with a byte-order mark (so Excel shows Urdu names correctly). Cells that start with
    /// =, +, -, @, tab or CR are prefixed with an apostrophe so a customer name cannot run as a spreadsheet formula.
    /// </summary>
    public static byte[] Build(IEnumerable<string> header, IEnumerable<IEnumerable<object?>> rows)
    {
        var sb = new StringBuilder();
        sb.AppendJoin(',', header.Select(Escape)).Append("\r\n");
        foreach (var row in rows)
            sb.AppendJoin(',', row.Select(v => Escape(Format(v)))).Append("\r\n");
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    private static string Format(object? v) => v switch
    {
        null => "",
        DateTimeOffset d => d.ToOffset(TimeSpan.FromHours(5)).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        decimal m => m.ToString("0.##", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? "",
    };

    private static string Escape(string s)
    {
        if (s.Length > 0 && s[0] is '=' or '+' or '-' or '@' or '\t' or '\r' && !decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
            s = "'" + s;
        return s.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
    }
}

using System.Globalization;
using System.Text.RegularExpressions;

namespace Cook.Shopping;

/// <summary>
/// Adds the amount of the same thing written twice: amounts of the same unit are added ("200 g" and "300 g" are "500 g"), others stand side by side ("200 g + 1 Pck"). Pure.
/// An empty amount means "some", so it changes nothing.
/// </summary>
public static partial class Amounts
{
    public const int MaxLength = 100;
    private const string Plus = " + ";

    [GeneratedRegex(@"^(?<n>\d+(?:[.,]\d+)?)\s*(?<u>[^\d\s.,+].*)?$")]
    private static partial Regex One();

    public static string Merge(string current, string added)
    {
        if (string.IsNullOrWhiteSpace(added)) return current;
        if (string.IsNullOrWhiteSpace(current)) return added;
        var parts = current.Split(Plus, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        foreach (var more in added.Split(Plus, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var m = One().Match(more);
            var at = -1;
            if (m.Success)
                at = parts.FindIndex(p => One().Match(p) is { Success: true } o && string.Equals(o.Groups["u"].Value, m.Groups["u"].Value, StringComparison.OrdinalIgnoreCase));
            if (at < 0) { parts.Add(more); continue; }
            var first = One().Match(parts[at]);
            var sum = Number(first.Groups["n"].Value) + Number(m.Groups["n"].Value);
            parts[at] = ListLines.AmountText(sum, first.Groups["u"].Value);
        }
        var text = string.Join(Plus, parts);
        return text.Length > MaxLength ? current : text;
    }

    private static decimal Number(string s) => decimal.TryParse(s.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0;
}

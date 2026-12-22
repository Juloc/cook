using System.Globalization;
using System.Text.RegularExpressions;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>A number with its unit ("6", "500 g", "1,5 l", "3 Rollen"). Units are compared without case; weight and volume convert (<see cref="Base"/>). Pure.</summary>
public static partial class Quantity
{
    public const decimal Max = 1_000_000;
    public const int MaxUnit = 20;

    [GeneratedRegex(@"^(?<n>\d{1,7}(?:[.,]\d{1,3})?)\s*(?<u>[^\d\s.,+][^\d+]*)?$")]
    private static partial Regex One();

    public static bool TryParse(string? text, out decimal number, out string unit)
    {
        number = 0;
        unit = "";
        var m = One().Match((text ?? "").Trim());
        if (!m.Success) return false;
        number = decimal.Parse(m.Groups["n"].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        unit = m.Groups["u"].Value.Trim().TrimEnd('.');
        return number <= Max && unit.Length <= MaxUnit;
    }

    /// <summary>The parts of an amount of the list ("200 g + 1 Pck"); null when one of them is no quantity above zero.</summary>
    public static List<(decimal Number, string Unit)>? ParseAll(string? text)
    {
        var parts = new List<(decimal, string)>();
        foreach (var part in (text ?? "").Split(" + ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!TryParse(part, out var n, out var u) || n <= 0) return null;
            parts.Add((n, u));
        }
        return parts.Count == 0 ? null : parts;
    }

    public static string Text(decimal number, string unit) => ListLines.AmountText(number, unit);

    /// <summary>The unit an amount is counted in: g for mg, g and kg; ml for ml, cl, dl and l; every other unit only itself. The same table as <c>unit_base</c> in the database.</summary>
    public static string Base(string unit) => unit.ToLowerInvariant() switch
    {
        "mg" or "g" or "kg" => "g",
        "ml" or "cl" or "dl" or "l" => "ml",
        var other => other,
    };

    /// <summary>How many of <see cref="Base"/> one of this unit is. The same table as <c>unit_factor</c> in the database.</summary>
    public static decimal Factor(string unit) => unit.ToLowerInvariant() switch
    {
        "mg" => 0.001m,
        "kg" or "l" => 1000m,
        "cl" => 10m,
        "dl" => 100m,
        _ => 1m,
    };

    /// <summary>A converted missing amount, rounded up to the three decimals an amount is written with, so a remainder never reads "0".</summary>
    public static decimal Up(decimal number) => Math.Ceiling(number * 1000) / 1000;
}

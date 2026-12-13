using System.Globalization;
using System.Text.RegularExpressions;

namespace Cook.Recipes;

/// <summary>One ingredient line, split: the amount (null when there is none), the unit ("" when there is none), the food, a note after a comma, and the line as it was typed (always kept, so nothing typed is lost).</summary>
public sealed record ParsedIngredient(decimal? Amount, string Unit, string Food, string Note, string Original);

/// <summary>
/// Splits an ingredient line ("200 g Reis", "1 Zwiebel", "2 EL Öl", "1/2 TL Salz", "1,5 l Milch", "Salz") into amount, unit and food. Pure: no database, no clock, no culture (a comma and a point are both decimal marks).
/// A word after the amount is a unit only when it is on the list; anything else belongs to the food ("2 rote Zwiebeln"). A line it cannot read is the food, whole.
/// </summary>
public static partial class IngredientParser
{
    private static readonly HashSet<string> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        "g", "kg", "mg", "ml", "cl", "dl", "l", "el", "tl", "msp", "prise", "prisen", "bund", "pck", "pkg", "päckchen", "packung", "dose", "dosen", "stk", "stück", "zehe", "zehen",
        "scheibe", "scheiben", "tasse", "tassen", "becher", "glas", "gläser", "handvoll", "zweig", "zweige", "blatt", "blätter", "stange", "stangen", "kopf", "köpfe",
        "tbsp", "tsp", "cup", "cups", "oz", "lb", "pinch", "can", "cans", "clove", "cloves", "slice", "slices", "piece", "pieces", "bunch",
    };

    private static readonly Dictionary<char, decimal> VulgarFractions = new() { ['½'] = 0.5m, ['¼'] = 0.25m, ['¾'] = 0.75m, ['⅓'] = 1m / 3, ['⅔'] = 2m / 3 };

    // "1/2", "1 1/2" (a whole number and a fraction), "½", "1½"
    [GeneratedRegex(@"^(?<whole>\d+)?\s*(?:(?<n>\d+)\s*/\s*(?<d>\d+)|(?<v>[½¼¾⅓⅔]))")]
    private static partial Regex FractionStart();

    // "1,5", "1.5", "200" (the unit may be glued to it: "200g")
    [GeneratedRegex(@"^(?<num>\d+(?:[.,]\d+)?)")]
    private static partial Regex DecimalStart();

    public static ParsedIngredient Parse(string? line)
    {
        var original = (line ?? "").Trim();
        var rest = original.TrimStart('-', '*', '•', '·', ' ', '\t');
        if (rest.Length == 0) return new(null, "", original, "", original);
        var (amount, after) = ReadAmount(rest);
        var unit = "";
        if (amount is not null)
        {
            var space = after.IndexOfAny([' ', '\t']);
            var word = (space < 0 ? after : after[..space]).TrimEnd('.');
            if (word.Length > 0 && Units.Contains(word)) { unit = word; after = space < 0 ? "" : after[(space + 1)..].TrimStart(); }
        }
        var food = after.Trim();
        var note = "";
        var comma = food.IndexOf(',');
        if (comma > 0) { note = food[(comma + 1)..].Trim(); food = food[..comma].Trim(); }
        if (food.Length == 0) return new(null, "", original, "", original);          // "200 g" alone: nothing to cook with, so the line stays whole as the food
        return new(amount, unit, food, note, original);
    }

    private static (decimal? Amount, string Remainder) ReadAmount(string s)
    {
        var f = FractionStart().Match(s);
        if (f.Success)
        {
            decimal whole = f.Groups["whole"].Success ? decimal.Parse(f.Groups["whole"].Value, CultureInfo.InvariantCulture) : 0;
            decimal part;
            if (f.Groups["v"].Success) part = VulgarFractions[f.Groups["v"].Value[0]];
            else
            {
                var d = decimal.Parse(f.Groups["d"].Value, CultureInfo.InvariantCulture);
                if (d == 0) return (null, s);
                part = decimal.Parse(f.Groups["n"].Value, CultureInfo.InvariantCulture) / d;
            }
            return (Math.Round(whole + part, 3), s[f.Length..].TrimStart());
        }
        var m = DecimalStart().Match(s);
        if (!m.Success) return (null, s);
        var value = decimal.Parse(m.Groups["num"].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        return (value, s[m.Length..].TrimStart());
    }
}

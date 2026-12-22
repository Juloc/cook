using System.Globalization;
using System.Text.RegularExpressions;
using Cook.Recipes;

namespace Cook.Shopping;

/// <summary>One written line of the list, split: the thing, the amount as text ("200 g", "3", ""), the unit alone ("g") and the note after a comma.</summary>
public sealed record ListLine(string Name, string Amount, string Unit, string Note);

/// <summary>Splits what a person writes down ("3 Milch", "200 g Feta", "3x Eier") with the same parser as the ingredients of a recipe. Pure.</summary>
public static partial class ListLines
{
    // "3x Milch" and "3 × Milch": the times sign is not part of the thing
    [GeneratedRegex(@"^[x×]\s+(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex Times();

    public static ListLine Parse(string? line)
    {
        var p = IngredientParser.Parse(line);
        var name = p.Amount is null ? p.Food : Times().Replace(p.Food, "");
        return new ListLine(name, AmountText(p.Amount, p.Unit), p.Unit, p.Note);
    }

    public static string AmountText(decimal? amount, string unit)
    {
        if (amount is not { } a) return "";
        var number = a.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',');
        return unit.Length == 0 ? number : number + " " + unit;
    }
}

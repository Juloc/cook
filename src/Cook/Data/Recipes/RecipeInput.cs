using System.Globalization;
using Base.Core;

namespace Cook.Recipes;

/// <summary>What a recipe form posts, as typed: numbers are text so a wrong one is named as a field (FORM-02). <see cref="Private"/> is read on create only: a recipe never changes its owner afterwards.</summary>
public sealed record RecipeForm(string Name, string Description, string Servings, string PrepMin, string CookMin, string SourceUrl, string Ingredients, string Steps, string Rating, bool Favourite, bool Private);

/// <summary>A recipe checked and cleaned, ready to write.</summary>
public sealed record CleanRecipe(string Name, string Description, int Servings, int PrepMin, int CookMin, string SourceUrl, IReadOnlyList<ParsedIngredient> Ingredients, IReadOnlyList<string> Steps, int Rating, bool Favourite, bool Private);

/// <summary>What the forms of a recipe check, once, for create and update. Every wrong field is named at once.</summary>
internal static class RecipeInput
{
    public const int MaxLines = 100;

    public static (CleanRecipe Value, Validator Check) Clean(RecipeForm f)
    {
        var v = new Validator();
        var name = v.Text("name", f.Name, 200);
        var description = v.OptionalText("description", f.Description, 4000, multiline: true);
        var servings = Number(v, "servings", f.Servings, 1, 1000, 4);
        var prep = Number(v, "prepMin", f.PrepMin, 0, 10000, 0);
        var cook = Number(v, "cookMin", f.CookMin, 0, 10000, 0);
        var rating = Number(v, "rating", f.Rating, 0, 5, 0);
        var url = v.OptionalText("sourceUrl", f.SourceUrl, 500);
        if (url.Length > 0 && !(Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https")) v.Fail("sourceUrl", Validator.NotValid);
        var ingredientLines = Lines(f.Ingredients);
        var steps = Steps(f.Steps);
        if (ingredientLines.Count > MaxLines) v.Fail("ingredients", Validator.TooLong);
        if (steps.Count > MaxLines) v.Fail("steps", Validator.TooLong);
        if (ingredientLines.Any(l => l.Length > 300)) v.Fail("ingredients", Validator.TooLong);
        if (steps.Any(s => s.Length > 4000)) v.Fail("steps", Validator.TooLong);
        if (f.Ingredients?.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) == true) v.Fail("ingredients", Validator.NotValid);
        if (f.Steps?.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) == true) v.Fail("steps", Validator.NotValid);
        var parsed = ingredientLines.Take(MaxLines).Select(IngredientParser.Parse).ToList();
        return (new CleanRecipe(name, description, servings, prep, cook, url, parsed, steps.Take(MaxLines).ToList(), rating, f.Favourite, f.Private), v);
    }

    private static int Number(Validator v, string field, string? text, int min, int max, int whenEmpty)
    {
        var t = (text ?? "").Trim();
        if (t.Length == 0) return whenEmpty;
        if (!int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var n)) { v.Fail(field, Validator.NotValid); return whenEmpty; }
        return v.Int(field, n, min, max);
    }

    /// <summary>One entry per non-empty line.</summary>
    public static List<string> Lines(string? text) =>
        (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

    /// <summary>Steps: with a blank line anywhere, the blocks between blank lines are the steps (a block may span lines); without one, every line is a step.</summary>
    public static List<string> Steps(string? text)
    {
        var t = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (t.Length == 0) return [];
        if (!t.Contains("\n\n") && !t.Contains("\n \n")) return Lines(t);
        return System.Text.RegularExpressions.Regex.Split(t, @"\n\s*\n").Select(b => string.Join(' ', Lines(b))).Where(b => b.Length > 0).ToList();
    }
}

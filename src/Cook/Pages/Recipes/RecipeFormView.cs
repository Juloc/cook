using Base.Ui;

namespace Cook.Recipes;

/// <summary>The form of a recipe, shared by the new and the edit page: ingredients as one textarea (a line each), steps as one textarea (a blank line or a line each).</summary>
internal static class RecipeFormView
{
    public static RecipeForm Read(FormData f, bool isNew) => new(f.Get("name"), f.Get("description"), f.Get("servings"), f.Get("prepMin"), f.Get("cookMin"), f.Get("sourceUrl"), f.Get("ingredients"), f.Get("steps"), f.Get("rating"),
        f.Get("favourite") == "1", isNew && f.Get("private") == "1");

    public static DialogCard Dialog(string titleKey, string action, string closeHref, FormState state, string saveKey, RecipeDetail? r)
    {
        const string id = "dialog-form";
        var ingredients = r is null ? "" : string.Join('\n', r.Ingredients.Select(i => i.Original));
        var steps = r is null ? "" : string.Join("\n\n", r.Steps);
        static string N(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var form = new Form(action,
            new FormControl("name", "recipes.col.name", state, maxLength: 200, start: r?.Name ?? "").Required().Hints("off"),
            new FormControl("description", "recipes.col.description", state, ControlKind.Multiline, maxLength: 4000, start: r?.Description ?? ""),
            new FormControl("servings", "recipes.servings", state, ControlKind.Number, start: N(r?.Servings ?? 4)),
            new FormControl("prepMin", "recipes.prep", state, ControlKind.Number, start: r is null || r.PrepMin == 0 ? "" : N(r.PrepMin)),
            new FormControl("cookMin", "recipes.cook", state, ControlKind.Number, start: r is null || r.CookMin == 0 ? "" : N(r.CookMin)),
            new FormControl("ingredients", "recipes.ingredients", state, ControlKind.Multiline, start: ingredients).Hint("recipes.ingredients_hint"),
            new FormControl("steps", "recipes.steps", state, ControlKind.Multiline, start: steps).Hint("recipes.steps_hint"),
            new FormControl("sourceUrl", "recipes.source", state, maxLength: 500, start: r?.SourceUrl ?? ""),
            new FormSegmented("rating", "recipes.rating", state, [.. Enumerable.Range(0, 6).Select(i => new Choice(N(i), "", Text: N(i)))], N(r?.Rating ?? 0)),
            new FormCheck("favourite", "recipes.favourite", state, r?.Favourite ?? false),
            r is null ? new FormCheck("private", "recipes.private_only", state, false) : new El(Tag.Span)) { Id = id };
        return new DialogCard(titleKey, closeHref, [form], [],
            [new LinkButton(closeHref, "common.cancel", ButtonKind.Quiet) { IconName = Ic.X }, new Button(saveKey, ButtonKind.Primary) { FormId = id, IconName = Ic.Check }]);
    }
}

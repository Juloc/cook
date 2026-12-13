using Base.Core;
using Base.Service;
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
            new FormControl("rating", "recipes.rating", state, ControlKind.Number, start: N(r?.Rating ?? 0)).Hint("recipes.rating_hint"),
            new FormCheck("favourite", "recipes.favourite", state, r?.Favourite ?? false),
            r is null ? new FormCheck("private", "recipes.private_only", state, false) : new El(Tag.Span)) { Id = id };
        return new DialogCard(titleKey, closeHref, [form], [],
            [new LinkButton(closeHref, "common.cancel", ButtonKind.Quiet) { IconName = Ic.X }, new Button(saveKey, ButtonKind.Primary) { FormId = id, IconName = Ic.Check }]);
    }
}

[Page("/rezepte/new", "recipes.write")]
public sealed class RecipeNewPage(CreateRecipe create) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(create, RecipeFormView.Read(form, true));
        return result.Ok ? PageResult.Redirect("/rezepte/" + result.Value, "hint.saved") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page) => page.Title("recipes.new").AddDialog(RecipeFormView.Dialog("recipes.new", "/rezepte/new", "/", Form, "common.save", null));
}

[Page("/rezepte/{id:guid}/edit", "recipes.write")]
public sealed class RecipeEditPage(ReadRecipe read, UpdateRecipe update) : Page
{
    private RecipeDetail _r = new(Guid.Empty, "", "", 4, 0, 0, 0, "", 0, false, false, 0, [], []);

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, c.RouteGuid("id") ?? Guid.Empty);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _r = result.Value;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var result = await c.Run(update, new RecipeChange(id, RecipeFormView.Read(form, false)));
        return result.Ok ? PageResult.Redirect("/rezepte/" + id, "hint.recipe_changed") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page) => page.Title("recipes.edit").AddDialog(RecipeFormView.Dialog("recipes.edit", $"/rezepte/{_r.Id}/edit", $"/rezepte/{_r.Id}", Form, "common.save", _r));
}

/// <summary>The delete of the detail page: the recipe goes to the bin at once and the toast says so with Undo (decision 484). Another person's private recipe is 404. No page of its own.</summary>
[Page("/rezepte/{id:guid}/trash", "recipes.write", PostOnly = true, MaxBody = 4096)]
public sealed class RecipeTrashPage(DeleteRecipe delete) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page) { }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var result = await c.Run(delete, id);
        if (!result.Ok) return PageResult.From(result.Error!);
        var next = RequestChecks.LocalOrNull(form.Get("next")) ?? "/";
        if (next.StartsWith("/rezepte/" + id, StringComparison.Ordinal)) next = "/";
        return PageResult.Redirect(next, "hint.deleted", action: new HintAction($"/rezepte/{id}/undo", "common.undo", Post: true), item: new HintItem("recipe", id));
    }
}

[Page("/rezepte/{id:guid}/undo", "recipes.write", PostOnly = true, MaxBody = 4096)]
public sealed class RecipeUndoPage(UndoDeleteRecipe undo) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page) { }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(undo, c.RouteGuid("id") ?? Guid.Empty);
        return result.Ok ? PageResult.Redirect("/", "hint.recipe_restored") : PageResult.From(result.Error!);
    }
}

/// <summary>The week: a placeholder until the plan is built (slice 6).</summary>
[Page("/woche", "recipes.read")]
public sealed class WeekPage : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page)
    {
        page.Title("week.title");
        page.Add(new EmptyState(Ic.Calendar, "week.soon", "week.soon_text"));
    }
}

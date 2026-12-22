using Base.Ui;

namespace Cook.Recipes;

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

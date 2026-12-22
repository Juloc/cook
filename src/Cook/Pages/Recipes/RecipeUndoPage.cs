using Base.Ui;

namespace Cook.Recipes;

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

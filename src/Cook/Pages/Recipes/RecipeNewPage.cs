using Base.Ui;

namespace Cook.Recipes;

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

using Base.Service;
using Base.Ui;

namespace Cook.Recipes;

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

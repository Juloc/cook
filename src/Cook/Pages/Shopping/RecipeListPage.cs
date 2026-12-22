using System.Globalization;
using Base.Ui;
using Cook.Stock;
using Cook.Recipes;

namespace Cook.Shopping;

/// <summary>"Ingredients onto the list": the ingredients of a recipe, ticked except what the stock says is at home. Adding them again doubles nothing.</summary>
[Page("/rezepte/{id:guid}/liste", "list.write", MaxBody = 16384)]
public sealed class RecipeListPage(ReadRecipe recipe, ListLists lists, ReadRecipeStock stock, AddRecipeToList add) : Page
{
    private RecipeDetail _r = new(Guid.Empty, "", "", 4, 0, 0, 0, "", 0, false, false, 0, [], []);
    private IReadOnlyList<ListInfo> _lists = [];
    private HashSet<int> _home = [];

    public override async ValueTask Load(PageContext c)
    {
        var r = await c.Run(recipe, c.RouteGuid("id") ?? Guid.Empty);
        if (!r.Ok) { c.Fail(r.Error!); return; }
        _r = r.Value;
        var l = await c.Run(lists, default);
        if (!l.Ok) { c.Fail(l.Error!); return; }
        _lists = l.Value;
        if (!c.Allows("stock.read")) return;
        var home = await c.Run(stock, _r.Id);
        if (!home.Ok) { c.Fail(home.Error!); return; }
        _home = home.Value.Where(x => x.Have).Select(x => x.Position).ToHashSet();
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var positions = form.GetAll("ingredients").Select(v => int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1).Where(n => n >= 0).ToList();
        Guid? list = Guid.TryParse(form.Get("list"), out var l) ? l : null;
        var result = await c.Run(add, new RecipeItemsInput(id, list, positions));
        return result.Ok ? PageResult.Redirect("/rezepte/" + id.ToString("D"), "hint.to_list", [("n", result.Value.Added)]) : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        var back = "/rezepte/" + _r.Id.ToString("D");
        var rows = _r.Ingredients.Select((i, n) => new CheckRow(n.ToString(CultureInfo.InvariantCulture), null, !_home.Contains(n), i.Original)).ToArray();
        page.Title("list.from_recipe").AddDialog(new FormDialog<RecipeDetail>("list.from_recipe", back + "/liste", back, _r, _ =>
        {
            List<IComponent> fields = [new CheckList("ingredients", "list.from_recipe.pick", Form, rows)];
            if (_lists.Count > 1)
                fields.Add(new FormSelect("list", "list.choose", Form, [.. _lists.Select(x => new Choice(x.Id.ToString("D"), "", Text: x.Name))], _lists[0].Id.ToString("D")));
            return fields;
        }) { SubmitKey = "list.add", SubmitIcon = Ic.Plus });
    }
}

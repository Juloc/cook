using System.Globalization;
using Base.Ui;

namespace Cook.Recipes;

/// <summary>
/// One recipe: its head (name, description, time, servings, stars), the ingredients beside the numbered steps (below each other on a phone), and for a person who may write "Edit" and "Delete" in the frame's bar.
/// The head card holds the one heading, so the page draws none of its own. Another person's private recipe is 404.
/// </summary>
[Page("/rezepte/{id:guid}", "recipes.read")]
public sealed class RecipePage(ReadRecipe read) : Page
{
    private RecipeDetail _r = new(Guid.Empty, "", "", 0, 0, 0, 0, "", 0, false, false, 0, [], []);
    private bool _canWrite;

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("recipes.write");
        var result = await c.Run(read, c.RouteGuid("id") ?? Guid.Empty);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _r = result.Value;
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static string Amount(IngredientRow i)
    {
        var text = i.Amount is { } a ? a.ToString("0.###", CultureInfo.InvariantCulture) : "";
        return string.Join(' ', new[] { text, i.Unit }.Where(s => s.Length > 0));
    }

    private sealed class Facts(RecipeDetail r) : IComponent
    {
        public void Write(ref Html h)
        {
            h.Open(Tag.P); h.Class("cluster"u8);
            if (r.TotalMin > 0) { h.Open(Tag.Span); Icon.Write(ref h, Ic.Clock); h.Text(" "); new Say("recipes.minutes", ("n", N(r.TotalMin))).Write(ref h); h.Close(Tag.Span); }
            h.Open(Tag.Span); new Say("recipes.servings_n", ("n", N(r.Servings))).Write(ref h); h.Close(Tag.Span);
            Stars.Write(ref h, r.Rating);
            if (r.Favourite) Stars.Heart(ref h);
            if (r.Private) { h.Open(Tag.Span); h.T("recipes.private"); h.Close(Tag.Span); }
            h.Close(Tag.P);
        }
    }

    /// <summary>One row per ingredient: the amount in bold before the food, a note under it.</summary>
    private sealed class Line(IngredientRow i) : IComponent
    {
        public void Write(ref Html h)
        {
            var amount = Amount(i);
            if (amount.Length > 0) { h.Open(Tag.B); h.Text(amount); h.Close(Tag.B); h.Text(" "); }
            h.Text(i.Food);
        }
    }

    public override void Define(PageBody page)
    {
        var id = _r.Id;
        page.TitleOf(_r.Name).Back("/").WithoutHead();

        List<IComponent> head = [new El(Tag.H1, new Text(_r.Name))];
        if (_r.Description.Length > 0) head.Add(new El(Tag.P, new Text(_r.Description)));
        head.Add(new Facts(_r));
        page.Add(new Card(null, [.. head]));

        var ingredients = _r.Ingredients.Count == 0 ? null
            : new Card("recipes.ingredients", new RowList(_r.Ingredients.Select(i => (IComponent)new ListRow(null, new Line(i), i.Note.Length > 0 ? new Text(i.Note) : null)).ToArray()));
        var steps = _r.Steps.Count == 0 ? null
            : new Card("recipes.steps", new TextSteps(_r.Steps.Select(s => (IComponent)new Text(s)).ToArray()));
        if (ingredients is not null && steps is not null) page.Add(new PanelRow((1, ingredients), (2, steps)));
        else if ((ingredients ?? steps) is { } only) page.Add(only);

        if (!_canWrite) return;
        page.Add(new ActionBar(null, null,
            new LinkButton($"/rezepte/{id}/edit", "common.edit", ButtonKind.Primary) { IconName = Ic.Edit, Dialog = true },
            new PostButton($"/rezepte/{id}/trash", "common.delete") { Kind = ButtonKind.QuietDanger, Mini = false, IconName = Ic.Trash, Fields = [("next", "/")] }));
    }
}

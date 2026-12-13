using System.Globalization;
using Base.Service;
using Base.Ui;

namespace Cook.Recipes;

/// <summary>One recipe: facts (time, servings, stars), the ingredients, the numbered steps, and for a person who may write the links to edit and the bin. Another person's private recipe is 404.</summary>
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
            h.Open(Tag.Dl); h.Class("facts"u8);
            if (r.TotalMin > 0) { h.Open(Tag.Dt); h.T("recipes.time"); h.Close(Tag.Dt); h.Open(Tag.Dd); new Say("recipes.minutes", ("n", N(r.TotalMin))).Write(ref h); h.Close(Tag.Dd); }
            h.Open(Tag.Dt); h.T("recipes.servings"); h.Close(Tag.Dt); h.Open(Tag.Dd); h.Text(N(r.Servings)); h.Close(Tag.Dd);
            h.Open(Tag.Dt); h.T("recipes.rating"); h.Close(Tag.Dt); h.Open(Tag.Dd); Stars.Write(ref h, r.Rating); if (r.Favourite) { h.Text(" "); Icon.Write(ref h, "heart", null, true); } h.Close(Tag.Dd);
            if (r.Private) { h.Open(Tag.Dt); h.T("recipes.visibility"); h.Close(Tag.Dt); h.Open(Tag.Dd); h.T("recipes.private"); h.Close(Tag.Dd); }
            h.Close(Tag.Dl);
        }
    }

    private sealed class Ingredients(IReadOnlyList<IngredientRow> rows) : IComponent
    {
        public void Write(ref Html h)
        {
            h.Open(Tag.Ul); h.Class("plain"u8);
            foreach (var i in rows)
            {
                h.Open(Tag.Li);
                var amount = Amount(i);
                if (amount.Length > 0) { h.Open(Tag.B); h.Text(amount); h.Close(Tag.B); h.Text(" "); }
                h.Text(i.Food);
                if (i.Note.Length > 0) { h.Text(", "); h.Text(i.Note); }
                h.Close(Tag.Li);
            }
            h.Close(Tag.Ul);
        }
    }

    private sealed class Steps(IReadOnlyList<string> steps) : IComponent
    {
        public void Write(ref Html h)
        {
            h.Open(Tag.Ol);
            foreach (var s in steps) { h.Open(Tag.Li); h.Text(s); h.Close(Tag.Li); }
            h.Close(Tag.Ol);
        }
    }

    public override void Define(PageBody page)
    {
        var id = _r.Id;
        page.TitleOf(_r.Name).Back("/").KeepTitle().Layout("narrow stack");
        if (_r.Description.Length > 0) page.Add(new Card(null, new El(Tag.P, new Text(_r.Description)).Class("pre")));
        page.Add(new Card(null, new Facts(_r)));
        if (_r.Ingredients.Count > 0) page.Add(new Card("recipes.ingredients", new Ingredients(_r.Ingredients)));
        if (_r.Steps.Count > 0) page.Add(new Card("recipes.steps", new Steps(_r.Steps)));
        if (!_canWrite) return;
        page.Add(new El(Tag.Div, new LinkButton($"/rezepte/{id}/edit", "common.edit", ButtonKind.Outline) { IconName = Ic.Edit, Dialog = true },
            new PostButton($"/rezepte/{id}/trash", "common.delete") { Kind = ButtonKind.QuietDanger, Mini = false, IconName = Ic.Trash, Fields = [("next", "/")] }).Class("cluster").Class("actions-row"));
    }
}

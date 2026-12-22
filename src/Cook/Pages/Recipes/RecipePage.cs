using System.Globalization;
using Base.Ui;
using Cook.Stock;

namespace Cook.Recipes;

/// <summary>
/// One recipe: its title, the description and facts, the ingredients beside the numbered steps (below each other on a phone), and for a person who may write "Edit" and "Delete" in the frame's bar.
/// Another person's private recipe is 404.
/// </summary>
[Page("/rezepte/{id:guid}", "recipes.read")]
public sealed class RecipePage(ReadRecipe read, ReadRecipeStock stock) : Page
{
    private RecipeDetail _r = new(Guid.Empty, "", "", 0, 0, 0, 0, "", 0, false, false, 0, [], []);
    private bool _canWrite;
    private bool _canList;
    private bool _canPlan;
    private Dictionary<int, bool> _stock = [];

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("recipes.write");
        _canList = c.Allows("list.write");
        _canPlan = c.Allows("week.write");
        var result = await c.Run(read, c.RouteGuid("id") ?? Guid.Empty);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _r = result.Value;
        if (!c.Allows("stock.read")) return;
        var home = await c.Run(stock, _r.Id);
        if (!home.Ok) { c.Fail(home.Error!); return; }
        _stock = home.Value.ToDictionary(x => x.Position, x => x.Have);
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static string Amount(IngredientRow i)
    {
        var text = i.Amount is { } a ? a.ToString("0.###", CultureInfo.InvariantCulture) : "";
        return string.Join(' ', new[] { text, i.Unit }.Where(s => s.Length > 0));
    }

    /// <summary>The words of a badge with its icon in front.</summary>
    private sealed class Timed(int minutes) : IComponent
    {
        public void Write(ref Html h)
        {
            Icon.Write(ref h, Ic.Clock);
            new Say("recipes.minutes", ("n", N(minutes))).Write(ref h);
        }
    }

    /// <summary>The facts in one line of badges: time, servings, rating, favourite, private; only what there is.</summary>
    private static IComponent Facts(RecipeDetail r)
    {
        List<IComponent> badges = [];
        if (r.TotalMin > 0) badges.Add(Badge.Of(new Timed(r.TotalMin)));
        badges.Add(Badge.Of(new Say("recipes.servings_n", ("n", N(r.Servings)))));
        if (r.Rating > 0) badges.Add(Rating.Badge(r.Rating));
        if (r.Favourite) badges.Add(new Badge("recipes.favourite", BadgeKind.Neutral) { IconName = "heart" });
        if (r.Private) badges.Add(new Badge("recipes.private", BadgeKind.Neutral) { IconName = Ic.Lock });
        return new El(Tag.Div, [.. badges]).Class("cluster");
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

    /// <summary>"At home" or "missing" where the stock knows the thing in a comparable unit, else nothing. A hint only.</summary>
    private IComponent[] Home(int position) =>
        !_stock.TryGetValue(position, out var have) ? []
        : [new StateTag(have ? "ok" : "warn") { TextKey = have ? "stock.recipe.have" : "stock.recipe.missing" }];

    public override void Define(PageBody page)
    {
        var id = _r.Id;
        page.TitleOf(_r.Name).Back("/");

        List<IComponent> head = [];
        if (_r.Description.Length > 0) head.Add(new El(Tag.P, new Text(_r.Description)));
        head.Add(Facts(_r));
        page.Add(new Card(null, [.. head]));

        var ingredients = _r.Ingredients.Count == 0 ? null
            : new Card("recipes.ingredients", new RowList(_r.Ingredients.Select((i, n) => (IComponent)new ListRow(null, new Line(i), i.Note.Length > 0 ? new Text(i.Note) : null, Home(n))).ToArray()) { Variant = ListVariant.Dense });
        var steps = _r.Steps.Count == 0 ? null
            : new Card("recipes.steps", new TextSteps(_r.Steps.Select(s => (IComponent)new Text(s)).ToArray()));
        if (ingredients is not null && steps is not null) page.Add(new PanelRow((1, ingredients), (2, steps)));
        else if ((ingredients ?? steps) is { } only) page.Add(only);

        List<IComponent> actions = [];
        if (_canList && _r.Ingredients.Count > 0)
            actions.Add(new LinkButton($"/rezepte/{id}/liste", "list.from_recipe", _canWrite ? ButtonKind.Tonal : ButtonKind.Primary) { IconName = Ic.List, Dialog = true });
        if (_canPlan) actions.Add(new LinkButton($"/woche/neu?rezept={id:D}", "week.add_recipe", _canWrite || _canList ? ButtonKind.Tonal : ButtonKind.Primary) { IconName = Ic.Calendar, Dialog = true });
        if (_canWrite)
        {
            actions.Add(new LinkButton($"/rezepte/{id}/edit", "common.edit", ButtonKind.Primary) { IconName = Ic.Edit, Dialog = true });
            actions.Add(new PostButton($"/rezepte/{id}/trash", "common.delete") { Kind = ButtonKind.QuietDanger, Mini = false, IconName = Ic.Trash, Fields = [("next", "/")] });
        }
        if (actions.Count > 0) page.Add(new ActionBar(null, null, [.. actions]));
    }
}

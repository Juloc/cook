using Base.Core;
using Base.Ui;

namespace Cook.Recipes;

/// <summary>
/// The home page: the household's recipes as a grid of cards (name, total time, stars, heart), a search in the name and the ingredients, the chips "All" and "Favourites", a cursor for more. Without recipes the empty state offers the first one.
/// </summary>
[Page("/", "recipes.read")]
public sealed class RecipesPage(ReadRecipes read) : Page
{
    private Page<RecipeRow> _list = new([], null);
    private string _query = "";
    private bool _favourites;
    private bool _canWrite;

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("recipes.write");
        _query = (c.Query("q") ?? "").Trim();
        if (_query.Length > 100) _query = _query[..100];
        _favourites = c.Query("fav") == "1";
        var result = await c.Run(read, new RecipesQuery(c.Query("after"), PageRequest.DefaultLimit, _query.Length == 0 ? null : _query, _favourites));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _list = result.Value;
    }

    private string Address(bool favourites, string? after)
    {
        var parts = new List<string>(3);
        if (_query.Length > 0) parts.Add("q=" + Uri.EscapeDataString(_query));
        if (favourites) parts.Add("fav=1");
        if (after is not null) parts.Add("after=" + after);
        return parts.Count == 0 ? "/" : "?" + string.Join('&', parts);
    }

    /// <summary>One recipe: the name as the link, the time, the stars and the heart.</summary>
    private sealed class Tile(RecipeRow r) : IComponent
    {
        public void Write(ref Html h)
        {
            h.Open(Tag.H3); h.Class("rtile-name"u8);
            h.Open(Tag.A); h.SetUrl(Attr.Href, "/rezepte/", r.Id); h.Text(r.Name); h.Close(Tag.A);
            h.Close(Tag.H3);
            h.Open(Tag.P); h.Class("muted"u8); h.Class("rtile-meta"u8);
            if (r.TotalMin > 0) { Icon.Write(ref h, Ic.Clock); new Say("recipes.minutes", ("n", r.TotalMin.ToString(System.Globalization.CultureInfo.InvariantCulture))).Write(ref h); }
            h.Close(Tag.P);
            h.Open(Tag.P); h.Class("rtile-foot"u8);
            Stars.Write(ref h, r.Rating);
            if (r.Favourite) { h.Open(Tag.Span); h.Class("rtile-heart"u8); h.AttrT(Attr.AriaLabel, "recipes.favourite"); Icon.Write(ref h, "heart", null, true); h.Close(Tag.Span); }
            h.Close(Tag.P);
        }
    }

    public override void Define(PageBody page)
    {
        page.Title("recipes.title").Sub("recipes.sub");
        var filtered = _query.Length > 0 || _favourites;
        page.Add(new El(Tag.Div,
            new Toolbar("recipes.search", "/") { SearchValue = _query, SearchPlaceholderKey = "recipes.search", Keep = _favourites ? [("fav", "1")] : [] },
            new Chips("recipes.filter", new Chip(Address(false, null), "recipes.filter.all", On: !_favourites), new Chip(Address(true, null), "recipes.filter.favourites", On: _favourites, IconName: "heart"))));
        if (_list.Items.Count == 0)
        {
            page.Add(filtered
                ? new EmptyState(Ic.Search, "recipes.none.title", "recipes.none.text")
                : new EmptyState("fork", "recipes.empty", _canWrite ? "recipes.empty.text" : "recipes.empty.read_only", _canWrite ? "/rezepte/new" : null, "recipes.new") { Dialog = true });
            return;
        }
        page.Add(new El(Tag.Div, _list.Items.Select(r => (IComponent)new Card(null, new Tile(r))).ToArray()).Class("rgrid"));
        page.Add(new Pager(_list.Next is { } next ? Address(_favourites, next) : null));
        if (_canWrite) page.Add(new ActionBar(null, null, new LinkButton("/rezepte/new", "recipes.new", ButtonKind.Primary) { IconName = Ic.Plus, Dialog = true }) { Pill = true, InHeadWide = true });
    }
}

/// <summary>Five small stars, the first <c>n</c> filled; the words for a screen reader come from the count.</summary>
internal static class Stars
{
    public static void Write(ref Html h, int n)
    {
        h.Open(Tag.Span); h.Class("stars"u8); h.Set(Attr.Role, "img"); h.Set(Attr.AriaLabel, n.ToString(System.Globalization.CultureInfo.InvariantCulture) + " / 5");
        for (var i = 1; i <= 5; i++) Icon.Write(ref h, Ic.Star, null, i <= n);
        h.Close(Tag.Span);
    }
}

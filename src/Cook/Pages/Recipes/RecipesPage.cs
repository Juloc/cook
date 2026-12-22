using System.Globalization;
using Base.Core;
using Base.Ui;

namespace Cook.Recipes;

/// <summary>
/// The home page: the recipes the person sees, as the base's list page (a search in the name and the ingredients, the chips "All" and "Favourites", a row per recipe with its time, stars and heart, a cursor for more).
/// Without recipes the empty state offers the first one.
/// </summary>
[Page("/", "recipes.read")]
public sealed class RecipesPage(ReadRecipes read) : ListPage<RecipeRow>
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

    /// <summary>The second line of a row: the total time (when known) and the stars.</summary>
    private sealed class Fact(RecipeRow r) : IComponent
    {
        public void Write(ref Html h)
        {
            if (r.TotalMin > 0) { new Say("recipes.minutes", ("n", r.TotalMin.ToString(CultureInfo.InvariantCulture))).Write(ref h); h.Text(" · "); }
            Stars.Write(ref h, r.Rating);
        }
    }

    /// <summary>The end of a row: the heart of a favourite, and "only you" for a private recipe.</summary>
    private sealed class Marks(RecipeRow r) : IComponent
    {
        public void Write(ref Html h)
        {
            if (r.Private) { h.Open(Tag.Span); h.T("recipes.private"); h.Close(Tag.Span); h.Text(" "); }
            if (r.Favourite) Stars.Heart(ref h);
        }
    }

    protected override ListSpec<RecipeRow> Spec()
    {
        var filtered = _query.Length > 0 || _favourites;
        var firstStepShown = !filtered && _list.Items.Count == 0;
        return new ListSpec<RecipeRow>
        {
            TitleKey = "recipes.title",
            HeadHidden = true,
            // "New recipe" stands in the frame's bar, except where the empty state already offers it as the first step
            Action = _canWrite && !firstStepShown ? new ListAction("/rezepte/new", "recipes.new") { Dialog = true } : null,
            Bar = new ListBar("/") { SearchPlaceholderKey = "recipes.search", SearchValue = _query, Keep = _favourites ? [("fav", "1")] : [] },
            Above = new Chips("recipes.filter", new Chip(Address(false, null), "recipes.filter.all", On: !_favourites), new Chip(Address(true, null), "recipes.filter.favourites", On: _favourites, IconName: "heart")),
            Items = _list.Items,
            Rows = new ListRowSpec<RecipeRow>
            {
                Name = r => r.Name,
                Lead = _ => new Lead("fork"),
                Fact = r => new Fact(r),
                State = r => r.Favourite || r.Private ? new Marks(r) : null,
                Href = r => "/rezepte/" + r.Id,
            },
            Empty = filtered
                ? new ListEmpty(Ic.Search, "recipes.none.title", "recipes.none.text")
                : new ListEmpty("fork", "recipes.empty", _canWrite ? "recipes.empty.text" : "recipes.empty.read_only", _canWrite ? "/rezepte/new" : null, "recipes.new") { Dialog = true },
            Next = _list.Next is { } next ? Address(_favourites, next) : null,
        };
    }
}

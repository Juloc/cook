using System.Globalization;
using Base.Core;
using Base.Ui;

namespace Cook.Recipes;

/// <summary>
/// The home page: the recipes the person sees, as the base's explorer table with its filter bar (a search in the name and the ingredients, "Favourites", a time limit), sorted by a click on Name or Time, a cursor for more.
/// Everything chosen stands in the address. Without recipes the empty state offers the first one.
/// </summary>
[Page("/", "recipes.read")]
public sealed class RecipesPage(ReadRecipes read) : Page
{
    private Page<RecipeRow> _list = new([], null);
    private string _query = "";
    private bool _favourites;
    private string _time = "all";           // ?time=30|60
    private (string Key, bool Descending) _sort = ("name", false);
    private bool _canWrite;

    private static readonly Column<RecipeRow>[] Columns =
    [
        new("recipes.col.name", static (ref Html h, RecipeRow r) => h.Text(r.Name)) { Link = static (ref Html h, RecipeRow r) => h.SetUrl(Attr.Href, "/rezepte/", r.Id), SortKey = "name" },
        new("recipes.col.time", static (ref Html h, RecipeRow r) => { if (r.TotalMin > 0) new Say("recipes.minutes", ("n", r.TotalMin.ToString(CultureInfo.InvariantCulture))).Write(ref h); }) { SortKey = "time", Width = ColumnWidth.Narrow },
        new("recipes.col.rating", static (ref Html h, RecipeRow r) => { if (r.Rating > 0) Rating.Badge(r.Rating).Write(ref h); }) { Width = ColumnWidth.Narrow },
        new("recipes.col.private", static (ref Html h, RecipeRow r) => { if (r.Private) new Badge("recipes.private", BadgeKind.Neutral) { IconName = Ic.Lock }.Write(ref h); }) { State = true, Width = ColumnWidth.Medium },
    ];

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("recipes.write");
        _query = (c.Query("q") ?? "").Trim();
        if (_query.Length > 100) _query = _query[..100];
        _favourites = c.Query("fav") == "1";
        _time = c.Query("time") is "30" or "60" ? c.Query("time")! : "all";
        _sort = TableSort.Parse(c.Query("sort"), c.Query("dir"), ReadRecipes.Sorts, "name", false);
        var result = await c.Run(read, new RecipesQuery(c.Query("after"), PageRequest.DefaultLimit, _query.Length == 0 ? null : _query, _favourites,
            _time == "all" ? null : int.Parse(_time, CultureInfo.InvariantCulture), _sort.Key, _sort.Descending));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _list = result.Value;
    }

    /// <summary>The address with search and filters, and (for the next page) the sort and the cursor. The sort of the header links is added by the table.</summary>
    private string Address(string? after, bool withSort)
    {
        var parts = new List<string>(6);
        if (_query.Length > 0) parts.Add("q=" + Uri.EscapeDataString(_query));
        if (_favourites) parts.Add("fav=1");
        if (_time != "all") parts.Add("time=" + _time);
        if (withSort && !_sort.Equals(("name", false))) parts.Add("sort=" + _sort.Key + "&dir=" + (_sort.Descending ? "desc" : "asc"));
        if (after is not null) parts.Add("after=" + after);
        return parts.Count == 0 ? "/" : "/?" + string.Join('&', parts);
    }

    public override void Define(PageBody page)
    {
        page.Title("recipes.title");
        var filtered = _query.Length > 0 || _favourites || _time != "all";
        IComponent empty = filtered
            ? new EmptyState(Ic.Search, "recipes.none.title", "recipes.none.text")
            : new EmptyState("fork", "recipes.empty", _canWrite ? "recipes.empty.text" : "recipes.empty.read_only", _canWrite ? "/rezepte/new" : null, "recipes.new") { Dialog = true };
        var firstStepShown = !filtered && _list.Items.Count == 0;
        List<(string, string)> keep = [];
        if (!_sort.Equals(("name", false))) { keep.Add(("sort", _sort.Key)); keep.Add(("dir", _sort.Descending ? "desc" : "asc")); }
        FilterItem[] filters =
        [
            FilterItem.Toggle("fav", "recipes.filter.favourites", _favourites),
            FilterItem.Select("time", "recipes.f.time", [new("all", "recipes.f.time.any"), new("30", "recipes.f.time.30"), new("60", "recipes.f.time.60")], _time, "all"),
        ];
        page.Add(new Table<RecipeRow>(_list.Items, Columns, "recipes.empty")
        {
            LabelKey = "recipes.title",
            Explorer = true,
            Key = "recipes",
            Head = new FilterBar("recipes.search", "/", filters) { SearchValue = _query, SearchPlaceholderKey = "recipes.search", Keep = keep },
            KeepHeadWhenEmpty = filtered,
            Foot = new Pager(_list.Next is { } next ? Address(next, withSort: true) : null),
            Sort = new TableSort(_sort.Key, _sort.Descending, Address(null, withSort: false)),
            Empty = empty,
        });
        // "New recipe" stands in the frame's bar, except where the empty state already offers it as the first step
        if (_canWrite && !firstStepShown) page.Add(new ActionBar(null, null, new LinkButton("/rezepte/new", "recipes.new", ButtonKind.Primary) { IconName = Ic.Plus, Dialog = true }));
    }
}

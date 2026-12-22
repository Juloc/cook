using Base.Core;
using Base.Ui;

namespace Cook.Stock;

/// <summary>
/// The stock as the base's explorer table with its filter bar (a search, the places and the states), sorted by a click on Thing, Best before or State, a cursor for more. The row menu uses things up at once;
/// the other form of the page ("by place") is linked in the page's menu and takes the same filter.
/// </summary>
[Page("/vorrat", "stock.read")]
public sealed class StockPage(ReadStock read) : Page
{
    private StockView _view = new([], null, []);
    private StockFilter _filter = new("", [], []);
    private (string Key, bool Descending) _sort = ("name", false);
    private bool _canWrite;

    private static readonly Column<StockItem>[] Columns =
    [
        new("stock.col.thing", static (ref Html h, StockItem i) => h.Text(i.Name)) { Link = static (ref Html h, StockItem i) => h.SetUrl(Attr.Href, "/vorrat/", i.Id), SortKey = "name", KeepWide = true },
        new("stock.col.amount", static (ref Html h, StockItem i) => h.Text(i.AmountText)) { Width = ColumnWidth.Narrow },
        new("stock.col.min", static (ref Html h, StockItem i) => StockTags.AtLeast(ref h, i)) { Width = ColumnWidth.Narrow, Priority = ColumnPriority.Low, PhoneHide = true },
        new("stock.place", static (ref Html h, StockItem i) => h.Text(StockTags.Places(i))) { Priority = ColumnPriority.Medium },
        new("stock.col.due", static (ref Html h, StockItem i) => { if (i.BestBefore is { } d) h.ShortDate(d); }) { SortKey = "due", Width = ColumnWidth.Narrow, PhoneHide = true },
        new("stock.col.state", static (ref Html h, StockItem i) => StockTags.Write(ref h, i)) { SortKey = "state", State = true },
    ];

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("stock.write");
        _filter = StockFilter.Read(c);
        _sort = TableSort.Parse(c.Query("sort"), c.Query("dir"), ReadStock.Sorts, "name", false);
        var result = await c.Run(read, _filter.Query(_sort.Key, _sort.Descending, c.Query("after"), PageRequest.DefaultLimit));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _view = result.Value;
    }

    private string Sorted => _sort.Equals(("name", false)) ? "" : "sort=" + _sort.Key + "&dir=" + (_sort.Descending ? "desc" : "asc");

    public override void Define(PageBody page)
    {
        page.Title("stock.title");
        List<(string, string)> keep = [];
        if (Sorted.Length > 0) { keep.Add(("sort", _sort.Key)); keep.Add(("dir", _sort.Descending ? "desc" : "asc")); }
        IComponent empty = _filter.Active
            ? new EmptyState(Ic.Search, "stock.none.title", "stock.none.text")
            : new EmptyState(Ic.Archive, "stock.empty", _canWrite ? "stock.empty.text" : "stock.empty.read_only", _canWrite ? "/vorrat/dazu" : null, "stock.add") { Dialog = true };
        var table = new Table<StockItem>(_view.Items, Columns, "stock.empty")
        {
            LabelKey = "stock.title",
            Explorer = true,
            Key = "stock",
            Head = _filter.Bar("/vorrat", _view.Places, keep),
            KeepHeadWhenEmpty = _filter.Active,
            Foot = new Pager(_view.Next is { } next ? _filter.Address("/vorrat", Sorted.Length > 0 ? Sorted : null, "after=" + next) : null),
            Sort = new TableSort(_sort.Key, _sort.Descending, _filter.Address("/vorrat")),
            Empty = empty,
            RowMenu = _canWrite
                ? new TableMenu<StockItem>(static i => i.Id,
                    MenuItem.Link("stock.add", "/vorrat/{id}/dazu", Ic.Plus, dialog: true),
                    MenuItem.Link("stock.use", "/vorrat/{id}/verbraucht", Ic.Check, dialog: true),
                    MenuItem.Link("stock.throw", "/vorrat/{id}/wegwerfen", Ic.Trash, dialog: true))
                : null,
        };
        page.Add(table);
        List<IComponent> actions = [];
        if (_canWrite) actions.Add(new LinkButton("/vorrat/dazu", "stock.add", ButtonKind.Primary) { IconName = Ic.Plus, Dialog = true });
        actions.Add(new LinkButton(_filter.Address("/vorrat/orte"), "stock.view.places", ButtonKind.Quiet) { IconName = Ic.Grid, InMenu = true });
        if (_canWrite) actions.Add(new LinkButton("/settings/places", "places.manage", ButtonKind.Quiet) { IconName = Ic.Sliders, InMenu = true });
        page.Add(new ActionBar(null, null, [.. actions]));
    }
}

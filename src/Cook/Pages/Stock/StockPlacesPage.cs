using Base.Ui;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>The stock by place: a card per place with its things, what lies there, and a meter of what the household has against the least quantity. The same filter as the table, in the address.</summary>
[Page("/vorrat/orte", "stock.read")]
[Budget(Kb = 500)]        // the whole stock by place (at most 200 things), a row each
public sealed class StockPlacesPage(ReadStock read) : Page
{
    private StockView _view = new([], null, []);
    private StockFilter _filter = new("", [], []);
    private bool _canWrite;

    private const int Columns = 3;

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("stock.write");
        _filter = StockFilter.Read(c);
        var result = await c.Run(read, _filter.Query("name", false, null, ReadStock.MaxLimit));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _view = result.Value;
    }

    public override void Define(PageBody page)
    {
        page.Title("stock.title");
        page.Add(_filter.Bar("/vorrat/orte", _view.Places, []));

        var cards = new List<IComponent>();
        foreach (var place in _view.Places.Select(p => (Id: (Guid?)p.Id, p.Name)).Append((null, "")))
        {
            if (_filter.Places.Count > 0 && (place.Id is not { } id || !_filter.Places.Contains(id))) continue;
            // a thing stands where its lots are; without any lot, at its usual place
            var rows = _view.Items
                .Select(i => (Item: i, Lots: i.Lots.Where(l => l.PlaceId == place.Id && l.Quantity > 0).ToList()))
                .Where(x => x.Lots.Count > 0 || (x.Item.Empty && x.Item.PlaceId == place.Id))
                .ToList();
            if (rows.Count == 0) continue;
            // the base's card with a name of the data in its head; open, and foldable
            cards.Add(new FoldCard(place.Id is null ? "stock.no_place" : "stock.place", new RowList(rows.Select(r => (IComponent)Row(r.Item, r.Lots)).ToArray()))
            { TitleText = place.Id is null ? null : place.Name, Open = true });
        }
        // three cards side by side on a wide screen, one under the other on a phone (the base has no grid that takes as many columns as fit)
        foreach (var row in cards.Chunk(Columns))
            page.Add(new PanelRow([.. row.Select(card => (1, card)), .. Enumerable.Repeat((1, (IComponent)new El(Tag.Div)), Columns - row.Length)]));
        if (cards.Count == 0)
            page.Add(_filter.Active
                ? new EmptyState(Ic.Search, "stock.none.title", "stock.none.text")
                : new EmptyState(Ic.Archive, "stock.empty", _canWrite ? "stock.empty.text" : "stock.empty.read_only", _canWrite ? "/vorrat/dazu" : null, "stock.add") { Dialog = true });
        if (_view.Next is not null) page.Add(Notice.Info("stock.more"));

        List<IComponent> actions = [];
        if (_canWrite) actions.Add(new LinkButton("/vorrat/dazu", "stock.add", ButtonKind.Primary) { IconName = Ic.Plus, Dialog = true });
        actions.Add(new LinkButton(_filter.Address("/vorrat"), "stock.view.table", ButtonKind.Quiet) { IconName = Ic.List, InMenu = true });
        if (_canWrite) actions.Add(new LinkButton("/settings/places", "places.manage", ButtonKind.Quiet) { IconName = Ic.Sliders, InMenu = true });
        page.Add(new ActionBar(null, null, [.. actions]));
    }

    private static ListRow Row(StockItem item, List<LotRow> here)
    {
        var amount = here.Count == 0 ? "0" : string.Join(" + ", here.GroupBy(l => l.Unit.ToLowerInvariant()).Select(g => Quantity.Text(g.Sum(l => l.Quantity), g.First().Unit)));
        var row = new ListRow(null, new Text(item.Name), new RowLine(item, amount, here), StockTags.Tag(item)) { Href = "/vorrat/" + item.Id.ToString("D") };
        if (item.Minimum is not { } min || item.Have is not { } have) return row;
        return new ListRow(null, new Text(item.Name), new RowLine(item, amount, here), StockTags.Tag(item))
        {
            Href = row.Href,
            Extra = [new Meter((double)have, (double)min) { Bare = true, Tone = item.Low ? "warn" : "ok", Text = Quantity.Text(have, item.MinUnit) + " / " + Quantity.Text(min, item.MinUnit) }],
        };
    }

    /// <summary>"2 l · at least 2 l · 25 Dec".</summary>
    private sealed class RowLine(StockItem item, string amount, List<LotRow> here) : IComponent
    {
        public void Write(ref Html h)
        {
            h.Text(amount);
            if (item.Minimum is not null) { h.Text(" · "); StockTags.AtLeast(ref h, item); }
            var next = here.Where(l => l.FrozenOn is null && l.BestBefore is not null).Select(l => l.BestBefore!.Value).DefaultIfEmpty().Min();
            if (next != default) { h.Text(" · "); h.ShortDate(next); }
        }
    }
}

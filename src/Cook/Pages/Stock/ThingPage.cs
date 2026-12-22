using Base.Ui;

namespace Cook.Stock;

/// <summary>One thing of the stock: how much there is, its lots (a tap opens one), and the steps: add, used up, throw away, edit, delete (with Undo).</summary>
[Page("/vorrat/{id:guid}", "stock.read")]
public sealed class ThingPage(ReadStock read) : Page
{
    private StockItem _i = new(Guid.Empty, "", true, null, null, null, null, null, null, "", null, [], null, true, false, false, false, false);
    private bool _canWrite;

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("stock.write");
        var result = await c.Run(read, new StockQuery(ThingId: c.RouteGuid("id") ?? Guid.Empty));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        if (result.Value.Items.Count != 1) { c.Fail(Base.Core.Error.NotFound()); return; }
        _i = result.Value.Items[0];
    }

    private static ListRow Fact(string key, IComponent value) => new(null, new Say(key), value);

    public override void Define(PageBody page)
    {
        var address = "/vorrat/" + _i.Id.ToString("D");
        page.TitleOf(_i.Name).Back("/vorrat");

        List<IComponent> facts = [Fact("stock.col.amount", new Text(_i.AmountText))];
        if (_i.Minimum is not null) facts.Add(Fact("stock.col.min", new Text(_i.MinimumText)));
        if (_i.UsualPlace is not null) facts.Add(Fact("stock.usual_place", new Text(_i.UsualPlace)));
        facts.Add(Fact("list.aisle", _i.Aisle is null ? new Say("list.other") : new Text(_i.Aisle)));
        facts.Add(Fact("list.edible", new Say(_i.Edible ? "stock.yes" : "stock.no")));
        var about = new Card(null, new El(Tag.Div, StockTags.Tag(_i)).Class("cluster"), new RowList(facts.ToArray()) { Variant = ListVariant.Dense });

        var lots = _i.Lots.Where(l => l.Quantity > 0).ToList();
        var there = lots.Count == 0
            ? new Card("stock.lots", new EmptyState(Ic.Archive, "stock.lots.none", "stock.lots.none.text") { Compact = true })
            : new Card("stock.lots", new RowList(lots.Select(l => (IComponent)new ListRow(null, new Text(Quantity.Text(l.Quantity, l.Unit)), new LotLine(l))
            {
                Href = _canWrite ? "/vorrat/posten/" + l.Id.ToString("D") : null,
            }).ToArray()));
        // the lots beside the facts on a wide screen, below them on a phone
        page.Add(new PanelRow((1, about), (2, there)));

        if (!_canWrite) return;
        page.Add(new ActionBar(null, null,
            new LinkButton(address + "/dazu", "stock.add", ButtonKind.Primary) { IconName = Ic.Plus, Dialog = true },
            new LinkButton(address + "/verbraucht", "stock.use", ButtonKind.Tonal) { IconName = Ic.Check, Dialog = true },
            new LinkButton(address + "/wegwerfen", "stock.throw", ButtonKind.Quiet) { IconName = Ic.Trash, Dialog = true },
            new LinkButton(address + "/edit", "common.edit", ButtonKind.Quiet) { IconName = Ic.Edit, Dialog = true },
            new PostButton(address + "/trash", "common.delete") { Kind = ButtonKind.QuietDanger, Mini = false, IconName = Ic.Trash }));
    }

    private sealed class LotLine(LotRow l) : IComponent
    {
        public void Write(ref Html h)
        {
            if (l.Place is null) h.T("stock.no_place"); else h.Text(l.Place);
            if (l.BestBefore is { } due) { h.Text(" · "); h.T("stock.best_before"); h.Text(" "); h.ShortDate(due); }
            if (l.OpenedOn is { } opened) { h.Text(" · "); h.T("stock.opened"); h.Text(" "); h.ShortDate(opened); }
            if (l.FrozenOn is { } frozen) { h.Text(" · "); h.T("stock.state.frozen"); h.Text(" "); h.ShortDate(frozen); }
        }
    }
}

using Base.Ui;

namespace Cook.Shopping;

/// <summary>
/// The rows of one shopping list: one table with a folding group per aisle (rows without one under "other") and the group "in the cart" below.
/// The page and its live part write exactly this, so a change from another person replaces only what differs.
/// </summary>
/// <param name="address">The address of the page with the list ("/liste?list=..."), where the ticks post.</param>
internal sealed class ShoppingRows(ListView view, bool canWrite, string address) : IComponent
{
    private static readonly string[] Swap = ["shop-list"];

    public void Write(ref Html h)
    {
        var groups = new List<TableGroup<EntryRow>>();
        var open = view.Entries.TakeWhile(e => !e.InCart).ToList();
        var cart = view.Entries.Skip(open.Count).ToList();
        foreach (var aisle in open.GroupBy(e => e.Aisle))
        {
            var rows = aisle.ToList();
            var title = aisle.Key ?? h.Plain("list.other");
            groups.Add(new TableGroup<EntryRow>(title, rows) { Count = rows.Count });
        }
        if (cart.Count > 0) groups.Add(new TableGroup<EntryRow>(h.Plain("list.cart"), cart) { Count = cart.Count });

        var write = canWrite;
        var target = address;
        var inCart = cart.Count;
        new Table<EntryRow>(new TableGroups<EntryRow>(groups), [new("list.col.thing", (ref Html w, EntryRow e) => Row(ref w, e, write, target, inCart)) { Wrap = true }], "list.empty")
        {
            LabelKey = "list.title",
            Explorer = true,
            Empty = new EmptyState(Ic.CheckCircle, "list.empty", write ? "list.empty.text" : "list.empty.read_only"),
        }.Write(ref h);

        if (view.More) Notice.Info("list.more").Write(ref h);
    }

    private static void Row(ref Html h, EntryRow e, bool canWrite, string address, int inCart)
    {
        var meta = new List<TickPart>(3);
        if (e.Amount.Length > 0) meta.Add(new(e.Amount, Kind: TickPartKind.Accent));
        if (e.Note.Length > 0) meta.Add(new(e.Note));
        if (e.Recipe is not null) meta.Add(new(h.Plain("list.for").Replace("{name}", e.Recipe, StringComparison.Ordinal), Ic.Book));
        else if (e.AddedBy is not null) meta.Add(new(e.AddedBy, Ic.User));
        if (canWrite)
        {
            // the page's "shopping done" stands in the frame's bar, which a swap does not reach: the tick that fills an empty cart, and the untick that empties it, load the page
            var turnsCart = e.InCart ? inCart == 1 : inCart == 0;
            new TickCell(e.Name, "/liste/eintrag/" + e.Id.ToString("D"), address, e.InCart ? "list.untick" : "list.tick")
            {
                Done = e.InCart,
                Fields = [("do", "tick"), ("id", e.Id.ToString("D")), ("version", e.Version.ToString(System.Globalization.CultureInfo.InvariantCulture))],
                Meta = [.. meta],
                SwapParts = turnsCart ? null : Swap,
                AnchorId = "e-" + e.Id.ToString("N"),
            }.Write(ref h);
            return;
        }
        // a reader sees the same words without the ring and without a way into the dialog (the cart is its own group)
        h.Text(e.Name);
        if (meta.Count == 0) return;
        h.Open(Tag.P); h.Text(string.Join(" · ", meta.Select(m => m.Text))); h.Close(Tag.P);
    }
}

/// <summary>What the live region of the list holds, at load and when asked again: what is low in stock on top, then the rows.</summary>
internal sealed class ListBody(IReadOnlyList<Cook.Stock.LowItem> low, ListView view, bool canWrite, string address) : IComponent
{
    public void Write(ref Html h)
    {
        new LowRows(low, canWrite, address).Write(ref h);
        new ShoppingRows(view, canWrite, address).Write(ref h);
    }
}

/// <summary>
/// "Low in stock": what is below its minimum and on no list, with what is missing and a round plus that puts it on this list. Nothing is put there by itself; without anything low nothing is written.
/// </summary>
internal sealed class LowRows(IReadOnlyList<Cook.Stock.LowItem> low, bool canWrite, string address) : IComponent
{
    public void Write(ref Html h)
    {
        if (low.Count == 0) return;
        new Card("stock.low.title", new RowList(low.Select(Row).ToArray())).Write(ref h);
    }

    private IComponent Row(Cook.Stock.LowItem item)
    {
        var sub = item.Have == 0
            ? new Say("stock.low.empty", ("min", Cook.Stock.Quantity.Text(item.Minimum, item.Unit)))
            : new Say("stock.low.some", ("have", Cook.Stock.Quantity.Text(item.Have, item.Unit)), ("min", Cook.Stock.Quantity.Text(item.Minimum, item.Unit)));
        IComponent[] end = canWrite
            ? [new PostButton(address, "stock.low.add") { IconName = Ic.Plus, IconOnly = true, Fields = [("do", "low"), ("id", item.ThingId.ToString("D"))] }]
            : [];
        return new ListRow(null, new Text(item.Name), sub, end);
    }
}

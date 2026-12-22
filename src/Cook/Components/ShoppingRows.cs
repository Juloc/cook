using Base.Ui;

namespace Cook.Shopping;

/// <summary>
/// The rows of one shopping list: one table with a folding group per aisle (rows without one under "other") and the group "in the cart" below, then "shopping done" while the cart holds something.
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
        new Table<EntryRow>(new TableGroups<EntryRow>(groups), [new("list.col.thing", (ref Html w, EntryRow e) => Row(ref w, e, write, target)) { Wrap = true }], "list.empty")
        {
            LabelKey = "list.title",
            Explorer = true,
            Empty = new EmptyState(Ic.CheckCircle, "list.empty", write ? "list.empty.text" : "list.empty.read_only"),
        }.Write(ref h);

        if (view.More) Notice.Info("list.more").Write(ref h);
        if (write && cart.Count > 0)
            new Form(address, new HiddenField("do", "finish"), new Button("list.finish", ButtonKind.Tonal) { IconName = Ic.Check }) { SwapParts = Swap }.Write(ref h);
    }

    private static void Row(ref Html h, EntryRow e, bool canWrite, string address)
    {
        var meta = new List<TickPart>(3);
        if (e.Amount.Length > 0) meta.Add(new(e.Amount, Kind: TickPartKind.Accent));
        if (e.Note.Length > 0) meta.Add(new(e.Note));
        if (e.Recipe is not null) meta.Add(new(h.Plain("list.for").Replace("{name}", e.Recipe, StringComparison.Ordinal), Ic.Book));
        else if (e.AddedBy is not null) meta.Add(new(e.AddedBy, Ic.User));
        if (canWrite)
        {
            new TickCell(e.Name, "/liste/eintrag/" + e.Id.ToString("D"), address, e.InCart ? "list.untick" : "list.tick")
            {
                Done = e.InCart,
                Fields = [("do", "tick"), ("id", e.Id.ToString("D")), ("version", e.Version.ToString(System.Globalization.CultureInfo.InvariantCulture))],
                Meta = [.. meta],
                SwapParts = Swap,
                AnchorId = "e-" + e.Id.ToString("N"),
            }.Write(ref h);
            return;
        }
        // a reader sees the same row without the ring and without a way into the dialog
        h.Open(Tag.Span); h.Class("tick-cell"u8); if (e.InCart) h.Class("is-done"u8);
        h.Open(Tag.Span); h.Class("tick-main"u8);
        h.Open(Tag.Span); h.Class("tick-title"u8); if (e.InCart) h.Class("done"u8); h.Text(e.Name); h.Close(Tag.Span);
        h.Open(Tag.Span); h.Class("tick-sub"u8);
        foreach (var part in meta) { h.Open(Tag.Span); h.Text(part.Text); h.Close(Tag.Span); }
        h.Close(Tag.Span);
        h.Close(Tag.Span);
        h.Close(Tag.Span);
    }
}

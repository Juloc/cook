using Base.Ui;

namespace Cook.Stock;

/// <summary>Takes a quantity of a thing out of the stock. "Used up" and "throw away" take the same lots in the same order (opened first, then the one that runs out first).</summary>
public abstract class UsePage(ReadStock read, UseFromStock use) : Page
{
    private StockItem? _item;

    protected abstract string TitleKey { get; }
    protected abstract string Segment { get; }

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, new StockQuery(ThingId: c.RouteGuid("id") ?? Guid.Empty));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        if (result.Value.Items.Count != 1) { c.Fail(Base.Core.Error.NotFound()); return; }
        _item = result.Value.Items[0];
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var result = await c.Run(use, new UseInput(id, form.Get("amount")));
        if (!result.Ok) return PageResult.From(result.Error!);
        return PageResult.Redirect("/vorrat/" + id.ToString("D"), result.Value.Short ? "hint.stock_short" : "hint.stock_used", item: new HintItem("thing", id));
    }

    public override void Define(PageBody page)
    {
        var item = _item!;
        var back = "/vorrat/" + item.Id.ToString("D");
        var unit = item.Lots.FirstOrDefault(l => l.Quantity > 0)?.Unit ?? "";
        page.Title(TitleKey).AddDialog(new FormDialog<StockItem>(TitleKey, back + "/" + Segment, back, item,
            i => [StockForms.Amount(Form, unit.Length == 0 ? "1" : "1 " + unit).Hint("stock.have_now", ("n", i.AmountText)).Required()])
        { SubmitKey = TitleKey });
    }
}

[Page("/vorrat/{id:guid}/verbraucht", "stock.write", MaxBody = 4096)]
public sealed class UsedPage(ReadStock read, UseFromStock use) : UsePage(read, use)
{
    protected override string TitleKey => "stock.use";
    protected override string Segment => "verbraucht";
}

[Page("/vorrat/{id:guid}/wegwerfen", "stock.write", MaxBody = 4096)]
public sealed class ThrowPage(ReadStock read, UseFromStock use) : UsePage(read, use)
{
    protected override string TitleKey => "stock.throw";
    protected override string Segment => "wegwerfen";
}

using System.Globalization;
using Base.Ui;

namespace Cook.Stock;

/// <summary>One lot: its quantity, place, date and whether it is opened or frozen; "throw away" removes it at once, with Undo.</summary>
[Page("/vorrat/posten/{id:guid}", "stock.write", MaxBody = 8192)]
public sealed class LotPage(ReadLot read, UpdateLot update, TakeFromStock take) : Page
{
    private const string FormId = "lot-form";
    private LotDetail? _d;

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, c.RouteGuid("id") ?? Guid.Empty);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _d = result.Value;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var back = Guid.TryParse(form.Get("thing"), out var thing) ? "/vorrat/" + thing.ToString("D") : "/vorrat";
        if (form.Get("do") == "delete")
        {
            var gone = await c.Run(take, id);
            return gone.Ok
                ? PageResult.Redirect(back, "hint.lot_deleted", action: new HintAction($"/vorrat/posten/{id:D}/zurueck", "common.undo", Post: true), item: new HintItem("lot", id))
                : PageResult.From(gone.Error!);
        }
        if (!StockForms.Day(form, "bestBefore", out var due)) return StockForms.BadDay("bestBefore");
        _ = long.TryParse(form.Get("version"), NumberStyles.None, CultureInfo.InvariantCulture, out var version);
        var place = StockForms.Posted(form, "place") is { } p && p != Guid.Empty ? p : (Guid?)null;
        var result = await c.Run(update, new LotChange(id, version, form.Get("amount"), place, due, form.Get("opened") == "1", form.Get("frozen") == "1"));
        if (result.Ok) return PageResult.Redirect(back, "hint.saved_list");
        return result.Error!.Code == "lot.changed" ? PageResult.Again(result.Error) : PageResult.From(result.Error);
    }

    public override void Define(PageBody page)
    {
        var d = _d!;
        var back = "/vorrat/" + d.ThingId.ToString("D");
        page.TitleOf(d.Name).AddDialog(new FormDialog<LotDetail>("stock.lot", "/vorrat/posten/" + d.Lot.Id.ToString("D"), back, d, x =>
        [
            StockForms.Amount(Form, Quantity.Text(x.Lot.Quantity, x.Lot.Unit)).Required(),
            StockForms.Place("place", "stock.place", Form, x.Places, x.Lot.PlaceId),
            StockForms.Date("bestBefore", Form, x.Lot.BestBefore),
            new FormCheck("opened", "stock.opened", Form, x.Lot.OpenedOn is not null),
            new FormCheck("frozen", "stock.state.frozen", Form, x.Lot.FrozenOn is not null),
        ])
        {
            FormId = FormId,
            Hidden = [("version", d.Lot.Version.ToString(CultureInfo.InvariantCulture)), ("thing", d.ThingId.ToString("D"))],
            Start = [new Button("stock.throw", ButtonKind.QuietDanger) { FormId = FormId, Name = "do", Value = "delete", NoValidate = true, IconName = Ic.Trash }],
        });
    }
}

[Page("/vorrat/posten/{id:guid}/zurueck", "stock.write", PostOnly = true, MaxBody = 4096)]
public sealed class LotUndoPage(UndoTakeLot undo) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page) { }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(undo, c.RouteGuid("id") ?? Guid.Empty);
        return result.Ok ? PageResult.Redirect("/vorrat", "hint.stock_restored") : PageResult.From(result.Error!);
    }
}

using Base.Ui;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>The thing's own values: name, usual place, least quantity, aisle and whether it is food.</summary>
[Page("/vorrat/{id:guid}/edit", "stock.write", MaxBody = 8192)]
public sealed class ThingEditPage(ReadStock read, ReadAisles aisles, UpdateThing update) : Page
{
    private StockItem? _item;
    private IReadOnlyList<NamedRow> _places = [], _aisles = [];

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, new StockQuery(ThingId: c.RouteGuid("id") ?? Guid.Empty));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        if (result.Value.Items.Count != 1) { c.Fail(Base.Core.Error.NotFound()); return; }
        var all = await c.Run(aisles, default);
        if (!all.Ok) { c.Fail(all.Error!); return; }
        (_item, _places, _aisles) = (result.Value.Items[0], result.Value.Places, all.Value);
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var place = StockForms.Posted(form, "place") is { } p && p != Guid.Empty ? p : (Guid?)null;
        Guid? aisle = Guid.TryParse(form.Get("aisle"), out var a) ? a : null;
        var result = await c.Run(update, new ThingChange(id, form.Get("name"), place, form.Get("minimum"), aisle, form.Get("edible") == "1"));
        return result.Ok ? PageResult.Redirect("/vorrat/" + id.ToString("D"), "hint.saved_list") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        var item = _item!;
        var back = "/vorrat/" + item.Id.ToString("D");
        page.Title("stock.edit").AddDialog(new FormDialog<StockItem>("stock.edit", back + "/edit", back, item, i =>
        [
            new FormControl("name", "list.name", Form, maxLength: ListWrites.MaxName, start: i.Name).Required().Hints("off"),
            StockForms.Place("place", "stock.usual_place", Form, _places, i.PlaceId),
            new FormControl("minimum", "stock.col.min", Form, maxLength: 40, start: i.MinimumText).Hint("stock.min.hint").Hints("off"),
            new FormSelect("aisle", "list.aisle", Form, [new Choice("", "list.other"), .. _aisles.Select(x => new Choice(x.Id.ToString("D"), "", Text: x.Name))], i.AisleId?.ToString("D") ?? ""),
            new FormCheck("edible", "list.edible", Form, i.Edible),
        ]));
    }
}

/// <summary>Takes the thing out of the stock with all its lots; the toast offers Undo.</summary>
[Page("/vorrat/{id:guid}/trash", "stock.write", PostOnly = true, MaxBody = 4096)]
public sealed class ThingTrashPage(DeleteStockThing delete) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page) { }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var result = await c.Run(delete, id);
        return result.Ok
            ? PageResult.Redirect("/vorrat", "hint.stock_deleted", action: new HintAction($"/vorrat/{id:D}/undo", "common.undo", Post: true), item: new HintItem("thing", id))
            : PageResult.From(result.Error!);
    }
}

[Page("/vorrat/{id:guid}/undo", "stock.write", PostOnly = true, MaxBody = 4096)]
public sealed class ThingUndoPage(UndoDeleteStockThing undo) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page) { }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(undo, c.RouteGuid("id") ?? Guid.Empty);
        return result.Ok ? PageResult.Redirect("/vorrat", "hint.stock_restored") : PageResult.From(result.Error!);
    }
}

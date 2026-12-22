using Base.Ui;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>Something new into the stock: a thing the household does not keep yet, or a known one by its name.</summary>
[Page("/vorrat/dazu", "stock.write", MaxBody = 8192)]
public sealed class StockNewPage(ListPlaces places, PutInStock put) : Page
{
    private IReadOnlyList<NamedRow> _places = [];

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(places, default);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _places = result.Value;
    }

    public override ValueTask<PageResult> Post(PageContext c, FormData form) => StockForms.Put(c, form, put, null, "/vorrat");

    public override void Define(PageBody page) =>
        page.Title("stock.add").AddDialog(new FormDialog<string>("stock.add", "/vorrat/dazu", "/vorrat", "", _ => StockForms.PutFields(Form, true, _places, null, "")) { SubmitKey = "stock.add", SubmitIcon = Ic.Plus });
}

/// <summary>"Something more" of a thing: the place of last time is proposed.</summary>
[Page("/vorrat/{id:guid}/dazu", "stock.write", MaxBody = 8192)]
public sealed class StockMorePage(ReadStock read, PutInStock put) : Page
{
    private Guid _id;
    private StockView _view = new([], null, []);

    public override async ValueTask Load(PageContext c)
    {
        _id = c.RouteGuid("id") ?? Guid.Empty;
        var result = await c.Run(read, new StockQuery(ThingId: _id));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        if (result.Value.Items.Count != 1) { c.Fail(Base.Core.Error.NotFound()); return; }
        _view = result.Value;
    }

    public override ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        return StockForms.Put(c, form, put, id, "/vorrat/" + id.ToString("D"));
    }

    public override void Define(PageBody page)
    {
        var item = _view.Items[0];
        var back = "/vorrat/" + _id.ToString("D");
        var unit = item.Lots.FirstOrDefault()?.Unit ?? item.MinUnit;
        page.Title("stock.add").AddDialog(new FormDialog<StockItem>("stock.add", back + "/dazu", back, item,
            i => StockForms.PutFields(Form, false, _view.Places, i.ProposedPlaceId, unit.Length == 0 ? "1" : "1 " + unit))
        { SubmitKey = "stock.add", SubmitIcon = Ic.Plus });
    }
}

using System.Globalization;
using Base.Ui;

namespace Cook.Stock;

/// <summary>
/// After "shopping done": what was bought is offered for the stock in one dialog, each thing ticked, with its quantity, the place of last time and a best before date. "Skip" is one press and changes
/// nothing: the list stays cleared and the stock as it was.
/// </summary>
[Page("/liste/fertig/{run:guid}", "stock.write", MaxBody = 65536)]
[Budget(Kb = 500)]        // a whole shopping run at once (at most 100 rows of four fields)
public sealed class RunStockPage(ReadRunOffer read, StockRun put) : Page
{
    private const string FormId = "run-form";
    private Guid _run;
    private RunOffer _offer = new([], []);

    public override async ValueTask Load(PageContext c)
    {
        _run = c.RouteGuid("run") ?? Guid.Empty;
        var result = await c.Run(read, _run);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _offer = result.Value;
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var items = new List<RunItem>();
        var count = int.TryParse(form.Get("count"), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? Math.Min(n, ReadRunOffer.MaxRows) : 0;
        for (var i = 0; i < count; i++)
        {
            if (form.Get("take" + N(i)) != "1" || !Guid.TryParse(form.Get("id" + N(i)), out var entry)) continue;
            if (!StockForms.Day(form, "date" + N(i), out var due)) return StockForms.BadDay("date" + N(i));
            items.Add(new RunItem(i, entry, form.Get("amount" + N(i)), StockForms.Posted(form, "place" + N(i)), due));
        }
        var result = await c.Run(put, new RunInput(c.RouteGuid("run") ?? Guid.Empty, items));
        return result.Ok ? PageResult.Redirect("/liste", "hint.stock_run", [("n", result.Value)]) : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        var fields = new List<IComponent>();
        for (var i = 0; i < _offer.Rows.Count; i++)
        {
            var row = _offer.Rows[i];
            fields.Add(new HiddenField("id" + N(i), row.EntryId.ToString("D")));
            fields.Add(new FormCheck("take" + N(i), "", Form, true) { PlainLabel = row.Name });
            fields.Add(StockForms.Amount(Form, row.Amount.Length == 0 ? "1" : row.Amount, "amount" + N(i)));
            fields.Add(StockForms.Place("place" + N(i), "stock.place", Form, _offer.Places, row.PlaceId));
            fields.Add(StockForms.Date("date" + N(i), Form, null));
        }
        fields.Add(new HiddenField("count", N(_offer.Rows.Count)));
        var address = "/liste/fertig/" + _run.ToString("D");
        page.Title("stock.run").AddDialog(new DialogCard("stock.run", "/liste",
            [_offer.Rows.Count == 0 ? new EmptyState(Ic.CheckCircle, "stock.run.none") : new Form(address, [.. fields]) { Id = FormId }],
            [],
            _offer.Rows.Count == 0
                ? [new LinkButton("/liste", "common.close", ButtonKind.Primary)]
                : [new LinkButton("/liste", "stock.run.skip", ButtonKind.Quiet) { IconName = Ic.X }, new Button("stock.run.put", ButtonKind.Primary) { FormId = FormId, IconName = Ic.Check }]));
    }
}

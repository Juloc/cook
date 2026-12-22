using System.Globalization;
using Base.Core;
using Base.Ui;
using Cook.Stock;

namespace Cook.Shopping;

/// <summary>
/// The shopping list: one line to write a thing down with a plus beside it, the list to choose when there is more than one, and the rows. Opening it puts the cursor nowhere (a phone's keyboard would
/// cover the list); after something was added it returns to the field. "Shopping done" is in the page's actions while the cart holds something. A tick posts and swaps the rows;
/// a change of another person arrives by the live region, which replaces the rows only, so what is being typed stays.
/// </summary>
[Page("/liste", "list.read", MaxBody = 65536)]
[Budget(Kb = 500, Trips = 4)]        // a shopping list is read whole in the shop (at most 150 rows), and each row carries its own tick form; the fourth trip reads what is low in stock
public sealed class ListPage(ReadList read, ReadLow low, AddLowToList addLow, AddToList add, Tick tick, Untick untick, FinishRun finish) : Page
{
    private ListView _view = new([], Guid.Empty, [], false);
    private bool _canWrite;
    private bool _added;
    private IReadOnlyList<LowItem> _low = [];

    /// <summary>The lines of a written or pasted text, one thing each.</summary>
    public static List<AddItem> Items(string text) =>
        text.Replace('\r', '\n').Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(t => new AddItem(t)).ToList();

    /// <summary>Where an add leads: the list again, with the cursor back in the field.</summary>
    public static string AfterAdd(Guid list) => Address(list) + "&neu=1";

    public static string Address(Guid list) => "/liste?list=" + list.ToString("D");

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("list.write");
        _added = c.Query("neu") == "1";
        var result = await c.Run(read, new ReadListInput(c.QueryGuid("list")));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _view = result.Value;
        if (!c.Allows("stock.read")) return;
        var short_ = await c.Run(low, new LowInput(NotOnList: true));
        if (!short_.Ok) { c.Fail(short_.Error!); return; }
        _low = short_.Value;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var list = c.QueryGuid("list");
        var here = list is { } l ? Address(l) : "/liste";
        switch (form.Get("do"))
        {
            case "add":
            {
                var added = await c.Run(add, new AddInput(Items(form.Get("text")), list));
                return added.Ok ? PageResult.Redirect(AfterAdd(added.Value.ListId)) : PageResult.From(added.Error!);
            }
            case "low":
            {
                if (!Guid.TryParse(form.Get("id"), out var thing)) return PageResult.From(Error.Invalid("invalid", "Not a thing."));
                var put = await c.Run(addLow, new AddLowInput(thing, list));
                return put.Ok ? PageResult.Redirect(here) : PageResult.From(put.Error!);
            }
            case "tick":
            {
                if (!Guid.TryParse(form.Get("id"), out var id) || !long.TryParse(form.Get("version"), NumberStyles.None, CultureInfo.InvariantCulture, out var version))
                    return PageResult.From(Error.Invalid("invalid", "Not a tick."));
                var input = new TickInput(id, version);
                var ticked = await c.Run(form.Get(TickButton.Field) == "false" ? untick : (Base.Service.Service<TickInput, TickResult>)tick, input);
                if (!ticked.Ok) return PageResult.From(ticked.Error!);
                var row = here + "#e-" + id.ToString("N");
                return ticked.Value.Result == TickResult.Outdated ? PageResult.Redirect(row, "hint.list_outdated") : PageResult.Redirect(row);
            }
            case "finish":
            {
                var done = await c.Run(finish, new FinishInput(list));
                if (!done.Ok) return done.Error!.Code == "cart.empty" ? PageResult.Redirect(here, "hint.list_cart_empty") : PageResult.From(done.Error!);
                // what was bought is offered to the stock in one dialog; "skip" there leaves everything as it is
                var next = done.Value.ToStock > 0 && c.Allows("stock.write") ? $"/liste/fertig/{done.Value.RunId:D}" : here;
                return PageResult.Redirect(next, "hint.list_finished", [("n", done.Value.Cleared)], new HintAction($"/liste/fertig/{done.Value.RunId:D}/zurueck", "common.undo", Post: true));
            }
            default:
                return PageResult.From(Error.Invalid("invalid", "This page takes no such form."));
        }
    }

    public override void Define(PageBody page)
    {
        page.Title("list.title");
        var address = Address(_view.ListId);
        if (_view.Lists.Count > 1)
            page.Add(new Chips("list.choose", [.. _view.Lists.Select(l => new Chip(Address(l.Id), null, l.Id == _view.ListId, Text: l.Name))]));
        if (_canWrite)
        {
            var field = new FormControl("text", "list.write_down", Form, maxLength: 4000).LabelHidden("list.write_down.hint").Hints("off");
            if (_added) field.Autofocus();
            page.Add(new Form(address, new HiddenField("do", "add"), field, new Button("list.add", ButtonKind.Primary) { IconName = Ic.Plus, IconOnly = true }) { Id = "add", Layout = "line" });
        }
        page.Add(new SwapPart("shop-list", new LiveRegion("list", "/liste/teil?list=" + _view.ListId.ToString("D"), "/api/live/list", new ListBody(_low, _view, _canWrite, address))));
        if (!_canWrite) return;

        List<IComponent> actions = [];
        // always there: only the list itself is live, so a button that comes with the first tick would show after a reload only
        page.Add(new Form(address, new HiddenField("do", "finish")) { Id = "finish", Layout = "" });
        actions.Add(new Button("list.finish", ButtonKind.Primary) { FormId = "finish", IconName = Ic.Check });
        actions.Add(new LinkButton("/liste/mehrere?list=" + _view.ListId.ToString("D"), "list.many", ButtonKind.Quiet) { IconName = Ic.List, InMenu = true, Dialog = true });
        actions.Add(new LinkButton("/settings/lists", "lists.manage", ButtonKind.Quiet) { IconName = Ic.Sliders, InMenu = true });
        page.Add(new ActionBar(null, null, [.. actions]));
    }
}

/// <summary>Several things at once: a field of many lines, one thing each (the line on the page takes one, its Enter adds).</summary>
[Page("/liste/mehrere", "list.write", MaxBody = 65536)]
public sealed class ListManyPage(AddToList add) : Page
{
    private Guid? _list;

    public override ValueTask Load(PageContext c)
    {
        _list = c.QueryGuid("list");
        return ValueTask.CompletedTask;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var added = await c.Run(add, new AddInput(ListPage.Items(form.Get("text")), c.QueryGuid("list")));
        return added.Ok ? PageResult.Redirect(ListPage.AfterAdd(added.Value.ListId)) : PageResult.From(added.Error!);
    }

    public override void Define(PageBody page)
    {
        var close = _list is { } l ? ListPage.Address(l) : "/liste";
        var action = _list is { } id ? "/liste/mehrere?list=" + id.ToString("D") : "/liste/mehrere";
        page.Title("list.many").AddDialog(new FormDialog<string>("list.many", action, close, "", _ =>
            [new FormControl("text", "list.write_down", Form, ControlKind.Multiline, maxLength: 4000).Hint("list.many.hint")])
        { SubmitKey = "list.add", SubmitIcon = Ic.Plus });
    }
}

/// <summary>The rows of one list alone, asked again by the live region when another person changed something.</summary>
[Part("/liste/teil", "list.read")]
public sealed class ListPart(ReadList read, ReadLow low) : Part
{
    private ListView _view = new([], Guid.Empty, [], false);
    private bool _canWrite;
    private IReadOnlyList<LowItem> _low = [];

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("list.write");
        var result = await c.Run(read, new ReadListInput(c.QueryGuid("list")));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _view = result.Value;
        if (!c.Allows("stock.read")) return;
        var short_ = await c.Run(low, new LowInput(NotOnList: true));
        if (!short_.Ok) { c.Fail(short_.Error!); return; }
        _low = short_.Value;
    }

    public override IComponent Define() => new ListBody(_low, _view, _canWrite, ListPage.Address(_view.ListId));
}

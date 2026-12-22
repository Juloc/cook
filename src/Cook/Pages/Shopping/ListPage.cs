using System.Globalization;
using Base.Core;
using Base.Ui;

namespace Cook.Shopping;

/// <summary>
/// The shopping list: the field to write things down on top (the cursor is in it), the list to choose when there is more than one, and the rows. A tick posts and swaps the rows;
/// a change of another person arrives by the live region, which replaces the rows only, so what is being typed stays.
/// </summary>
[Page("/liste", "list.read", MaxBody = 65536)]
[Budget(Kb = 500)]        // a shopping list is read whole in the shop (at most 150 rows), and each row carries its own tick form
public sealed class ListPage(ReadList read, AddToList add, Tick tick, Untick untick, FinishRun finish) : Page
{
    private ListView _view = new([], Guid.Empty, [], false);
    private bool _canWrite;

    public static string Address(Guid list) => "/liste?list=" + list.ToString("D");

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("list.write");
        var result = await c.Run(read, new ReadListInput(c.QueryGuid("list")));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _view = result.Value;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var list = c.QueryGuid("list");
        var here = list is { } l ? Address(l) : "/liste";
        switch (form.Get("do"))
        {
            case "add":
            {
                var lines = form.Get("text").Replace('\r', '\n').Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var added = await c.Run(add, new AddInput(lines.Select(t => new AddItem(t)).ToList(), list));
                return added.Ok ? PageResult.Redirect(Address(added.Value.ListId)) : PageResult.From(added.Error!);
            }
            case "tick":
            {
                if (!Guid.TryParse(form.Get("id"), out var id) || !long.TryParse(form.Get("version"), NumberStyles.None, CultureInfo.InvariantCulture, out var version))
                    return PageResult.From(Error.Invalid("invalid", "Not a tick."));
                var input = new TickInput(id, version);
                var ticked = await c.Run(form.Get(TickButton.Field) == "false" ? untick : (Base.Service.Service<TickInput, TickResult>)tick, input);
                if (!ticked.Ok) return PageResult.From(ticked.Error!);
                return ticked.Value.Result == TickResult.Outdated ? PageResult.Redirect(here, "hint.list_outdated") : PageResult.Redirect(here);
            }
            case "finish":
            {
                var done = await c.Run(finish, new FinishInput(list));
                if (!done.Ok) return done.Error!.Code == "cart.empty" ? PageResult.Redirect(here) : PageResult.From(done.Error!);
                return PageResult.Redirect(here, "hint.list_finished", [("n", done.Value.Cleared)], new HintAction($"/liste/fertig/{done.Value.RunId:D}/zurueck", "common.undo", Post: true));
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
            page.Add(new Form(address,
                new HiddenField("do", "add"),
                new FormControl("text", "list.write_down", Form, ControlKind.Multiline, maxLength: 4000).LabelHidden("list.write_down.hint").Autofocus(),
                new Button("list.add", ButtonKind.Primary) { IconName = Ic.Plus }) { Id = "add" });
        page.Add(new SwapPart("shop-list", new LiveRegion("list", "/liste/teil?list=" + _view.ListId.ToString("D"), "/api/live/list", new ShoppingRows(_view, _canWrite, address))));
    }
}

/// <summary>The rows of one list alone, asked again by the live region when another person changed something.</summary>
[Part("/liste/teil", "list.read")]
public sealed class ListPart(ReadList read) : Part
{
    private ListView _view = new([], Guid.Empty, [], false);
    private bool _canWrite;

    public override async ValueTask Load(PageContext c)
    {
        _canWrite = c.Allows("list.write");
        var result = await c.Run(read, new ReadListInput(c.QueryGuid("list")));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _view = result.Value;
    }

    public override IComponent Define() => new ShoppingRows(_view, _canWrite, ListPage.Address(_view.ListId));
}

using Base.Ui;
using Cook.Shopping;

namespace Cook.Stock;

[Page("/settings/places", "stock.write", MaxBody = 4096)]
[Budget(Kb = 300)]        // the whole order of up to 100 places, each row with its own up and down forms
public sealed class PlaceSettingsPage(ListPlaces read, MovePlace move) : Page
{
    private IReadOnlyList<NamedRow> _rows = [];

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, default);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _rows = result.Value;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(move, new MoveInput(c.QueryGuid("id") ?? Guid.Empty, form.Get("do") == "up"));
        return result.Ok ? PageResult.Redirect("/settings/places") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        page.Title("places.title").Back("/settings");
        page.Add(SettingsRows.Rows(_rows, "/settings/places"));
        page.Add(new ActionBar(null, null, new LinkButton("/settings/places/new", "places.new", ButtonKind.Primary) { IconName = Ic.Plus, Dialog = true }));
    }
}

[Page("/settings/places/new", "stock.write", MaxBody = 4096)]
public sealed class PlaceNewPage(AddPlace add) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(add, new NameInput(form.Get("name")));
        return result.Ok ? PageResult.Redirect("/settings/places", "hint.saved_list") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page) => page.Title("places.new").AddDialog(SettingsRows.NameDialog("places.new", "/settings/places/new", "/settings/places", Form, "", []));
}

[Page("/settings/places/{id:guid}", "stock.write", MaxBody = 4096)]
public sealed class PlaceEditPage(ListPlaces read, RenamePlace rename) : Page
{
    private NamedRow _row = new(Guid.Empty, "");

    public override async ValueTask Load(PageContext c)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var result = await c.Run(read, default);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        if (result.Value.FirstOrDefault(r => r.Id == id) is not { } row) { c.Fail(Base.Core.Error.NotFound()); return; }
        _row = row;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(rename, new NamedInput(c.RouteGuid("id") ?? Guid.Empty, form.Get("name")));
        return result.Ok ? PageResult.Redirect("/settings/places", "hint.saved_list") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        var address = "/settings/places/" + _row.Id.ToString("D");
        page.Title("places.edit").AddDialog(SettingsRows.NameDialog("places.edit", address, "/settings/places", Form, _row.Name,
            [new LinkButton(address + "/delete", "common.delete", ButtonKind.QuietDanger) { IconName = Ic.Trash, Dialog = true }]));
    }
}

/// <summary>Asks before a place goes: it cannot be taken back, but what lay there stays.</summary>
[Page("/settings/places/{id:guid}/delete", "stock.write", MaxBody = 4096)]
public sealed class PlaceDeletePage(DeletePlace delete) : Page
{
    private Guid _id;

    public override ValueTask Load(PageContext c)
    {
        _id = c.RouteGuid("id") ?? Guid.Empty;
        return ValueTask.CompletedTask;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(delete, c.RouteGuid("id") ?? Guid.Empty);
        return result.Ok ? PageResult.Redirect("/settings/places", "hint.place_removed") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page) =>
        page.Title("places.delete").AddDialog(new Confirm("places.delete", "places.delete.text", null, null, "common.delete", "/settings/places/" + _id.ToString("D") + "/delete", "/settings/places"));
}

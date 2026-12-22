using Base.Ui;

namespace Cook.Shopping;

[Page("/settings/aisles", "list.write", MaxBody = 4096)]
[Budget(Kb = 300)]        // the whole order of up to 100 aisles, each row with its own up and down forms
public sealed class AisleSettingsPage(ReadAisles read, MoveAisle move) : Page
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
        return result.Ok ? PageResult.Redirect("/settings/aisles") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        page.Title("aisles.title").Back("/settings").Layout("narrow stack");
        page.Add(SettingsRows.Table(_rows, "/settings/aisles", "aisles.title"));
        page.Add(new ActionBar(null, null, new LinkButton("/settings/aisles/new", "aisles.new", ButtonKind.Primary) { IconName = Ic.Plus, Dialog = true }));
    }
}

[Page("/settings/aisles/new", "list.write", MaxBody = 4096)]
public sealed class AisleNewPage(AddAisle add) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(add, new NameInput(form.Get("name")));
        return result.Ok ? PageResult.Redirect("/settings/aisles", "hint.saved_list") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page) => page.Title("aisles.new").AddDialog(SettingsRows.NameDialog("aisles.new", "/settings/aisles/new", "/settings/aisles", Form, "", []));
}

[Page("/settings/aisles/{id:guid}", "list.write", MaxBody = 4096)]
public sealed class AisleEditPage(ReadAisles read, RenameAisle rename) : Page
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
        return result.Ok ? PageResult.Redirect("/settings/aisles", "hint.saved_list") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        var address = "/settings/aisles/" + _row.Id.ToString("D");
        page.Title("aisles.edit").AddDialog(SettingsRows.NameDialog("aisles.edit", address, "/settings/aisles", Form, _row.Name,
            [new LinkButton(address + "/delete", "common.delete", ButtonKind.QuietDanger) { IconName = Ic.Trash, Dialog = true }]));
    }
}

/// <summary>Asks before an aisle goes: it cannot be taken back, but its things stay.</summary>
[Page("/settings/aisles/{id:guid}/delete", "list.write", MaxBody = 4096)]
public sealed class AisleDeletePage(DeleteAisle delete) : Page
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
        return result.Ok ? PageResult.Redirect("/settings/aisles", "hint.aisle_removed") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page) =>
        page.Title("aisles.delete").AddDialog(new Confirm("aisles.delete", "aisles.delete.text", null, null, "common.delete", "/settings/aisles/" + _id.ToString("D") + "/delete", "/settings/aisles"));
}

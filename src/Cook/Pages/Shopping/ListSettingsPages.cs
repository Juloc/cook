using Base.Ui;

namespace Cook.Shopping;

[Page("/settings/lists", "list.write", MaxBody = 4096)]
public sealed class ListSettingsPage(ListLists read, MoveList move) : Page
{
    private IReadOnlyList<NamedRow> _rows = [];

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, default);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _rows = result.Value.Select(l => new NamedRow(l.Id, l.Name)).ToList();
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(move, new MoveInput(c.QueryGuid("id") ?? Guid.Empty, form.Get("do") == "up"));
        return result.Ok ? PageResult.Redirect("/settings/lists") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        page.Title("lists.title").Back("/settings").Layout("narrow stack");
        page.Add(SettingsRows.Table(_rows, "/settings/lists", "lists.title"));
        page.Add(new ActionBar(null, null, new LinkButton("/settings/lists/new", "lists.new", ButtonKind.Primary) { IconName = Ic.Plus, Dialog = true }));
    }
}

[Page("/settings/lists/new", "list.write", MaxBody = 4096)]
public sealed class ListNewPage(AddList add) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(add, new NameInput(form.Get("name")));
        return result.Ok ? PageResult.Redirect("/settings/lists", "hint.saved_list") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page) => page.Title("lists.new").AddDialog(SettingsRows.NameDialog("lists.new", "/settings/lists/new", "/settings/lists", Form, "", []));
}

[Page("/settings/lists/{id:guid}", "list.write", MaxBody = 4096)]
public sealed class ListEditPage(ListLists read, RenameList rename, DeleteList delete) : Page
{
    private NamedRow _row = new(Guid.Empty, "");

    public override async ValueTask Load(PageContext c)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var result = await c.Run(read, default);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        if (result.Value.FirstOrDefault(r => r.Id == id) is not { } row) { c.Fail(Base.Core.Error.NotFound()); return; }
        _row = new NamedRow(row.Id, row.Name);
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        if (form.Get("do") == "delete")
        {
            var gone = await c.Run(delete, id);
            if (!gone.Ok) return gone.Error!.Code == "list.last" ? PageResult.Again(gone.Error) : PageResult.From(gone.Error);
            return PageResult.Redirect("/settings/lists", "hint.list_deleted", action: new HintAction($"/settings/lists/{id:D}/undo", "common.undo", Post: true), item: new HintItem("list", id));
        }
        var result = await c.Run(rename, new NamedInput(id, form.Get("name")));
        return result.Ok ? PageResult.Redirect("/settings/lists", "hint.saved_list") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        var address = "/settings/lists/" + _row.Id.ToString("D");
        page.Title("lists.edit").AddDialog(SettingsRows.NameDialog("lists.edit", address, "/settings/lists", Form, _row.Name,
            [new Button("common.delete", ButtonKind.QuietDanger) { FormId = "name-form", Name = "do", Value = "delete", NoValidate = true, IconName = Ic.Trash }]));
    }
}

[Page("/settings/lists/{id:guid}/undo", "list.write", PostOnly = true, MaxBody = 4096)]
public sealed class ListUndoPage(UndoDeleteList undo) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page) { }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(undo, c.RouteGuid("id") ?? Guid.Empty);
        return result.Ok ? PageResult.Redirect("/settings/lists", "hint.list_back") : PageResult.From(result.Error!);
    }
}

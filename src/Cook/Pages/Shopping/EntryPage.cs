using Base.Ui;

namespace Cook.Shopping;

/// <summary>The dialog of one entry: name, amount, note, aisle and whether it is food; "Delete" takes it off the list at once, with Undo.</summary>
[Page("/liste/eintrag/{id:guid}", "list.write", MaxBody = 8192)]
public sealed class EntryPage(ReadEntry read, UpdateEntry update, RemoveFromList remove) : Page
{
    private const string FormId = "entry-form";
    private EntryDetail _e = new(Guid.Empty, 0, Guid.Empty, "", "", "", null, true, []);

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, c.RouteGuid("id") ?? Guid.Empty);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _e = result.Value;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var back = Guid.TryParse(form.Get("list"), out var list) ? ListPage.Address(list) : "/liste";
        if (form.Get("do") == "delete")
        {
            var gone = await c.Run(remove, new RemoveInput([id]));
            return gone.Ok
                ? PageResult.Redirect(back, "hint.entry_deleted", action: new HintAction($"/liste/eintrag/{id:D}/zurueck", "common.undo", Post: true), item: new HintItem("entry", id))
                : PageResult.From(gone.Error!);
        }
        Guid? aisle = Guid.TryParse(form.Get("aisle"), out var a) ? a : null;
        _ = long.TryParse(form.Get("version"), out var version);
        var result = await c.Run(update, new EntryChange(id, version, form.Get("name"), form.Get("amount"), form.Get("note"), aisle, form.Get("edible") == "1"));
        if (result.Ok) return PageResult.Redirect(back, "hint.entry_changed");
        return result.Error!.Code == "entry.changed" ? PageResult.Again(result.Error) : PageResult.From(result.Error);
    }

    public override void Define(PageBody page)
    {
        var close = ListPage.Address(_e.ListId);
        var action = "/liste/eintrag/" + _e.Id.ToString("D");
        page.Title("list.entry").AddDialog(new FormDialog<EntryDetail>("list.entry", action, close, _e, e =>
        [
            new FormControl("name", "list.name", Form, maxLength: ListWrites.MaxName, start: e.Name).Required().Hints("off"),
            new FormControl("amount", "list.amount", Form, maxLength: Amounts.MaxLength, start: e.Amount).Hints("off"),
            new FormControl("note", "list.note", Form, maxLength: ListWrites.MaxNote, start: e.Note).Hints("off"),
            new FormSelect("aisle", "list.aisle", Form, [new Choice("", "list.other"), .. e.Aisles.Select(x => new Choice(x.Id.ToString("D"), "", Text: x.Name))], e.AisleId?.ToString("D") ?? ""),
            new FormCheck("edible", "list.edible", Form, e.Edible),
        ])
        {
            FormId = FormId,
            Hidden = [("version", _e.Version.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("list", _e.ListId.ToString("D"))],
            Start = [new Button("common.delete", ButtonKind.QuietDanger) { FormId = FormId, Name = "do", Value = "delete", NoValidate = true, IconName = Ic.Trash }],
        });
    }
}

[Page("/liste/eintrag/{id:guid}/zurueck", "list.write", PostOnly = true, MaxBody = 4096)]
public sealed class EntryUndoPage(UndoRemove undo) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page) { }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(undo, c.RouteGuid("id") ?? Guid.Empty);
        return result.Ok ? PageResult.Redirect("/liste", "hint.entry_restored") : PageResult.From(result.Error!);
    }
}

[Page("/liste/fertig/{run:guid}/zurueck", "list.write", PostOnly = true, MaxBody = 4096)]
public sealed class FinishUndoPage(UndoFinishRun undo) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page) { }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(undo, c.RouteGuid("run") ?? Guid.Empty);
        return result.Ok ? PageResult.Redirect("/liste", "hint.list_restored") : PageResult.From(result.Error!);
    }
}

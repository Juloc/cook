using Base.Ui;

namespace Cook.Shopping;

/// <summary>The table and dialogs the settings of aisles and of lists share: names in the household's order, up and down, rename, remove.</summary>
internal static class SettingsRows
{
    public static Table<NamedRow> Table(IReadOnlyList<NamedRow> rows, string address, string labelKey) =>
        new(rows,
            [new Column<NamedRow>("list.name", (ref Html h, NamedRow r) =>
            {
                h.Open(Tag.A); h.SetUrl(Attr.Href, address + "/", r.Id, ""); h.Text(r.Name); h.Close(Tag.A);
            })],
            "list.none")
        {
            LabelKey = labelKey,
            ShowActionsOnPhone = true,
            Actions = (ref Html h, NamedRow r) =>
            {
                var post = address + "?id=";
                RowAction.Post(ref h, post, r.Id, "", "sort.up", Ic.ArrowUp, RowKind.Quiet, "do", "up", address);
                RowAction.Post(ref h, post, r.Id, "", "sort.down", Ic.ArrowDown, RowKind.Quiet, "do", "down", address);
                RowAction.Link(ref h, address + "/", r.Id, "", "common.edit", Ic.Edit);
            },
        };

    public static DialogCard NameDialog(string titleKey, string action, string back, FormState state, string name, IComponent[] start) =>
        new(titleKey, back, [new Form(action, new FormControl("name", "list.name", state, maxLength: Names.MaxName, start: name).Required().Hints("off").Autofocus()) { Id = "name-form" }],
            start,
            [new LinkButton(back, "common.cancel", ButtonKind.Quiet) { IconName = Ic.X }, new Button("common.save", ButtonKind.Primary) { FormId = "name-form", IconName = Ic.Check }]);
}

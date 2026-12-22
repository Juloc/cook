using Base.Ui;

namespace Cook.Shopping;

/// <summary>The rows and dialogs the settings of aisles and of lists share: names in the household's order, up and down on every width, the name opens its dialog (rename, remove).</summary>
internal static class SettingsRows
{
    public static IComponent Rows(IReadOnlyList<NamedRow> rows, string address) =>
        rows.Count == 0 ? new EmptyState(Ic.List, "list.none")
            : new Card(null, new RowList(rows.Select(r => (IComponent)Row(r, address)).ToArray())) { Flush = true };

    private static ListRow Row(NamedRow r, string address)
    {
        var post = address + "?id=" + r.Id.ToString("D");
        return new ListRow(null, new NameLink(address + "/" + r.Id.ToString("D"), r.Name), null,
            new PostButton(post, "sort.up") { IconName = Ic.ArrowUp, IconOnly = true, Name = "do", Value = "up" },
            new PostButton(post, "sort.down") { IconName = Ic.ArrowDown, IconOnly = true, Name = "do", Value = "down" });
    }

    private sealed class NameLink(string href, string name) : IComponent
    {
        public void Write(ref Html h)
        {
            h.Open(Tag.A); h.Set(Attr.Href, href); h.Text(name); h.Close(Tag.A);
        }
    }

    public static DialogCard NameDialog(string titleKey, string action, string back, FormState state, string name, IComponent[] start) =>
        new(titleKey, back, [new Form(action, new FormControl("name", "list.name", state, maxLength: Names.MaxName, start: name).Required().Hints("off").Autofocus()) { Id = "name-form" }],
            start,
            [new LinkButton(back, "common.cancel", ButtonKind.Quiet) { IconName = Ic.X }, new Button("common.save", ButtonKind.Primary) { FormId = "name-form", IconName = Ic.Check }]);
}

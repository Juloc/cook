using Base.Core;
using Base.Service;

namespace Cook.Shopping;

/// <summary>Puts things on a list. A name without an amount is read as a written line ("3 Milch"); the same open thing is merged.</summary>
[Tool(Main = true)]
public sealed class AddToList : Service<AddInput, AddResult>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    internal static (List<ListLine> Lines, Validator Check) Clean(IReadOnlyList<AddItem>? items)
    {
        var v = new Validator();
        var lines = new List<ListLine>();
        if (items is null || items.Count == 0) { v.Fail("text", Validator.Required); return (lines, v); }
        if (items.Count > ListWrites.MaxItems) v.Fail("text", Validator.TooLong);
        foreach (var item in items.Take(ListWrites.MaxItems))
        {
            var amount = (item.Amount ?? "").Trim();
            var line = amount.Length == 0 ? ListLines.Parse(item.Name) : new ListLine((item.Name ?? "").Trim(), amount, "", "");
            var note = (item.Note ?? "").Trim();
            if (note.Length > 0) line = line with { Note = note };
            var name = v.Text("text", line.Name, ListWrites.MaxName);
            v.OptionalText("text", line.Amount, Amounts.MaxLength);
            v.OptionalText("text", line.Note, ListWrites.MaxNote);
            if (name.Length > 0) lines.Add(line with { Name = name });
        }
        return (lines, v);
    }

    protected override Error? Validate(AddInput input) => Clean(input.Items).Check.Error;

    protected override async ValueTask<Result<AddResult>> Run(Call<AddInput> c)
    {
        if (await ListWrites.ListAsync(c.Tx, c.In.ListId, c.Ct) is not { } list) return Error.NotFound();
        if (c.In.RecipeId is { } recipe && !await ListWrites.MaySeeRecipeAsync(c.Tx, c.UserId, recipe, c.Ct)) return Error.NotFound();
        return await ListWrites.AddAsync(c.Tx, c.UserId, list, Clean(c.In.Items).Lines, c.In.RecipeId, c.Ct);
    }
}

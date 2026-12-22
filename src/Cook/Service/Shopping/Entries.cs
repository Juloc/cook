using Base.Core;
using Base.Service;

namespace Cook.Shopping;

/// <summary>One entry with the household's aisles, for its edit dialog.</summary>
[NoTool("read_list shows the entries")]
public sealed class ReadEntry : Service<Guid, EntryDetail>
{
    public override ServiceInfo Info => new(Op.Read, "list.read");

    protected override async ValueTask<Result<EntryDetail>> Run(Call<Guid> c)
    {
        var aisles = await c.Sql.QueryAsync("select id, name from aisles order by position, lower(name) limit 200", r => new NamedRow(r.GetGuid(0), r.GetString(1)), c.Ct);
        var rows = await c.Sql.QueryAsync("""
            select e.id, e.version, e.list_id, t.name, e.amount, e.note, t.aisle_id, t.edible
            from shopping_entries e join things t on t.id = e.thing_id join shopping_lists l on l.id = e.list_id and l.deleted_at is null
            where e.id = $1 and e.deleted_at is null
            """, r => new EntryDetail(r.GetGuid(0), r.GetInt64(1), r.GetGuid(2), r.GetString(3), r.GetString(4), r.GetString(5), r.IsDBNull(6) ? null : r.GetGuid(6), r.GetBoolean(7), aisles), c.Ct, c.In);
        return rows.Count == 1 ? rows[0] : Error.NotFound();
    }
}

/// <summary>
/// Changes an entry: its amount and note, and of its thing the aisle and whether it is food (they hold for the whole household). Another name points the entry at the thing of that name.
/// Changed by somebody else since the dialog was opened: a conflict, nothing is written.
/// </summary>
[NoTool("remove_from_list and add_to_list change the list for a model")]
public sealed class UpdateEntry : Service<EntryChange, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    private static (EntryChange Value, Validator Check) Clean(EntryChange i)
    {
        var v = new Validator();
        var name = v.Text("name", i.Name, ListWrites.MaxName);
        var amount = v.OptionalText("amount", i.Amount, Amounts.MaxLength);
        var note = v.OptionalText("note", i.Note, ListWrites.MaxNote);
        return (i with { Name = name, Amount = amount, Note = note }, v);
    }

    protected override Error? Validate(EntryChange input) => Clean(input).Check.Error;

    protected override async ValueTask<Result<None>> Run(Call<EntryChange> c)
    {
        var e = Clean(c.In).Value;
        var had = await c.Tx.QueryAsync("""
            select e.version, t.id, lower(t.name) = lower($2) from shopping_entries e join things t on t.id = e.thing_id
            where e.id = $1 and e.deleted_at is null for update of e
            """, r => (Version: r.GetInt64(0), Thing: r.GetGuid(1), Same: r.GetBoolean(2)), c.Ct, e.Id, e.Name);
        if (had.Count == 0) return Error.NotFound();
        if (had[0].Version != e.Version) return Error.Conflict("entry.changed", "The entry was changed by somebody else.");
        if (e.AisleId is { } aisle && (await c.Tx.QueryAsync("select 1 from aisles where id = $1", r => r.GetInt32(0), c.Ct, aisle)).Count == 0) return Error.NotFound();
        var thing = had[0].Same ? had[0].Thing : await ListWrites.ThingAsync(c.Tx, c.UserId, e.Name, "", c.Ct);
        await c.Tx.ExecAsync("update things set name = case when $2 then $3 else name end, aisle_id = $4, edible = $5, updated_at = now() where id = $1", c.Ct, thing, had[0].Same, e.Name, e.AisleId, e.Edible);
        await c.Tx.ExecAsync("update shopping_entries set thing_id = $2, amount = $3, note = $4 where id = $1", c.Ct, e.Id, thing, e.Amount, e.Note);
        return new None();
    }
}

/// <summary>Takes the not yet ticked things of one recipe off every list again (bin, 30 days). A private recipe of another person is not found.</summary>
[Tool]
public sealed class WithdrawSource(TimeProvider clock) : Service<WithdrawInput, int>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override async ValueTask<Result<int>> Run(Call<WithdrawInput> c)
    {
        var hidden = await c.Tx.QueryAsync("select 1 from recipes where id = $1 and owner is not null and owner <> $2", r => r.GetInt32(0), c.Ct, c.In.RecipeId, c.UserId);
        if (hidden.Count > 0) return Error.NotFound();
        return await c.Tx.ExecAsync("update shopping_entries set deleted_at = $2, run_id = null where source_kind = 'recipe' and source_id = $1 and ticked_at is null and deleted_at is null", c.Ct, c.In.RecipeId, clock.GetUtcNow());
    }
}

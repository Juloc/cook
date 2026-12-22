using System.Text.Json.Nodes;
using Base.Core;
using Base.Service;

namespace Cook.Shopping;

/// <summary>Takes entries off a list: they go to the bin for 30 days. Through the tool door each one can be put back on "what my AI did".</summary>
[Tool]
public sealed class RemoveFromList(TimeProvider clock) : Service<RemoveInput, int>
{
    public override ServiceInfo Info => new(Op.Write, "list.write") { Danger = Danger.Dangerous, Restore = typeof(RestoreEntry) };

    protected override Error? Validate(RemoveInput input) =>
        input.Ids is null || input.Ids.Count == 0 || input.Ids.Count > ListWrites.MaxItems ? Error.Invalid("invalid", "Give the entries to take off.") : null;

    protected override async ValueTask<Result<int>> Run(Call<RemoveInput> c)
    {
        var rows = await c.Tx.QueryAsync("""
            update shopping_entries e set deleted_at = $2, run_id = null from things t
            where t.id = e.thing_id and e.id = any($1) and e.deleted_at is null returning e.id, t.name
            """, r => (Id: r.GetGuid(0), Name: r.GetString(1)), c.Ct, c.In.Ids.ToArray(), clock.GetUtcNow());
        if (rows.Count == 0) return Error.NotFound();
        foreach (var row in rows) c.Archive("shopping_entry", row.Id.ToString("D"), new JsonObject { ["name"] = row.Name });
        return rows.Count;
    }
}

/// <summary>Puts one entry back out of the bin (the Undo of the toast), within 30 days.</summary>
[NoTool("the person's own Undo")]
public sealed class UndoRemove(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override async ValueTask<Result<None>> Run(Call<Guid> c) =>
        await c.Tx.ExecAsync("update shopping_entries set deleted_at = null where id = $1 and deleted_at is not null and deleted_at > $2", c.Ct, c.In, clock.GetUtcNow() - Base.Data.Bin.Keep) == 1 ? new None() : Error.NotFound();
}

/// <summary>The restore of "what my AI did" (TOOL-06).</summary>
[NoTool("an AI never restores for itself")]
public sealed class RestoreEntry : Service<AiArchived, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override async ValueTask<Result<None>> Run(Call<AiArchived> c) =>
        Guid.TryParse(c.In.Id, out var id) && await c.Tx.ExecAsync("update shopping_entries set deleted_at = null where id = $1 and deleted_at is not null", c.Ct, id) == 1 ? new None() : Error.NotFound();
}

using Base.Core;
using Base.Data;
using Base.Service;

namespace Cook.Shopping;

/// <summary>
/// Sets the state of an entry (never toggles). The version is the one the caller read: <c>done</c>; <c>already</c> when it is in that state (two ticks count once); <c>outdated</c> only when the entry
/// was ticked or unticked since that version (a newer untick is not undone by an old tick, nor a newer tick by a late untick), or is gone. A change of amount or note in between does not matter:
/// "in the cart" wins. The one door for every client, a later offline queue too.
/// </summary>
internal static class TickState
{
    public static async ValueTask<Result<TickResult>> SetAsync(SqlTx tx, TickInput input, bool ticked, Guid person, DateTimeOffset now, CancellationToken ct)
    {
        var done = await tx.QueryAsync("""
            update shopping_entries e set ticked_at = case when $3 then $4::timestamptz end, ticked_by = case when $3 then $5::uuid end
            where e.id = $1 and e.tick_version <= $2 and e.deleted_at is null and (e.ticked_at is not null) <> $3
              and exists (select 1 from shopping_lists l where l.id = e.list_id and l.deleted_at is null)
            returning e.version
            """, r => r.GetInt64(0), ct, input.Id, input.Version, ticked, now, person);
        if (done.Count == 1) return new TickResult(TickResult.Done, done[0]);
        var row = await tx.QueryAsync("""
            select e.version, e.ticked_at is not null, e.deleted_at is not null or l.deleted_at is not null
            from shopping_entries e join shopping_lists l on l.id = e.list_id where e.id = $1
            """, r => (Version: r.GetInt64(0), Ticked: r.GetBoolean(1), Gone: r.GetBoolean(2)), ct, input.Id);
        if (row.Count == 0) return Error.NotFound();
        return new TickResult(!row[0].Gone && row[0].Ticked == ticked ? TickResult.Already : TickResult.Outdated, row[0].Version);
    }
}

[Tool(Main = true)]
public sealed class Tick(TimeProvider clock) : Service<TickInput, TickResult>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override ValueTask<Result<TickResult>> Run(Call<TickInput> c) => TickState.SetAsync(c.Tx, c.In, true, c.UserId, clock.GetUtcNow(), c.Ct);
}

[Tool]
public sealed class Untick(TimeProvider clock) : Service<TickInput, TickResult>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override ValueTask<Result<TickResult>> Run(Call<TickInput> c) => TickState.SetAsync(c.Tx, c.In, false, c.UserId, clock.GetUtcNow(), c.Ct);
}

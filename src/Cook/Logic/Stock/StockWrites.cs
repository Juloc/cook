using Base.Core;
using Base.Data;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>Writes of the stock that take more than one statement; each takes the service's transaction. Every change of one thing's stock locks the thing first, so two people never take below zero.</summary>
internal static class StockWrites
{
    /// <summary>Locks the thing for the rest of the transaction. Null: no such thing.</summary>
    public static async ValueTask<string?> LockAsync(SqlTx tx, Guid thing, CancellationToken ct)
    {
        var rows = await tx.QueryAsync("select name from things where id = $1 for update", r => r.GetString(0), ct, thing);
        return rows.Count == 1 ? rows[0] : null;
    }

    /// <summary>The thing with this name, made when new (as for the shopping list); it is in the stock from now.</summary>
    public static async ValueTask<Guid> ThingAsync(SqlTx tx, Guid person, string name, string unit, CancellationToken ct)
    {
        var id = await ListWrites.ThingAsync(tx, person, name, unit, ct);
        await TrackAsync(tx, id, ct);
        return id;
    }

    public static Task TrackAsync(SqlTx tx, Guid thing, CancellationToken ct) =>
        tx.ExecAsync("update things set tracked = true, stock_deleted_at = null where id = $1 and (not tracked or stock_deleted_at is not null)", ct, thing).AsTask();

    /// <summary>The place a new lot of the thing goes to when none is said: where the last one went, else the usual place.</summary>
    public static async ValueTask<Guid?> ProposedPlaceAsync(SqlTx tx, Guid thing, CancellationToken ct) =>
        (await tx.QueryAsync("""
            select coalesce((select l.place_id from stock_lots l where l.thing_id = t.id order by l.created_at desc, l.id desc limit 1), t.place_id) from things t where t.id = $1
            """, r => r.IsDBNull(0) ? (Guid?)null : r.GetGuid(0), ct, thing)).FirstOrDefault();

    /// <summary>
    /// Puts one quantity into the stock of a locked thing. The same place, unit, date and state is one lot (an opened one is never added to). The first place a thing is put becomes its usual one.
    /// </summary>
    public static async ValueTask PutAsync(SqlTx tx, Guid person, Guid thing, decimal quantity, string unit, Guid? place, DateOnly? bestBefore, bool opened, bool frozen, DateOnly today, CancellationToken ct)
    {
        var same = opened ? 0 : await tx.ExecAsync("""
            update stock_lots set quantity = least(quantity + $2, $6)
            where id = (select id from stock_lots where thing_id = $1 and deleted_at is null and opened_on is null and lower(unit) = lower($3)
                        and place_id is not distinct from $4 and best_before is not distinct from $5 and (frozen_on is not null) = $7 order by created_at limit 1)
            """, ct, thing, quantity, unit, place, bestBefore, Quantity.Max, frozen);
        if (same == 0)
            await tx.ExecAsync("insert into stock_lots (id, thing_id, place_id, quantity, unit, best_before, opened_on, frozen_on, added_by) values ($1, $2, $3, $4, $5, $6, $7, $8, $9)", ct,
                Ids.New(), thing, place, quantity, unit, bestBefore, opened ? today : null, frozen ? today : null, person);
        if (place is not null) await tx.ExecAsync("update things set place_id = $2 where id = $1 and place_id is null", ct, thing, place);
    }

    /// <summary>
    /// Takes a quantity of one unit (from lots of any unit that converts to it) out of a locked thing: from the opened lots first, then the one that runs out first (frozen ones last). Never more than there is; a lot that reaches zero goes to the bin.
    /// Returns what was taken and what is left, in the unit asked.
    /// </summary>
    public static async ValueTask<(decimal Taken, decimal Left, string Unit)> UseAsync(SqlTx tx, Guid thing, decimal quantity, string unit, DateTimeOffset now, CancellationToken ct)
    {
        var lots = await tx.QueryAsync("""
            select id, quantity, unit from stock_lots where thing_id = $1 and deleted_at is null and unit_base(unit) = unit_base($2) and quantity > 0
            order by (opened_on is null), (frozen_on is not null), best_before nulls last, created_at, id
            for update
            """, r => (Id: r.GetGuid(0), Quantity: r.GetDecimal(1), Unit: r.GetString(2)), ct, thing, unit);
        var factor = Quantity.Factor(unit);
        var rest = quantity * factor;
        foreach (var lot in lots)
        {
            if (rest <= 0) break;
            var one = Quantity.Factor(lot.Unit);
            var take = Math.Min(rest, lot.Quantity * one);
            rest -= take;
            await tx.ExecAsync("update stock_lots set quantity = $2, deleted_at = case when $2 = 0 then $3::timestamptz end where id = $1", ct, lot.Id, lot.Quantity - take / one, now);
        }
        var taken = quantity - rest / factor;
        var left = lots.Sum(l => l.Quantity * Quantity.Factor(l.Unit)) / factor - taken;
        return (taken, left, lots.FirstOrDefault(l => string.Equals(l.Unit, unit, StringComparison.OrdinalIgnoreCase)).Unit ?? unit);
    }
}

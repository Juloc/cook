using System.Text.Json.Nodes;
using Base.Core;
using Base.Service;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>One lot with its thing and the places, for its edit dialog.</summary>
[NoTool("read_stock shows the lots")]
public sealed class ReadLot : Service<Guid, LotDetail>
{
    public override ServiceInfo Info => new(Op.Read, "stock.write");

    protected override async ValueTask<Result<LotDetail>> Run(Call<Guid> c)
    {
        var places = await c.Sql.QueryAsync("select id, name from places order by position, lower(name) limit 200", r => new NamedRow(r.GetGuid(0), r.GetString(1)), c.Ct);
        var rows = await c.Sql.QueryAsync("""
            select l.id, l.version, l.quantity, l.unit, l.place_id, l.best_before, l.opened_on, l.frozen_on, t.id, t.name
            from stock_lots l join things t on t.id = l.thing_id and t.tracked where l.id = $1 and l.deleted_at is null
            """, r => new LotDetail(new LotRow(r.GetGuid(0), r.GetInt64(1), r.GetDecimal(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetGuid(4), null,
                r.IsDBNull(5) ? null : r.GetFieldValue<DateOnly>(5), r.IsDBNull(6) ? null : r.GetFieldValue<DateOnly>(6), r.IsDBNull(7) ? null : r.GetFieldValue<DateOnly>(7)),
                r.GetGuid(8), r.GetString(9), places), c.Ct, c.In);
        return rows.Count == 1 ? rows[0] : Error.NotFound();
    }
}

/// <summary>Corrects a lot. A quantity of zero removes it. Changed by somebody else since the dialog was opened: a conflict, nothing is written.</summary>
[NoTool("use_from_stock and put_in_stock change the stock for a model")]
public sealed class UpdateLot(Zones zones, TimeProvider clock) : Service<LotChange, None>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override Error? Validate(LotChange input)
    {
        var v = new Validator();
        if (!Quantity.TryParse(input.Amount, out _, out _)) v.Fail("amount", Validator.NotValid);
        return v.Error;
    }

    protected override async ValueTask<Result<None>> Run(Call<LotChange> c)
    {
        _ = Quantity.TryParse(c.In.Amount, out var number, out var unit);
        var had = await c.Tx.QueryAsync("select version from stock_lots where id = $1 and deleted_at is null for update", r => r.GetInt64(0), c.Ct, c.In.Id);
        if (had.Count == 0) return Error.NotFound();
        if (had[0] != c.In.Version) return Error.Conflict("lot.changed", "The lot was changed by somebody else.");
        if (c.In.PlaceId is { } place && (await c.Tx.QueryAsync("select 1 from places where id = $1", r => r.GetInt32(0), c.Ct, place)).Count == 0) return Error.NotFound();
        var today = Today.Of(c.Caller, zones, clock);
        await c.Tx.ExecAsync("""
            update stock_lots set quantity = $2, unit = $3, place_id = $4, best_before = $5,
              opened_on = case when $6 then coalesce(opened_on, $8) end, frozen_on = case when $7 then coalesce(frozen_on, $8) end,
              deleted_at = case when $2 = 0 then $9::timestamptz end
            where id = $1
            """, c.Ct, c.In.Id, number, unit, c.In.PlaceId, c.In.BestBefore, c.In.Opened, c.In.Frozen, today, clock.GetUtcNow());
        return new None();
    }
}

/// <summary>Removes a lot from the stock: it goes to the bin for 30 days.</summary>
[Tool]
public sealed class TakeFromStock(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write") { Danger = Danger.Dangerous, Restore = typeof(RestoreLot) };

    protected override async ValueTask<Result<None>> Run(Call<Guid> c)
    {
        var rows = await c.Tx.QueryAsync("""
            update stock_lots l set deleted_at = $2 from things t where t.id = l.thing_id and l.id = $1 and l.deleted_at is null returning t.name
            """, r => r.GetString(0), c.Ct, c.In, clock.GetUtcNow());
        if (rows.Count == 0) return Error.NotFound();
        c.Archive("stock_lot", c.In.ToString("D"), new JsonObject { ["name"] = rows[0] });
        return new None();
    }
}

internal static class LotBin
{
    /// <summary>Takes a lot out of the bin (within 30 days); its thing is in the stock again.</summary>
    public static async ValueTask<Result<None>> RestoreAsync(Base.Data.SqlTx tx, Guid id, DateTimeOffset now, CancellationToken ct)
    {
        var thing = await tx.QueryAsync("update stock_lots set deleted_at = null where id = $1 and deleted_at is not null and deleted_at > $2 and quantity > 0 returning thing_id",
            r => r.GetGuid(0), ct, id, now - Base.Data.Bin.Keep);
        if (thing.Count == 0) return Error.NotFound();
        await StockWrites.TrackAsync(tx, thing[0], ct);
        return new None();
    }
}

[NoTool("the person's own Undo")]
public sealed class UndoTakeLot(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override ValueTask<Result<None>> Run(Call<Guid> c) => LotBin.RestoreAsync(c.Tx, c.In, clock.GetUtcNow(), c.Ct);
}

/// <summary>The restore of "what my AI did" (TOOL-06).</summary>
[NoTool("an AI never restores for itself")]
public sealed class RestoreLot(TimeProvider clock) : Service<AiArchived, None>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override ValueTask<Result<None>> Run(Call<AiArchived> c) =>
        Guid.TryParse(c.In.Id, out var id) ? LotBin.RestoreAsync(c.Tx, id, clock.GetUtcNow(), c.Ct) : ValueTask.FromResult<Result<None>>(Error.NotFound());
}

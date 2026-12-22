using Base.Core;
using Base.Service;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>Puts a thing that is below its minimum on a list, with the missing quantity. Nothing happens when it is on a list already or not below any more.</summary>
[NoTool("read_low and add_to_list do it for a model")]
public sealed class AddLowToList : Service<AddLowInput, AddResult>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override async ValueTask<Result<AddResult>> Run(Call<AddLowInput> c)
    {
        if (await ListWrites.ListAsync(c.Tx, c.In.ListId, c.Ct) is not { } list) return Error.NotFound();
        if (await StockWrites.LockAsync(c.Tx, c.In.ThingId, c.Ct) is not { } name) return Error.NotFound();
        var low = await c.Tx.QueryAsync("""
            select t.min_quantity - coalesce(s.have, 0), t.min_unit from things t
            cross join lateral (select trim_scale(sum(l.quantity * unit_factor(l.unit)) filter (where unit_base(l.unit) = unit_base(t.min_unit)) / unit_factor(t.min_unit)) as have, coalesce(sum(l.quantity), 0) as total
                                from stock_lots l where l.thing_id = t.id and l.deleted_at is null) s
            where t.id = $1 and t.tracked and coalesce(s.have, 0) < t.min_quantity and (s.have is not null or s.total = 0)
              and not exists (select 1 from shopping_entries e join shopping_lists sl on sl.id = e.list_id and sl.deleted_at is null where e.thing_id = t.id and e.deleted_at is null)
            """, r => (Missing: r.GetDecimal(0), Unit: r.GetString(1)), c.Ct, c.In.ThingId);
        if (low.Count == 0) return new AddResult(0, 0, list);
        return await ListWrites.AddAsync(c.Tx, c.UserId, list, [new ListLine(name, Quantity.Text(Quantity.Up(low[0].Missing), low[0].Unit), low[0].Unit, "")], null, c.Ct);
    }
}

/// <summary>What a finished shopping run bought and has not gone into the stock yet, each with the place of last time.</summary>
[NoTool("put_in_stock adds to the stock for a model")]
public sealed class ReadRunOffer : Service<Guid, RunOffer>
{
    public const int MaxRows = 100;

    public override ServiceInfo Info => new(Op.Read, "stock.write");

    protected override async ValueTask<Result<RunOffer>> Run(Call<Guid> c)
    {
        var places = await c.Sql.QueryAsync("select id, name from places order by position, lower(name) limit 200", r => new NamedRow(r.GetGuid(0), r.GetString(1)), c.Ct);
        var rows = await c.Sql.QueryAsync("""
            select e.id, t.name, e.amount,
              coalesce((select l.place_id from stock_lots l where l.thing_id = t.id order by l.created_at desc, l.id desc limit 1), t.place_id)
            from shopping_entries e join things t on t.id = e.thing_id
            where e.run_id = $1 and e.deleted_at is not null and e.stocked_at is null
            order by lower(t.name), e.id limit $2
            """, r => new OfferRow(r.GetGuid(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetGuid(3)), c.Ct, c.In, MaxRows);
        return new RunOffer(rows, places);
    }
}

/// <summary>Puts the chosen things of a finished run into the stock. Each bought entry goes in once.</summary>
[NoTool("put_in_stock adds to the stock for a model")]
public sealed class StockRun(Zones zones, TimeProvider clock) : Service<RunInput, int>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override Error? Validate(RunInput input)
    {
        var v = new Validator();
        if (input.Items is null || input.Items.Count > ReadRunOffer.MaxRows) return Error.Invalid("invalid", "Too many things.");
        for (var i = 0; i < input.Items.Count; i++)
            if (!string.IsNullOrWhiteSpace(input.Items[i].Amount) && Quantity.ParseAll(input.Items[i].Amount) is not { Count: <= PutInStock.MaxParts }) v.Fail("amount" + input.Items[i].Row, Validator.NotValid);
        return v.Error;
    }

    protected override async ValueTask<Result<int>> Run(Call<RunInput> c)
    {
        var chosen = c.In.Items.DistinctBy(i => i.EntryId).ToDictionary(i => i.EntryId);
        var rows = await c.Tx.QueryAsync("""
            select id, thing_id from shopping_entries where run_id = $1 and id = any($2) and deleted_at is not null and stocked_at is null order by thing_id, id for update
            """, r => (Entry: r.GetGuid(0), Thing: r.GetGuid(1)), c.Ct, c.In.RunId, chosen.Keys.ToArray());
        var today = Today.Of(c.Caller, zones, clock);
        foreach (var row in rows)
        {
            var item = chosen[row.Entry];
            if (await StockWrites.LockAsync(c.Tx, row.Thing, c.Ct) is null) continue;
            await StockWrites.TrackAsync(c.Tx, row.Thing, c.Ct);
            var place = item.PlaceId is { } p && p != Guid.Empty ? p : (Guid?)null;
            if (place is { } asked && (await c.Tx.QueryAsync("select 1 from places where id = $1", r => r.GetInt32(0), c.Ct, asked)).Count == 0) return Error.NotFound();
            foreach (var (number, unit) in Quantity.ParseAll(item.Amount) ?? [(1m, "")])
                await StockWrites.PutAsync(c.Tx, c.UserId, row.Thing, number, unit, place, item.BestBefore, false, false, today, c.Ct);
            await c.Tx.ExecAsync("update shopping_entries set stocked_at = $2 where id = $1", c.Ct, row.Entry, clock.GetUtcNow());
        }
        return rows.Count;
    }
}

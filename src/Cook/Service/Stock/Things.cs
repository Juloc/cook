using Base.Core;
using Base.Service;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>Sets or clears the least quantity of a thing. Below it the app offers it for the shopping list; nothing is put there by itself.</summary>
[Tool]
public sealed class SetMinimum : Service<MinimumInput, Guid>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override Error? Validate(MinimumInput input)
    {
        var v = new Validator();
        if (input.ThingId is null) v.Text("name", input.Name, ListWrites.MaxName);
        if (!string.IsNullOrWhiteSpace(input.Amount) && (!Quantity.TryParse(input.Amount, out var n, out _) || n <= 0)) v.Fail("amount", Validator.NotValid);
        return v.Error;
    }

    protected override async ValueTask<Result<Guid>> Run(Call<MinimumInput> c)
    {
        var has = Quantity.TryParse(c.In.Amount, out var number, out var unit);
        var thing = c.In.ThingId ?? await ListWrites.ThingAsync(c.Tx, c.UserId, c.In.Name!.Trim(), unit, c.Ct);
        if (await StockWrites.LockAsync(c.Tx, thing, c.Ct) is null) return Error.NotFound();
        if (has) await StockWrites.TrackAsync(c.Tx, thing, c.Ct);
        await c.Tx.ExecAsync("update things set min_quantity = $2, min_unit = $3, updated_at = now() where id = $1", c.Ct, thing, has ? number : null, has ? unit : "");
        return thing;
    }
}

/// <summary>Changes a thing of the stock: name, usual place, least quantity, aisle and whether it is food. They hold for the whole household, on the lists too.</summary>
[NoTool("set_minimum changes the minimum for a model")]
public sealed class UpdateThing : Service<ThingChange, None>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override Error? Validate(ThingChange input)
    {
        var v = new Validator();
        v.Text("name", input.Name, ListWrites.MaxName);
        if (!string.IsNullOrWhiteSpace(input.Minimum) && (!Quantity.TryParse(input.Minimum, out var n, out _) || n <= 0)) v.Fail("minimum", Validator.NotValid);
        return v.Error;
    }

    protected override async ValueTask<Result<None>> Run(Call<ThingChange> c)
    {
        var t = c.In;
        var name = t.Name.Trim();
        var has = Quantity.TryParse(t.Minimum, out var number, out var unit);
        if (await StockWrites.LockAsync(c.Tx, t.Id, c.Ct) is null) return Error.NotFound();
        if ((await c.Tx.QueryAsync("select 1 from things where id <> $1 and lower(name) = lower($2)", r => r.GetInt32(0), c.Ct, t.Id, name)).Count > 0) return Names.Taken;
        if (t.PlaceId is { } place && (await c.Tx.QueryAsync("select 1 from places where id = $1", r => r.GetInt32(0), c.Ct, place)).Count == 0) return Error.NotFound();
        if (t.AisleId is { } aisle && (await c.Tx.QueryAsync("select 1 from aisles where id = $1", r => r.GetInt32(0), c.Ct, aisle)).Count == 0) return Error.NotFound();
        await c.Tx.ExecAsync("update things set name = $2, place_id = $3, min_quantity = $4, min_unit = $5, aisle_id = $6, edible = $7, updated_at = now() where id = $1 and tracked", c.Ct,
            t.Id, name, t.PlaceId, has ? number : null, has ? unit : "", t.AisleId, t.Edible);
        return new None();
    }
}

/// <summary>Takes a thing out of the stock with all its lots (bin, 30 days). Entries of the shopping lists stay.</summary>
[NoTool("the person's own step; take_from_stock removes a lot for a model")]
public sealed class DeleteStockThing(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override async ValueTask<Result<None>> Run(Call<Guid> c)
    {
        var now = clock.GetUtcNow();
        if (await c.Tx.ExecAsync("update things set tracked = false, stock_deleted_at = $2 where id = $1 and tracked", c.Ct, c.In, now) != 1) return Error.NotFound();
        await c.Tx.ExecAsync("update stock_lots set deleted_at = $2 where thing_id = $1 and deleted_at is null", c.Ct, c.In, now);
        return new None();
    }
}

[NoTool("the person's own Undo")]
public sealed class UndoDeleteStockThing(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override async ValueTask<Result<None>> Run(Call<Guid> c)
    {
        if (await StockWrites.LockAsync(c.Tx, c.In, c.Ct) is null) return Error.NotFound();
        // the lots that went with the thing carry the same time as the thing
        await c.Tx.ExecAsync("update stock_lots l set deleted_at = null from things t where t.id = $1 and l.thing_id = t.id and l.deleted_at = t.stock_deleted_at and l.quantity > 0", c.Ct, c.In);
        return await c.Tx.ExecAsync("update things set tracked = true, stock_deleted_at = null where id = $1 and stock_deleted_at > $2", c.Ct, c.In, clock.GetUtcNow() - Base.Data.Bin.Keep) == 1
            ? new None() : Error.NotFound();
    }
}

/// <summary>The name of a thing for the toast of a delete (decision 571).</summary>
[NoTool("the name in a toast after the person's own step")]
public sealed class ReadThingName : Service<(string Kind, Guid Id), string>
{
    public override ServiceInfo Info => new(Op.Read, "stock.read");

    protected override async ValueTask<Result<string>> Run(Call<(string Kind, Guid Id)> c)
    {
        var sql = c.In.Kind == "lot" ? "select t.name from stock_lots l join things t on t.id = l.thing_id where l.id = $1" : "select name from things where id = $1";
        var rows = await c.Sql.QueryAsync(sql, r => r.GetString(0), c.Ct, c.In.Id);
        return rows.Count == 1 ? rows[0] : Error.NotFound();
    }
}

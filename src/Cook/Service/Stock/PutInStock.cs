using Base.Core;
using Base.Service;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>Adds a quantity of a thing to the stock. A new name makes the thing.</summary>
[Tool(Main = true)]
public sealed class PutInStock(Zones zones, TimeProvider clock) : Service<PutInput, PutResult>
{
    public const int MaxParts = 5;

    public override ServiceInfo Info => new(Op.Write, "stock.write");

    private static (List<(decimal Number, string Unit)> Parts, string Name, Validator Check) Clean(PutInput i)
    {
        var v = new Validator();
        var name = i.ThingId is null ? v.Text("name", i.Name, ListWrites.MaxName) : "";
        var parts = string.IsNullOrWhiteSpace(i.Amount) ? new List<(decimal, string)> { (1m, "") } : Quantity.ParseAll(i.Amount);
        if (parts is null || parts.Count > MaxParts) v.Fail("amount", Validator.NotValid);
        return (parts ?? [], name, v);
    }

    protected override Error? Validate(PutInput input) => Clean(input).Check.Error;

    protected override async ValueTask<Result<PutResult>> Run(Call<PutInput> c)
    {
        var (parts, name, _) = Clean(c.In);
        var thing = c.In.ThingId ?? await StockWrites.ThingAsync(c.Tx, c.UserId, name, parts[0].Unit, c.Ct);
        if (await StockWrites.LockAsync(c.Tx, thing, c.Ct) is not { } real) return Error.NotFound();
        await StockWrites.TrackAsync(c.Tx, thing, c.Ct);
        var place = c.In.PlaceId switch
        {
            null => await StockWrites.ProposedPlaceAsync(c.Tx, thing, c.Ct),
            { } p when p == Guid.Empty => null,
            { } p => p,
        };
        if (place is { } asked && (await c.Tx.QueryAsync("select 1 from places where id = $1", r => r.GetInt32(0), c.Ct, asked)).Count == 0) return Error.NotFound();
        var today = Today.Of(c.Caller, zones, clock);
        foreach (var (number, unit) in parts)
            await StockWrites.PutAsync(c.Tx, c.UserId, thing, number, unit, place, c.In.BestBefore, c.In.Opened, c.In.Frozen, today, c.Ct);
        return new PutResult(thing, real, parts.Count);
    }
}

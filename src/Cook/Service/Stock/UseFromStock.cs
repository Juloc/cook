using Base.Core;
using Base.Service;

namespace Cook.Stock;

/// <summary>Takes a quantity out of the stock (used up or thrown away): from the opened lot first, then the one that runs out first. Never below zero; the answer says how much was taken.</summary>
[Tool(Main = true)]
public sealed class UseFromStock(TimeProvider clock) : Service<UseInput, UseResult>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override Error? Validate(UseInput input)
    {
        var v = new Validator();
        if (!Quantity.TryParse(input.Amount, out var n, out _) || n <= 0) v.Fail("amount", Validator.NotValid);
        return v.Error;
    }

    protected override async ValueTask<Result<UseResult>> Run(Call<UseInput> c)
    {
        _ = Quantity.TryParse(c.In.Amount, out var asked, out var unit);
        if (await StockWrites.LockAsync(c.Tx, c.In.ThingId, c.Ct) is not { } name) return Error.NotFound();
        var (taken, left, stored) = await StockWrites.UseAsync(c.Tx, c.In.ThingId, asked, unit, clock.GetUtcNow(), c.Ct);
        return new UseResult(c.In.ThingId, name, asked, taken, left, stored);
    }
}

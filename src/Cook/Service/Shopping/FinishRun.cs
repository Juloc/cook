using Base.Core;
using Base.Service;

namespace Cook.Shopping;

/// <summary>Ends a shopping run: the ticked entries of a list leave the cart (bin, 30 days). The answer names the run, for the undo.</summary>
[Tool]
public sealed class FinishRun(TimeProvider clock) : Service<FinishInput, FinishResult>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override async ValueTask<Result<FinishResult>> Run(Call<FinishInput> c)
    {
        if (await ListWrites.ListAsync(c.Tx, c.In.ListId, c.Ct) is not { } list) return Error.NotFound();
        var run = Ids.New();
        var cleared = await c.Tx.QueryAsync("update shopping_entries set deleted_at = $2, run_id = $3 where list_id = $1 and ticked_at is not null and deleted_at is null returning stocked_at is null",
            r => r.GetBoolean(0), c.Ct, list, clock.GetUtcNow(), run);
        return cleared.Count == 0 ? Error.Conflict("cart.empty", "Nothing is in the cart.") : new FinishResult(cleared.Count, run, cleared.Count(open => open));
    }
}

[NoTool("the person's own Undo")]
public sealed class UndoFinishRun(TimeProvider clock) : Service<Guid, int>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override async ValueTask<Result<int>> Run(Call<Guid> c)
    {
        var n = await c.Tx.ExecAsync("update shopping_entries set deleted_at = null, run_id = null where run_id = $1 and deleted_at is not null and deleted_at > $2", c.Ct, c.In, clock.GetUtcNow() - Base.Data.Bin.Keep);
        return n == 0 ? Error.NotFound() : n;
    }
}

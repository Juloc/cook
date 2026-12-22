using Base.Core;
using Base.Service;

namespace Cook.Recipes;

/// <summary>Takes a recipe out of the bin (the Undo of the toast): only one the caller may see, only within 30 days.</summary>
[NoTool("the person's own Undo")]
public sealed class UndoDeleteRecipe(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "recipes.write");

    protected override async ValueTask<Result<None>> Run(Call<Guid> c) =>
        await c.Tx.ExecAsync("update recipes set deleted_at = null where id = $1 and deleted_at is not null and deleted_at > $3 and (owner is null or owner = $2)", c.Ct, c.In, c.UserId, clock.GetUtcNow() - Base.Data.Bin.Keep) == 1 ? new None() : Error.NotFound();
}

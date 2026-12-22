using Base.Core;
using Base.Service;

namespace Cook.Recipes;

/// <summary>Moves a recipe the caller may see to the bin (decision 484): a step that can be undone needs no question; it stays 30 days. Another person's private recipe is 404.</summary>
[NoTool("moving to the bin is the person's own step")]
public sealed class DeleteRecipe(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "recipes.write");

    protected override async ValueTask<Result<None>> Run(Call<Guid> c) =>
        await c.Tx.ExecAsync("update recipes set deleted_at = $3 where id = $1 and deleted_at is null and (owner is null or owner = $2)", c.Ct, c.In, c.UserId, clock.GetUtcNow()) == 1 ? new None() : Error.NotFound();
}

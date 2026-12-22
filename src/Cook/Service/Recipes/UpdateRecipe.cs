using Base.Core;
using Base.Service;

namespace Cook.Recipes;

/// <summary>Changes a recipe the caller may see (the household's, or their own private one); another person's private recipe is not found, as if it did not exist (DATA-03).</summary>
[NoTool("the tool door for recipes comes in a later slice")]
public sealed class UpdateRecipe : Service<RecipeChange, None>
{
    public override ServiceInfo Info => new(Op.Write, "recipes.write");

    protected override Error? Validate(RecipeChange input) => RecipeInput.Clean(input.Form).Check.Error;

    protected override async ValueTask<Result<None>> Run(Call<RecipeChange> c)
    {
        var (r, _) = RecipeInput.Clean(c.In.Form);
        var changed = await c.Tx.ExecAsync("update recipes set name = $3, description = $4, servings = $5, prep_min = $6, cook_min = $7, total_min = $8, source_url = $9, rating = $10, favourite = $11, updated_at = now(), version = version + 1 where id = $1 and deleted_at is null and (owner is null or owner = $2)", c.Ct,
            c.In.Id, c.UserId, r.Name, r.Description, r.Servings, r.PrepMin, r.CookMin, r.PrepMin + r.CookMin, r.SourceUrl, r.Rating, r.Favourite);
        if (changed != 1) return Error.NotFound();
        await c.Tx.ExecAsync("delete from recipe_ingredients where recipe_id = $1", c.Ct, c.In.Id);
        await c.Tx.ExecAsync("delete from recipe_steps where recipe_id = $1", c.Ct, c.In.Id);
        await RecipeLines.WriteAsync(c.Tx, c.In.Id, r, c.Ct);
        return new None();
    }
}

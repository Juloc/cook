using Base.Core;
using Base.Service;

namespace Cook.Recipes;

/// <summary>Writes one recipe: the household's, or (Private) the caller's own. The input checks itself first (<see cref="RecipeInput"/>). One transaction.</summary>
[NoTool("the tool door for recipes comes in a later slice")]
public sealed class CreateRecipe : Service<RecipeForm, Guid>
{
    public override ServiceInfo Info => new(Op.Write, "recipes.write");

    protected override Error? Validate(RecipeForm input) => RecipeInput.Clean(input).Check.Error;

    protected override async ValueTask<Result<Guid>> Run(Call<RecipeForm> c)
    {
        var (r, _) = RecipeInput.Clean(c.In);
        var id = Ids.New();
        await c.Tx.ExecAsync("insert into recipes (id, name, description, servings, prep_min, cook_min, total_min, source_url, rating, favourite, owner, created_by) values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12)", c.Ct,
            id, r.Name, r.Description, r.Servings, r.PrepMin, r.CookMin, r.PrepMin + r.CookMin, r.SourceUrl, r.Rating, r.Favourite, r.Private ? c.UserId : null, c.UserId);
        await RecipeLines.WriteAsync(c.Tx, id, r, c.Ct);
        return id;
    }
}

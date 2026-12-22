using Base.Service;
using Cook.Week;

namespace Cook.Recipes;

/// <summary>The names of the recipes the caller sees, for the suggestions of the plan dialog (the household's and the own private ones).</summary>
[NoTool("list_recipes shows the recipes to a model")]
public sealed class ReadRecipeNames : Service<Guid?, List<RecipeName>>
{
    public const int Max = 500;

    public override ServiceInfo Info => new(Op.Read, "recipes.read");

    /// <summary>The asked one stands first, however late its name is.</summary>
    protected override async ValueTask<Base.Core.Result<List<RecipeName>>> Run(Call<Guid?> c) =>
        await c.Sql.QueryAsync("""
            select id, name from recipes where deleted_at is null and (owner is null or owner = $1)
            order by (id = $2) desc nulls last, lower(name), id limit $3
            """, r => new RecipeName(r.GetGuid(0), r.GetString(1)), c.Ct, c.UserId, c.In, Max);
}

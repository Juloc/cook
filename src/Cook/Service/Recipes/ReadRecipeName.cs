using Base.Core;
using Base.Service;

namespace Cook.Recipes;

/// <summary>The name of a recipe, live or in the bin, for the toast of a delete (decision 571). Only one the caller may see.</summary>
[NoTool("the name in a toast after the person's own step")]
public sealed class ReadRecipeName : Service<Guid, string>
{
    public override ServiceInfo Info => new(Op.Read, "recipes.read");

    protected override async ValueTask<Result<string>> Run(Call<Guid> c)
    {
        var rows = await c.Sql.QueryAsync("select name from recipes where id = $1 and (owner is null or owner = $2)", r => r.GetString(0), c.Ct, c.In, c.UserId);
        return rows.Count == 1 ? rows[0] : Error.NotFound();
    }
}

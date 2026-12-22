using Base.Core;
using Base.Service;

namespace Cook.Shopping;

/// <summary>Puts the chosen ingredients of a recipe the caller may see on a list, with the recipe as their source. Doing it again doubles nothing.</summary>
[NoTool("add_to_list takes the recipe's id and the ingredients")]
public sealed class AddRecipeToList : Service<RecipeItemsInput, AddResult>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override Error? Validate(RecipeItemsInput input) =>
        input.Positions.Count == 0 ? new Error(ErrorKind.Invalid, "invalid", "Some fields are not valid.", new Dictionary<string, string> { ["ingredients"] = Validator.Required }) : null;

    protected override async ValueTask<Result<AddResult>> Run(Call<RecipeItemsInput> c)
    {
        if (await ListWrites.ListAsync(c.Tx, c.In.ListId, c.Ct) is not { } list || !await ListWrites.MaySeeRecipeAsync(c.Tx, c.UserId, c.In.RecipeId, c.Ct)) return Error.NotFound();
        var rows = await c.Tx.QueryAsync("select amount, unit, food from recipe_ingredients where recipe_id = $1 and position = any($2) order by position limit 100",
            r => new ListLine(Cut(r.GetString(2)), ListLines.AmountText(r.IsDBNull(0) ? null : r.GetDecimal(0), r.GetString(1)), r.GetString(1), ""), c.Ct, c.In.RecipeId, c.In.Positions.ToArray());
        return await ListWrites.AddAsync(c.Tx, c.UserId, list, rows, c.In.RecipeId, c.Ct);
    }

    private static string Cut(string s) => s.Length > ListWrites.MaxName ? s[..ListWrites.MaxName] : s;
}

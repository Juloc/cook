using Base.Core;
using Base.Service;

namespace Cook.Stock;

/// <summary>
/// For each ingredient of a recipe the caller may see: whether it is at home. Only where the thing is in the stock and its unit can be compared (an ingredient without an amount only asks for any);
/// every other ingredient is not named. Another person's private recipe gives "not found" (DATA-01, DATA-03).
/// </summary>
[NoTool("a hint of the recipe page; read_stock shows the stock to a model")]
public sealed class ReadRecipeStock : Service<Guid, List<IngredientStock>>
{
    public override ServiceInfo Info => new(Op.Read, "stock.read");

    protected override async ValueTask<Result<List<IngredientStock>>> Run(Call<Guid> c)
    {
        var rows = await c.Sql.QueryAsync("""
            select i.position, i.amount * unit_factor(i.unit),
              coalesce(sum(l.quantity), 0), sum(l.quantity * unit_factor(l.unit)) filter (where unit_base(l.unit) = unit_base(i.unit))
            from recipes r
            join recipe_ingredients i on i.recipe_id = r.id
            join things t on lower(t.name) = lower(i.food) and t.tracked
            left join stock_lots l on l.thing_id = t.id and l.deleted_at is null
            where r.id = $1 and r.deleted_at is null and (r.owner is null or r.owner = $2)
            group by i.position, i.amount, i.unit
            """, r => (Position: r.GetInt32(0), Amount: r.IsDBNull(1) ? (decimal?)null : r.GetDecimal(1), Total: r.GetDecimal(2), Have: r.IsDBNull(3) ? (decimal?)null : r.GetDecimal(3)),
            c.Ct, c.In, c.UserId);
        var result = new List<IngredientStock>();
        foreach (var x in rows)
        {
            bool? have = x.Total == 0 ? false : x.Amount is null ? true : x.Have is { } h && h > 0 ? h >= x.Amount : null;
            if (have is { } known) result.Add(new IngredientStock(x.Position, known));
        }
        return result;
    }
}

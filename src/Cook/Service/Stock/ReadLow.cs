using Base.Core;
using Base.Service;

namespace Cook.Stock;

/// <summary>The things below their least quantity, by name, each with whether it is on a shopping list already. A thing with stock only in units that do not convert to the minimum's is not compared.</summary>
[Tool]
public sealed class ReadLow : Service<LowInput, List<LowItem>>
{
    public override ServiceInfo Info => new(Op.Read, "stock.read");

    private const string Sql = """
        select id, name, coalesce(have, 0), min_quantity, min_unit, on_list from (
          select t.id, t.name, t.min_quantity, t.min_unit,
            trim_scale(sum(l.quantity * unit_factor(l.unit)) filter (where unit_base(l.unit) = unit_base(t.min_unit)) / unit_factor(t.min_unit)) as have, coalesce(sum(l.quantity), 0) as total,
            exists (select 1 from shopping_entries e join shopping_lists sl on sl.id = e.list_id and sl.deleted_at is null where e.thing_id = t.id and e.deleted_at is null) as on_list
          from things t left join stock_lots l on l.thing_id = t.id and l.deleted_at is null
          where t.tracked and t.min_quantity is not null
          group by t.id) s
        where coalesce(have, 0) < min_quantity and (have is not null or total = 0) and (not $1 or not on_list)
        order by lower(name), id limit 100
        """;

    protected override async ValueTask<Result<List<LowItem>>> Run(Call<LowInput> c) =>
        await c.Sql.QueryAsync(Sql, r => new LowItem(r.GetGuid(0), r.GetString(1), r.GetDecimal(2), r.GetDecimal(3), r.GetString(4), r.GetBoolean(5)), c.Ct, c.In.NotOnList);
}

using Base.Core;
using Base.Service;

namespace Cook.Stock;

/// <summary>The lots whose best before date is reached within some days (also the ones past it), earliest first. Frozen lots do not run out.</summary>
[Tool]
public sealed class ReadExpiring(Zones zones, TimeProvider clock) : Service<ExpiringInput, List<ExpiringLot>>
{
    public override ServiceInfo Info => new(Op.Read, "stock.read");

    protected override async ValueTask<Result<List<ExpiringLot>>> Run(Call<ExpiringInput> c) =>
        await c.Sql.QueryAsync("""
            select l.id, t.id, t.name, l.quantity, l.unit, p.name, l.best_before
            from stock_lots l join things t on t.id = l.thing_id and t.tracked left join places p on p.id = l.place_id
            where l.deleted_at is null and l.quantity > 0 and l.frozen_on is null and l.best_before <= $1
            order by l.best_before, lower(t.name), l.id limit 200
            """, r => new ExpiringLot(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetDecimal(3), r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), r.GetFieldValue<DateOnly>(6)),
            c.Ct, Today.Of(c.Caller, zones, clock).AddDays(Math.Clamp(c.In.Days, 0, 3650)));
}

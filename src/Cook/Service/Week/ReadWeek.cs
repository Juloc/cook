using Base.Core;
using Base.Data;
using Base.Service;
using Cook.Stock;

namespace Cook.Week;

/// <summary>
/// The meals of one ISO week, with a cooking that started before the week and reaches into it. The name and the id of a recipe stand only for a person who may see it: another person's private
/// recipe is <see cref="MealRow.Private"/> without name or id (DATA-01, DATA-03).
/// </summary>
[Tool(Main = true)]
public sealed class ReadWeek(Zones zones, TimeProvider clock) : Service<WeekInput, WeekView>
{
    public override ServiceInfo Info => new(Op.Read, "week.read");

    // $1 first day, $2 last day, $3 the caller; a cooking covers at most 7 days, so nothing older than 6 days before the week reaches into it
    private const string Sql = """
        select m.cooking_id, m.day, m.days, m.slot,
          case when m.recipe_id is null then m.line when r.deleted_at is null and (r.owner is null or r.owner = $3) then r.name end,
          case when r.deleted_at is null and (r.owner is null or r.owner = $3) then r.id end,
          coalesce(r.owner <> $3, false), m.servings, m.version
        from meals m left join recipes r on r.id = m.recipe_id
        where m.deleted_at is null and m.day between $1::date - 6 and $2::date and m.day + (m.days - 1) >= $1::date
        order by m.day, m.created_at, m.cooking_id limit 200
        """;

    internal static async ValueTask<List<MealRow>> MealsAsync(ISqlRead sql, Guid person, DateOnly first, DateOnly last, CancellationToken ct) =>
        await sql.QueryAsync(Sql, r => new MealRow(r.GetGuid(0), r.GetFieldValue<DateOnly>(1), r.GetInt32(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4),
            r.IsDBNull(5) ? null : r.GetGuid(5), r.GetBoolean(6), r.GetInt32(7), r.GetInt64(8)), ct, first, last, person);

    protected override async ValueTask<Result<WeekView>> Run(Call<WeekInput> c)
    {
        var today = Today.Of(c.Caller, zones, clock);
        var day = c.In.Day is { } asked && Weeks.Valid(asked) ? asked : today;
        var monday = Weeks.Monday(day);
        var meals = await MealsAsync(c.Sql, c.UserId, monday, monday.AddDays(6), c.Ct);
        return new WeekView(monday, Weeks.Year(monday), Weeks.Number(monday), today, meals);
    }
}

/// <summary>One planned meal for its dialog, with the same rule for a private recipe as the week.</summary>
[NoTool("read_week shows the meals to a model")]
public sealed class ReadMeal : Service<Guid, MealRow>
{
    public override ServiceInfo Info => new(Op.Read, "week.write");

    protected override async ValueTask<Result<MealRow>> Run(Call<Guid> c)
    {
        var rows = await c.Sql.QueryAsync("""
            select m.cooking_id, m.day, m.days, m.slot,
              case when m.recipe_id is null then m.line when r.deleted_at is null and (r.owner is null or r.owner = $2) then r.name end,
              case when r.deleted_at is null and (r.owner is null or r.owner = $2) then r.id end,
              coalesce(r.owner <> $2, false), m.servings, m.version
            from meals m left join recipes r on r.id = m.recipe_id where m.cooking_id = $1 and m.deleted_at is null
            """, r => new MealRow(r.GetGuid(0), r.GetFieldValue<DateOnly>(1), r.GetInt32(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4),
            r.IsDBNull(5) ? null : r.GetGuid(5), r.GetBoolean(6), r.GetInt32(7), r.GetInt64(8)), c.Ct, c.In, c.UserId);
        return rows.Count == 1 ? rows[0] : Error.NotFound();
    }
}

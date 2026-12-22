using Base.Core;
using Base.Data;
using Base.Service;
using Cook.Shopping;
using Cook.Stock;

namespace Cook.Week;

/// <summary>
/// What is missing for the cookings of a week: the ingredients of the recipes the caller may see, scaled to the planned servings and summed by thing and unit (units that convert count as one, shown in the first one), less what the stock has of it
/// and less what already stands on a list for that dish. A cooking is counted in the week it is cooked in (its first day), so one that reaches into the next week is not bought twice.
/// Days that are over are not counted: what was cooked on Monday is not bought on Thursday.
/// </summary>
internal static class NeedsRead
{
    private sealed record Line(Guid Recipe, string Name, decimal? Amount, string Unit, string Food);

    // the planned cookings of the week, each ingredient scaled to the planned servings; $1 Monday, $2 the caller, $3 today
    private const string WeekLines = """
        select r.id, r.name, i.amount * m.servings / greatest(r.servings, 1), i.unit, i.food
        from meals m
        join recipes r on r.id = m.recipe_id and r.deleted_at is null and (r.owner is null or r.owner = $2)
        join recipe_ingredients i on i.recipe_id = r.id
        where m.deleted_at is null and m.day between greatest($1::date, $3::date) and $1::date + 6
        order by m.day, r.name, r.id, i.position limit 2000
        """;

    private const string OneLines = """
        select r.id, r.name, i.amount, i.unit, i.food
        from recipes r join recipe_ingredients i on i.recipe_id = r.id
        where r.id = $1 and r.deleted_at is null and (r.owner is null or r.owner = $2)
        order by i.position limit 200
        """;

    public static async ValueTask<List<Need>> ReadAsync(ISqlRead sql, Guid person, DateOnly monday, DateOnly today, Guid? only, CancellationToken ct)
    {
        var lines = await sql.QueryAsync(only is null ? WeekLines : OneLines,
            r => new Line(r.GetGuid(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetDecimal(2), r.GetString(3), Cut(r.GetString(4))), ct, only is { } one ? [one, person] : [monday, person, today]);
        if (lines.Count == 0) return [];
        var foods = lines.Select(l => l.Food.ToLowerInvariant()).Distinct().ToArray();

        var stock = (await sql.QueryAsync("""
            select lower(t.name), unit_base(l.unit), sum(l.quantity * unit_factor(l.unit)) from things t join stock_lots l on l.thing_id = t.id and l.deleted_at is null
            where t.tracked and lower(t.name) = any($1) group by 1, 2
            """, r => (Food: r.GetString(0), Unit: r.GetString(1), Total: r.GetDecimal(2)), ct, new object[] { foods }))
            .ToDictionary(x => (x.Food, x.Unit), x => x.Total);

        var listed = (await sql.QueryAsync("""
            select distinct lower(t.name), e.source_id from shopping_entries e
            join things t on t.id = e.thing_id join shopping_lists sl on sl.id = e.list_id and sl.deleted_at is null
            where e.deleted_at is null and e.source_kind = 'recipe' and lower(t.name) = any($1)
            """, r => (Food: r.GetString(0), Recipe: r.GetGuid(1)), ct, new object[] { foods }))
            .ToHashSet();

        var needs = new List<Need>();
        foreach (var thing in lines.GroupBy(l => l.Food.ToLowerInvariant()))
        {
            var units = thing.GroupBy(l => (Unit: Quantity.Base(l.Unit), Some: l.Amount is null)).ToList();
            foreach (var unit in units)
            {
                // "some salt" beside a measured amount of the same thing says nothing more
                if (unit.Key.Some && units.Any(u => !u.Key.Some)) continue;
                var home = 0m;
                if (unit.Key.Some) { if (stock.Any(s => s.Key.Food == thing.Key && s.Value > 0)) continue; }
                else stock.TryGetValue((thing.Key, unit.Key.Unit), out home);
                // the stock is counted in the base unit; the row speaks in the unit its first dish wrote
                var shown = unit.First().Unit;
                var factor = Quantity.Factor(shown);
                var left = home / factor;
                var taken = 0m;
                var dishes = new List<NeedDish>();
                // the stock covers the dishes in the order they are cooked
                foreach (var dish in unit.GroupBy(l => l.Recipe))
                {
                    var onList = listed.Contains((thing.Key, dish.Key));
                    decimal? amount = null;
                    if (!unit.Key.Some)
                    {
                        var whole = Math.Round(dish.Sum(l => l.Amount!.Value * Quantity.Factor(l.Unit)) / factor, 3);
                        var use = Math.Min(left, whole);
                        left -= use;
                        if (!onList) taken += use;
                        if (whole - use <= 0) continue;
                        amount = Quantity.Up(whole - use);
                    }
                    if (!onList) dishes.Add(new NeedDish(dish.Key, dish.First().Name, amount));
                }
                if (dishes.Count == 0) continue;
                var first = unit.First();
                needs.Add(new Need(first.Food, first.Unit, unit.Key.Some ? null : dishes.Sum(d => d.Amount!.Value), taken, dishes));
            }
        }
        return needs.OrderBy(n => n.Food, StringComparer.OrdinalIgnoreCase).ThenBy(n => n.Unit, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string Cut(string s) => s.Length > ListWrites.MaxName ? s[..ListWrites.MaxName] : s;
}

/// <summary>The missing ingredients of a week, or what one recipe needs.</summary>
[Tool]
public sealed class ReadShoppingNeeds(Zones zones, TimeProvider clock) : Service<NeedsInput, NeedsView>
{
    public override ServiceInfo Info => new(Op.Read, "week.read");

    protected override async ValueTask<Result<NeedsView>> Run(Call<NeedsInput> c)
    {
        var today = Today.Of(c.Caller, zones, clock);
        var monday = Weeks.Monday(c.In.Day is { } asked && Weeks.Valid(asked) ? asked : today);
        return new NeedsView(monday, await NeedsRead.ReadAsync(c.Sql, c.UserId, monday, today, c.In.RecipeId, c.Ct));
    }
}

/// <summary>Puts the chosen needs of a week on a list, each dish's part with that dish as its source. What a dish has there already is not needed any more, so doing it again adds nothing.</summary>
[NoTool("add_to_list takes the things with the recipe's id; read_shopping_needs says what is missing")]
public sealed class PutWeekOnList(Zones zones, TimeProvider clock) : Service<PutNeedsInput, AddResult>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override Error? Validate(PutNeedsInput input) =>
        !Weeks.Valid(input.Day) || input.Keys.Count == 0 ? new Error(ErrorKind.Invalid, "invalid", "Some fields are not valid.", new Dictionary<string, string> { ["needs"] = Validator.Required }) : null;

    protected override async ValueTask<Result<AddResult>> Run(Call<PutNeedsInput> c)
    {
        if (await ListWrites.ListAsync(c.Tx, c.In.ListId, c.Ct) is not { } list) return Error.NotFound();
        // two presses at once wait for each other, so the second sees what the first put there
        await c.Tx.ExecAsync("select pg_advisory_xact_lock(hashtext('cook.week.list'))", c.Ct);
        var needs = await NeedsRead.ReadAsync(c.Tx, c.UserId, Weeks.Monday(c.In.Day), Today.Of(c.Caller, zones, clock), null, c.Ct);
        var chosen = c.In.Keys.ToHashSet(StringComparer.Ordinal);
        var added = 0;
        var byDish = needs.Where(n => chosen.Contains(n.Key))
            .SelectMany(n => n.Dishes.Select(d => (d.RecipeId, Line: new ListLine(n.Food, ListLines.AmountText(d.Amount, n.Unit), n.Unit, ""))))
            .GroupBy(x => x.RecipeId).OrderBy(g => g.Key);
        foreach (var dish in byDish)
            added += (await ListWrites.AddAsync(c.Tx, c.UserId, list, dish.Select(x => x.Line).ToList(), dish.Key, c.Ct)).Added;
        return new AddResult(added, 0, list);
    }
}

using System.Globalization;
using System.Text.Json;
using Base.Core;
using Base.Service;
using Cook.Recipes;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>
/// One bounded page of the stock by name, date or state and then id, by cursor (LIST-01), with the household's places. A thing that was deleted from the stock is not in it. Two statements.
/// </summary>
[Tool(Main = true)]
public sealed class ReadStock(Zones zones, TimeProvider clock) : Service<StockQuery, StockView>
{
    public const int MaxLimit = 200;
    public static readonly string[] Sorts = ["name", "due", "state"];
    public static readonly string[] States = ["low", "empty", "expiring", "frozen"];

    public override ServiceInfo Info => new(Op.Read, "stock.read");

    // {0} is the test "after the cursor", {1} the order, {2} the sort value; all come from the fixed table below, never from the request.
    // $1 thing, $2 search, $3 the day up to which a date runs out, $4 places, $5 states, $6 first page, $7 sort value, $8 name and $9 id of the cursor, $10 limit
    private const string Sql = """
        with s as (
          select t.id, t.name, t.edible, t.aisle_id, a.name as aisle, t.place_id, up.name as usual, t.min_quantity, t.min_unit,
            coalesce(sum(l.quantity), 0) as total,
            trim_scale(sum(l.quantity * unit_factor(l.unit)) filter (where unit_base(l.unit) = unit_base(t.min_unit)) / unit_factor(t.min_unit)) as have,
            min(l.best_before) filter (where l.frozen_on is null and l.quantity > 0) as bb,
            coalesce(bool_or(l.frozen_on is not null) filter (where l.quantity > 0), false) as frozen,
            coalesce(json_agg(json_build_object('i', l.id, 'v', l.version, 'q', l.quantity, 'u', l.unit, 'p', l.place_id, 'n', lp.name, 'b', l.best_before, 'o', l.opened_on, 'f', l.frozen_on)
              order by (l.opened_on is null), (l.frozen_on is not null), l.best_before nulls last, l.created_at, l.id) filter (where l.id is not null), '[]')::text as lots
          from things t
          left join stock_lots l on l.thing_id = t.id and l.deleted_at is null
          left join places lp on lp.id = l.place_id
          left join places up on up.id = t.place_id
          left join aisles a on a.id = t.aisle_id
          where t.tracked and ($1::uuid is null or t.id = $1) and ($2::text is null or t.name ilike $2 escape '\')
          group by t.id, a.name, up.name),
        f as (
          select s.*, total = 0 as is_empty,
            coalesce(min_quantity > coalesce(have, 0) and (have is not null or total = 0), false) as low,
            coalesce(bb <= $3::date, false) as expiring
          from s),
        g as (
          select f.*, {2} as k, lower(name) as ln from f
          where ($4::uuid[] is null
                 or exists (select 1 from stock_lots x where x.thing_id = f.id and x.deleted_at is null and x.place_id = any($4))
                 or (total = 0 and place_id = any($4)))
            and ($5::text[] is null or ('low' = any($5) and low) or ('empty' = any($5) and is_empty) or ('expiring' = any($5) and expiring) or ('frozen' = any($5) and frozen)))
        select id, name, edible, aisle_id, aisle, place_id, usual,
          coalesce((select x.place_id from stock_lots x where x.thing_id = g.id order by x.created_at desc, x.id desc limit 1), place_id),
          min_quantity, min_unit, have, lots, bb, is_empty, low, expiring, frozen,
          exists (select 1 from shopping_entries e join shopping_lists sl on sl.id = e.list_id and sl.deleted_at is null where e.thing_id = g.id and e.deleted_at is null), k, ln
        from g where ($6::boolean or {0}) order by {1} limit $10
        """;

    private const string Rank = "(case when total = 0 then '0' when low then '1' when expiring then '2' when frozen then '3' else '4' end)";

    private static readonly Dictionary<(string, bool), string> Statements = Sorts.SelectMany(s => new[] { false, true }.Select(d => (s, d)))
        .ToDictionary(x => x, x => string.Format(CultureInfo.InvariantCulture, Sql,
            x.d ? "(k, ln, id) < ($7::text, $8::text, $9::uuid)" : "(k, ln, id) > ($7::text, $8::text, $9::uuid)",
            x.d ? "k desc, ln desc, id desc" : "k, ln, id",
            x.s switch { "due" => "coalesce(to_char(bb, 'YYYY-MM-DD'), '9999-99-99')", "state" => Rank, _ => "lower(name)" }));

    private static List<LotRow> Lots(string json)
    {
        var lots = new List<LotRow>();
        using var doc = JsonDocument.Parse(json);
        static DateOnly? Day(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : DateOnly.ParseExact(e.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        foreach (var e in doc.RootElement.EnumerateArray())
            lots.Add(new LotRow(e.GetProperty("i").GetGuid(), e.GetProperty("v").GetInt64(), e.GetProperty("q").GetDecimal(), e.GetProperty("u").GetString()!,
                e.GetProperty("p").ValueKind == JsonValueKind.Null ? null : e.GetProperty("p").GetGuid(), e.GetProperty("n").GetString(), Day(e.GetProperty("b")), Day(e.GetProperty("o")), Day(e.GetProperty("f"))));
        return lots;
    }

    protected override async ValueTask<Result<StockView>> Run(Call<StockQuery> c)
    {
        var q = c.In;
        var places = await c.Sql.QueryAsync("select id, name from places order by position, lower(name) limit 200", r => new NamedRow(r.GetGuid(0), r.GetString(1)), c.Ct);
        var limit = Math.Clamp(q.Limit, 1, MaxLimit);
        var sort = Sorts.Contains(q.Sort) ? q.Sort! : "name";
        var way = q.Descending ? "desc" : "asc";
        var (first, value, name, after) = (true, "", "", Guid.Empty);
        if (Cursor.TryDecode(q.After, 5, out var parts) && parts[0] == sort && parts[1] == way && Guid.TryParseExact(parts[4], "N", out var id))
            (first, value, name, after) = (false, parts[2], parts[3], id);
        var chosen = q.States?.Where(States.Contains).ToArray();
        var keys = new List<(string, string, Guid)>();
        var rows = await c.Sql.QueryAsync(Statements[(sort, q.Descending)], r =>
        {
            var minimum = r.IsDBNull(8) ? (decimal?)null : r.GetDecimal(8);
            keys.Add((r.GetString(18), r.GetString(19), r.GetGuid(0)));
            return new StockItem(r.GetGuid(0), r.GetString(1), r.GetBoolean(2), Id(r, 3), r.IsDBNull(4) ? null : r.GetString(4), Id(r, 5), r.IsDBNull(6) ? null : r.GetString(6), Id(r, 7),
                minimum, r.GetString(9), r.IsDBNull(10) ? null : r.GetDecimal(10), Lots(r.GetString(11)), r.IsDBNull(12) ? null : r.GetFieldValue<DateOnly>(12),
                r.GetBoolean(13), r.GetBoolean(14), r.GetBoolean(15), r.GetBoolean(16), r.GetBoolean(17));
        }, c.Ct, q.ThingId, ReadRecipes.Pattern(q.Search), Today.Of(c.Caller, zones, clock).AddDays(Today.SoonDays),
            q.Places is { Count: > 0 } ? q.Places.ToArray() : null, chosen is { Length: > 0 } ? chosen : null, first, value, name, after, limit + 1);
        string? next = null;
        if (rows.Count > limit)
        {
            var (k, ln, last) = keys[limit - 1];
            next = Cursor.Encode(sort, way, k, ln, last.ToString("N"));
        }
        return new StockView(rows.Count > limit ? rows.Take(limit).ToList() : rows, next, places);
    }

    private static Guid? Id(Npgsql.NpgsqlDataReader r, int at) => r.IsDBNull(at) ? null : r.GetGuid(at);
}

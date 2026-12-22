using System.Globalization;
using Base.Core;
using Base.Service;

namespace Cook.Recipes;

/// <summary>
/// One bounded page of the recipes the caller may see, by name or total time and then id, by cursor (LIST-01): the household's (owner null) and the caller's own private ones, never another person's (DATA-01, DATA-03).
/// The search looks in the name and in the ingredients. The cursor holds the sort, so a cursor of another order is the start. A recipe without a time sorts last in either way and passes no time limit.
/// </summary>
[NoTool("the tool door for recipes comes in a later slice")]
public sealed class ReadRecipes : Service<RecipesQuery, Page<RecipeRow>>
{
    public override ServiceInfo Info => new(Op.Read, "recipes.read");

    public static readonly string[] Sorts = ["name", "time"];

    // {0} is the test "after the cursor", {1} the order; both come from the fixed table below, never from the request. $3 is the sort value of the cursor (text), $4 its id, $2 whether this is the first page.
    private const string Sql = """
        select id, name, total_min, rating, favourite, owner is not null from recipes r
        where deleted_at is null and (owner is null or owner = $1)
          and ($2::boolean or {0})
          and (not $5::boolean or favourite)
          and ($6::text is null or name ilike $6 escape '\'
               or exists (select 1 from recipe_ingredients i where i.recipe_id = r.id and (i.food ilike $6 escape '\' or i.original_text ilike $6 escape '\')))
          and ($8::int is null or (total_min > 0 and total_min <= $8))
        order by {1} limit $7
        """;

    // "no time" is 0: going up it is put behind every time, going down it is the last anyway
    private const string NoTimeLast = "coalesce(nullif(total_min, 0), 2147483647)";

    private static readonly Dictionary<(string, bool), string> Statements = new()
    {
        [("name", false)] = string.Format(Sql, "(name, id) > ($3::text, $4::uuid)", "name, id"),
        [("name", true)] = string.Format(Sql, "(name, id) < ($3::text, $4::uuid)", "name desc, id desc"),
        [("time", false)] = string.Format(Sql, $"({NoTimeLast}, id) > (($3::text)::int, $4::uuid)", $"{NoTimeLast}, id"),
        [("time", true)] = string.Format(Sql, "(total_min, id) < (($3::text)::int, $4::uuid)", "total_min desc, id desc"),
    };

    internal static string? Pattern(string? search) =>
        string.IsNullOrWhiteSpace(search) ? null : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    private static string CursorOf(string sort, bool descending, RecipeRow r)
    {
        var value = sort == "name" ? r.Name : (r.TotalMin == 0 && !descending ? int.MaxValue : r.TotalMin).ToString(CultureInfo.InvariantCulture);
        return Cursor.Encode(sort, descending ? "desc" : "asc", value, r.Id.ToString("N"));
    }

    protected override async ValueTask<Result<Page<RecipeRow>>> Run(Call<RecipesQuery> c)
    {
        var limit = Math.Clamp(c.In.Limit, 1, PageRequest.MaxLimit);
        var sort = Sorts.Contains(c.In.Sort) ? c.In.Sort! : "name";
        var first = true;
        var value = "0";
        var id = Guid.Empty;
        if (Cursor.TryDecode(c.In.After, 4, out var parts) && parts[0] == sort && parts[1] == (c.In.Descending ? "desc" : "asc")
            && (sort == "name" || int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out _)) && Guid.TryParseExact(parts[3], "N", out var after))
        { first = false; value = parts[2]; id = after; }
        var rows = await c.Sql.QueryAsync(Statements[(sort, c.In.Descending)], r => new RecipeRow(r.GetGuid(0), r.GetString(1), r.GetInt32(2), r.GetInt32(3), r.GetBoolean(4), r.GetBoolean(5)), c.Ct,
            c.UserId, first, value, id, c.In.FavouritesOnly, Pattern(c.In.Search), limit + 1, c.In.MaxMinutes);
        return Page<RecipeRow>.From(rows, limit, r => CursorOf(sort, c.In.Descending, r));
    }
}

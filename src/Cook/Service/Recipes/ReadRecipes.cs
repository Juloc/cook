using Base.Core;
using Base.Service;

namespace Cook.Recipes;

/// <param name="After">The cursor of the previous page. Null, or a text that is no cursor, is the start.</param>
/// <param name="Search">Part of a name or of an ingredient (the food or the line as typed), or null.</param>
/// <param name="FavouritesOnly">Only the favourites.</param>
public sealed record RecipesQuery(string? After = null, int Limit = PageRequest.DefaultLimit, string? Search = null, bool FavouritesOnly = false);

public sealed record RecipeRow(Guid Id, string Name, int TotalMin, int Rating, bool Favourite, bool Private);

/// <summary>
/// One bounded page of the recipes the caller may see, by name and id (LIST-01): the household's (owner null) and the caller's own private ones, never another person's (DATA-01, DATA-03). The search looks in the name and in the ingredients.
/// </summary>
[NoTool("the tool door for recipes comes in a later slice")]
public sealed class ReadRecipes : Service<RecipesQuery, Page<RecipeRow>>
{
    public override ServiceInfo Info => new(Op.Read, "recipes.read");

    private const string Sql = """
        select id, name, total_min, rating, favourite, owner is not null from recipes r
        where deleted_at is null and (owner is null or owner = $1)
          and ($2::boolean or (name, id) > ($3::text, $4::uuid))
          and (not $5::boolean or favourite)
          and ($6::text is null or name ilike $6 escape '\'
               or exists (select 1 from recipe_ingredients i where i.recipe_id = r.id and (i.food ilike $6 escape '\' or i.original_text ilike $6 escape '\')))
        order by name, id limit $7
        """;

    internal static string? Pattern(string? search) =>
        string.IsNullOrWhiteSpace(search) ? null : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    protected override async ValueTask<Result<Page<RecipeRow>>> Run(Call<RecipesQuery> c)
    {
        var limit = Math.Clamp(c.In.Limit, 1, PageRequest.MaxLimit);
        var first = true;
        var name = "";
        var id = Guid.Empty;
        if (Cursor.TryDecode(c.In.After, 2, out var parts) && Guid.TryParseExact(parts[1], "N", out id)) { first = false; name = parts[0]; }
        var rows = await c.Sql.QueryAsync(Sql, r => new RecipeRow(r.GetGuid(0), r.GetString(1), r.GetInt32(2), r.GetInt32(3), r.GetBoolean(4), r.GetBoolean(5)), c.Ct,
            c.UserId, first, name, id, c.In.FavouritesOnly, Pattern(c.In.Search), limit + 1);
        return Page<RecipeRow>.From(rows, limit, r => Cursor.Encode(r.Name, r.Id.ToString("N")));
    }
}

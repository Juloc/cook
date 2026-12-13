using System.Text.Json;
using Base.Core;
using Base.Service;

namespace Cook.Recipes;

public sealed record IngredientRow(decimal? Amount, string Unit, string Food, string Note, string Original);

public sealed record RecipeDetail(Guid Id, string Name, string Description, int Servings, int PrepMin, int CookMin, int TotalMin, string SourceUrl, int Rating, bool Favourite, bool Private,
    int TimesCooked, IReadOnlyList<IngredientRow> Ingredients, IReadOnlyList<string> Steps);

/// <summary>One recipe with its ingredients and steps, in ONE statement. The household's, or the caller's own private one; another person's private recipe is "not found" (DATA-01, DATA-03).</summary>
[NoTool("the tool door for recipes comes in a later slice")]
public sealed class ReadRecipe : Service<Guid, RecipeDetail>
{
    public override ServiceInfo Info => new(Op.Read, "recipes.read");

    private const string Sql = """
        select r.id, r.name, r.description, r.servings, r.prep_min, r.cook_min, r.total_min, r.source_url, r.rating, r.favourite, r.owner is not null, r.times_cooked,
          (select coalesce(json_agg(json_build_object('a', i.amount, 'u', i.unit, 'f', i.food, 'n', i.note, 'o', i.original_text) order by i.position), '[]'::json) from recipe_ingredients i where i.recipe_id = r.id)::text,
          (select coalesce(json_agg(s.text order by s.position), '[]'::json) from recipe_steps s where s.recipe_id = r.id)::text
        from recipes r where r.id = $1 and r.deleted_at is null and (r.owner is null or r.owner = $2)
        """;

    protected override async ValueTask<Result<RecipeDetail>> Run(Call<Guid> c)
    {
        var rows = await c.Sql.QueryAsync(Sql, r =>
        {
            var ingredients = new List<IngredientRow>();
            using (var doc = JsonDocument.Parse(r.GetString(12)))
                foreach (var e in doc.RootElement.EnumerateArray())
                    ingredients.Add(new(e.GetProperty("a").ValueKind == JsonValueKind.Null ? null : e.GetProperty("a").GetDecimal(), e.GetProperty("u").GetString()!, e.GetProperty("f").GetString()!, e.GetProperty("n").GetString()!, e.GetProperty("o").GetString()!));
            var steps = JsonSerializer.Deserialize<List<string>>(r.GetString(13)) ?? [];
            return new RecipeDetail(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5), r.GetInt32(6), r.GetString(7), r.GetInt32(8), r.GetBoolean(9), r.GetBoolean(10), r.GetInt32(11), ingredients, steps);
        }, c.Ct, c.In, c.UserId);
        return rows.Count == 1 ? rows[0] : Error.NotFound();
    }
}

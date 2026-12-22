using Base.Data;

namespace Cook.Recipes;

/// <summary>Writes the ingredients and steps of a recipe (one statement each, whatever the count). Used by create and update inside their transaction.</summary>
internal static class RecipeLines
{
    public static async ValueTask WriteAsync(SqlTx tx, Guid id, CleanRecipe r, CancellationToken ct)
    {
        if (r.Ingredients.Count > 0)
            await tx.ExecAsync("insert into recipe_ingredients (recipe_id, position, amount, unit, food, note, original_text) select $1, t.ord - 1, t.a, t.u, t.f, t.n, t.o from unnest($2::numeric[], $3::text[], $4::text[], $5::text[], $6::text[]) with ordinality as t(a, u, f, n, o, ord)", ct,
                id, r.Ingredients.Select(i => i.Amount).ToArray(), r.Ingredients.Select(i => i.Unit).ToArray(), r.Ingredients.Select(i => i.Food).ToArray(), r.Ingredients.Select(i => i.Note).ToArray(), r.Ingredients.Select(i => i.Original).ToArray());
        if (r.Steps.Count > 0)
            await tx.ExecAsync("insert into recipe_steps (recipe_id, position, text) select $1, t.ord - 1, t.s from unnest($2::text[]) with ordinality as t(s, ord)", ct, id, r.Steps.ToArray());
    }
}

using Base.Core;
using Base.Service;

namespace Cook.Recipes;

public sealed record RecipeChange(Guid Id, RecipeForm Form);

/// <summary>Writes the ingredients and steps of a recipe (one statement each, whatever the count). Used by create and update inside their transaction.</summary>
internal static class RecipeLines
{
    public static async ValueTask WriteAsync(Base.Data.SqlTx tx, Guid id, CleanRecipe r, CancellationToken ct)
    {
        if (r.Ingredients.Count > 0)
            await tx.ExecAsync("insert into recipe_ingredients (recipe_id, position, amount, unit, food, note, original_text) select $1, t.ord - 1, t.a, t.u, t.f, t.n, t.o from unnest($2::numeric[], $3::text[], $4::text[], $5::text[], $6::text[]) with ordinality as t(a, u, f, n, o, ord)", ct,
                id, r.Ingredients.Select(i => i.Amount).ToArray(), r.Ingredients.Select(i => i.Unit).ToArray(), r.Ingredients.Select(i => i.Food).ToArray(), r.Ingredients.Select(i => i.Note).ToArray(), r.Ingredients.Select(i => i.Original).ToArray());
        if (r.Steps.Count > 0)
            await tx.ExecAsync("insert into recipe_steps (recipe_id, position, text) select $1, t.ord - 1, t.s from unnest($2::text[]) with ordinality as t(s, ord)", ct, id, r.Steps.ToArray());
    }
}

/// <summary>Writes one recipe: the household's, or (Private) the caller's own. The input checks itself first (<see cref="RecipeInput"/>). One transaction.</summary>
[NoTool("the tool door for recipes comes in a later slice")]
public sealed class CreateRecipe : Service<RecipeForm, Guid>
{
    public override ServiceInfo Info => new(Op.Write, "recipes.write");

    protected override Error? Validate(RecipeForm input) => RecipeInput.Clean(input).Check.Error;

    protected override async ValueTask<Result<Guid>> Run(Call<RecipeForm> c)
    {
        var (r, _) = RecipeInput.Clean(c.In);
        var id = Ids.New();
        await c.Tx.ExecAsync("insert into recipes (id, name, description, servings, prep_min, cook_min, total_min, source_url, rating, favourite, owner, created_by) values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12)", c.Ct,
            id, r.Name, r.Description, r.Servings, r.PrepMin, r.CookMin, r.PrepMin + r.CookMin, r.SourceUrl, r.Rating, r.Favourite, r.Private ? c.UserId : null, c.UserId);
        await RecipeLines.WriteAsync(c.Tx, id, r, c.Ct);
        return id;
    }
}

/// <summary>Changes a recipe the caller may see (the household's, or their own private one); another person's private recipe is not found, as if it did not exist (DATA-03).</summary>
[NoTool("the tool door for recipes comes in a later slice")]
public sealed class UpdateRecipe : Service<RecipeChange, None>
{
    public override ServiceInfo Info => new(Op.Write, "recipes.write");

    protected override Error? Validate(RecipeChange input) => RecipeInput.Clean(input.Form).Check.Error;

    protected override async ValueTask<Result<None>> Run(Call<RecipeChange> c)
    {
        var (r, _) = RecipeInput.Clean(c.In.Form);
        var changed = await c.Tx.ExecAsync("update recipes set name = $3, description = $4, servings = $5, prep_min = $6, cook_min = $7, total_min = $8, source_url = $9, rating = $10, favourite = $11, updated_at = now(), version = version + 1 where id = $1 and deleted_at is null and (owner is null or owner = $2)", c.Ct,
            c.In.Id, c.UserId, r.Name, r.Description, r.Servings, r.PrepMin, r.CookMin, r.PrepMin + r.CookMin, r.SourceUrl, r.Rating, r.Favourite);
        if (changed != 1) return Error.NotFound();
        await c.Tx.ExecAsync("delete from recipe_ingredients where recipe_id = $1", c.Ct, c.In.Id);
        await c.Tx.ExecAsync("delete from recipe_steps where recipe_id = $1", c.Ct, c.In.Id);
        await RecipeLines.WriteAsync(c.Tx, c.In.Id, r, c.Ct);
        return new None();
    }
}

/// <summary>Moves a recipe the caller may see to the bin (decision 484): a step that can be undone needs no question; it stays 30 days. Another person's private recipe is 404.</summary>
[NoTool("moving to the bin is the person's own step")]
public sealed class DeleteRecipe(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "recipes.write");

    protected override async ValueTask<Result<None>> Run(Call<Guid> c) =>
        await c.Tx.ExecAsync("update recipes set deleted_at = $3 where id = $1 and deleted_at is null and (owner is null or owner = $2)", c.Ct, c.In, c.UserId, clock.GetUtcNow()) == 1 ? new None() : Error.NotFound();
}

/// <summary>Takes a recipe out of the bin (the Undo of the toast): only one the caller may see, only within 30 days.</summary>
[NoTool("the person's own Undo")]
public sealed class UndoDeleteRecipe(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "recipes.write");

    protected override async ValueTask<Result<None>> Run(Call<Guid> c) =>
        await c.Tx.ExecAsync("update recipes set deleted_at = null where id = $1 and deleted_at is not null and deleted_at > $3 and (owner is null or owner = $2)", c.Ct, c.In, c.UserId, clock.GetUtcNow() - Base.Data.Bin.Keep) == 1 ? new None() : Error.NotFound();
}

/// <summary>The name of a recipe, live or in the bin, for the toast of a delete (decision 571). Only one the caller may see.</summary>
[NoTool("the name in a toast after the person's own step")]
public sealed class ReadRecipeName : Service<Guid, string>
{
    public override ServiceInfo Info => new(Op.Read, "recipes.read");

    protected override async ValueTask<Result<string>> Run(Call<Guid> c)
    {
        var rows = await c.Sql.QueryAsync("select name from recipes where id = $1 and (owner is null or owner = $2)", r => r.GetString(0), c.Ct, c.In, c.UserId);
        return rows.Count == 1 ? rows[0] : Error.NotFound();
    }
}

public sealed class RecipeHintNames(RequestScope scope, ReadRecipeName read) : Base.Ui.IHintNames
{
    public async ValueTask<string?> NameOf(string kind, Guid id, Caller caller, CancellationToken ct)
    {
        if (kind != "recipe") return null;
        var result = await scope.Run(read, id, ct);
        return result.Ok ? result.Value : null;
    }
}

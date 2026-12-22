using System.Globalization;
using System.Text.Json.Nodes;
using Base.Core;
using Base.Data;
using Base.Service;

namespace Cook.Week;

internal static class MealRules
{
    public const int MaxLine = 200;

    public static void Check(Validator v, DateOnly? day, string? meal, int? servings, int? days)
    {
        if (day is { } d && !Weeks.Valid(d)) v.Fail("day", Validator.NotValid);
        if (meal is not null && !Slots.All.Contains(meal)) v.Fail("meal", Validator.NotValid);
        if (servings is { } s) v.Int("servings", s, 1, 1000);
        if (days is { } n) v.Int("days", n, 1, 7);
    }
}

/// <summary>Puts one cooking on a day and meal. A free line that is the name of a recipe the caller sees is that recipe.</summary>
[Tool(Main = true)]
public sealed class PlanMeal : Service<PlanInput, Guid>
{
    public override ServiceInfo Info => new(Op.Write, "week.write");

    protected override Error? Validate(PlanInput input)
    {
        var v = new Validator();
        if (input.RecipeId is null) v.Text("text", input.Text, MealRules.MaxLine);
        MealRules.Check(v, input.Day, input.Meal ?? "", input.Servings, input.Days);
        return v.Error;
    }

    protected override async ValueTask<Result<Guid>> Run(Call<PlanInput> c)
    {
        var line = c.In.RecipeId is null ? c.In.Text!.Trim() : "";
        // the household's recipe of that name before the caller's own private one
        var found = await c.Tx.QueryAsync("""
            select id, servings from recipes
            where (id = $1 or ($1::uuid is null and lower(name) = lower($2))) and deleted_at is null and (owner is null or owner = $3)
            order by (owner is not null), id limit 1
            """, r => (Id: r.GetGuid(0), Servings: r.GetInt32(1)), c.Ct, c.In.RecipeId, line, c.UserId);
        if (c.In.RecipeId is not null && found.Count == 0) return Error.NotFound();
        Guid? recipe = found.Count == 1 ? found[0].Id : null;
        var servings = c.In.Servings ?? (found.Count == 1 ? Math.Clamp(found[0].Servings, 1, 1000) : 2);
        var id = Ids.New();
        await c.Tx.ExecAsync("insert into meals (cooking_id, day, days, slot, recipe_id, line, servings, created_by) values ($1, $2, $3, $4, $5, $6, $7, $8)", c.Ct,
            id, c.In.Day, c.In.Days ?? 1, c.In.Meal, recipe, recipe is null ? line : "", servings, c.UserId);
        return id;
    }
}

/// <summary>Moves a planned meal to another day or meal, or changes its servings or days. Answers where it stood, for the Undo.</summary>
[Tool]
public sealed class MoveMeal : Service<MealChange, MealPlace>
{
    public override ServiceInfo Info => new(Op.Write, "week.write");

    protected override Error? Validate(MealChange input)
    {
        var v = new Validator();
        MealRules.Check(v, input.Day, input.Meal, input.Servings, input.Days);
        return v.Error;
    }

    protected override async ValueTask<Result<MealPlace>> Run(Call<MealChange> c)
    {
        var rows = await c.Tx.QueryAsync("select day, slot, version from meals where cooking_id = $1 and deleted_at is null for update",
            r => (Day: r.GetFieldValue<DateOnly>(0), Meal: r.GetString(1), Version: r.GetInt64(2)), c.Ct, c.In.Id);
        if (rows.Count == 0) return Error.NotFound();
        if (c.In.Version is { } seen && seen != rows[0].Version) return Error.Conflict("meal.changed", "Someone changed this meal.");
        await c.Tx.ExecAsync("""
            update meals set day = coalesce($2::date, day), slot = coalesce($3::text, slot), servings = coalesce($4::int, servings), days = coalesce($5::int, days),
              updated_at = now(), version = version + 1 where cooking_id = $1
            """, c.Ct, c.In.Id, c.In.Day, c.In.Meal, c.In.Servings, c.In.Days);
        return new MealPlace(rows[0].Day, rows[0].Meal);
    }
}

/// <summary>Takes a planned meal off the week: it goes to the bin for 30 days.</summary>
[Tool]
public sealed class UnplanMeal(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "week.write") { Danger = Danger.Dangerous, Restore = typeof(RestoreMeal) };

    protected override async ValueTask<Result<None>> Run(Call<Guid> c)
    {
        var rows = await c.Tx.QueryAsync("update meals set deleted_at = $2 where cooking_id = $1 and deleted_at is null returning day, slot",
            r => (Day: r.GetFieldValue<DateOnly>(0), Meal: r.GetString(1)), c.Ct, c.In, clock.GetUtcNow());
        if (rows.Count == 0) return Error.NotFound();
        // no name in the archive: a private recipe's name must not stand where another person may read it
        c.Archive("meal", c.In.ToString("D"), new JsonObject { ["day"] = rows[0].Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ["meal"] = rows[0].Meal });
        return new None();
    }
}

/// <summary>Puts a meal back out of the bin (the Undo of the toast), within 30 days.</summary>
[NoTool("the person's own Undo")]
public sealed class UndoUnplan(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "week.write");

    protected override async ValueTask<Result<None>> Run(Call<Guid> c) =>
        await c.Tx.ExecAsync("update meals set deleted_at = null where cooking_id = $1 and deleted_at is not null and deleted_at > $2", c.Ct, c.In, clock.GetUtcNow() - Bin.Keep) == 1 ? new None() : Error.NotFound();
}

/// <summary>The restore of "what my AI did" (TOOL-06).</summary>
[NoTool("an AI never restores for itself")]
public sealed class RestoreMeal : Service<AiArchived, None>
{
    public override ServiceInfo Info => new(Op.Write, "week.write");

    protected override async ValueTask<Result<None>> Run(Call<AiArchived> c) =>
        Guid.TryParse(c.In.Id, out var id) && await c.Tx.ExecAsync("update meals set deleted_at = null where cooking_id = $1 and deleted_at is not null", c.Ct, id) == 1 ? new None() : Error.NotFound();
}

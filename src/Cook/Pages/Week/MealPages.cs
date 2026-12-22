using System.Globalization;
using Base.Core;
using Base.Service;
using Base.Ui;
using Cook.Recipes;

namespace Cook.Week;

internal static class MealForms
{
    public static int? Number(string text) => int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : text.Trim().Length == 0 ? null : -1;

    /// <summary>Day, meal, servings and the number of days: the same for a new meal and a planned one.</summary>
    public static IEnumerable<IComponent> When(FormState state, DateOnly day, string meal, string servings, int days) =>
    [
        new FormControl("day", "week.f.day", state, ControlKind.Date, start: WeekWords.Iso(day)).Required(),
        new FormSelect("meal", "week.f.meal", state, WeekWords.Meals, meal),
        new FormControl("servings", "week.f.servings", state, ControlKind.Number, start: servings).Range("1", "1000"),
        new FormControl("days", "week.f.days", state, ControlKind.Number, start: days.ToString(CultureInfo.InvariantCulture)).Range("1", "7").Hint("week.f.days.hint"),
    ];
}

/// <summary>"Plan a meal": a recipe by its name (the browser offers the names while typing) or a free line, the day, the meal, the servings and the days one cooking covers.</summary>
[Page("/woche/neu", "week.write", MaxBody = 8192)]
public sealed class MealNewPage(ReadRecipeNames names, PlanMeal plan, Zones zones, TimeProvider clock) : Page
{
    private List<RecipeName> _names = [];
    private Guid? _recipe;
    private DateOnly _day;
    private string _meal = Slots.Dinner;

    public override async ValueTask Load(PageContext c)
    {
        _recipe = c.QueryGuid("rezept");
        _day = WeekWords.Day(c.Query("tag")) ?? Cook.Stock.Today.Of(c.Caller!, zones, clock);
        if (c.Query("mahlzeit") is { } m && Slots.All.Contains(m)) _meal = m;
        var result = await c.Run(names, _recipe);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _names = result.Value;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var text = form.Get("text").Trim();
        // from a recipe's page the recipe itself is meant, even where two have one name; typed words count as soon as they differ
        Guid? recipe = Guid.TryParse(form.Get("recipe"), out var id) && text == form.Get("recipeName") ? id : null;
        var day = WeekWords.Day(form.Get("day")) ?? default;
        var result = await c.Run(plan, new PlanInput(day, form.Get("meal"), recipe, recipe is null ? text : null, MealForms.Number(form.Get("servings")), MealForms.Number(form.Get("days"))));
        return result.Ok ? PageResult.Redirect(WeekWords.Address(day), "hint.meal_planned") : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        var chosen = _recipe is { } id && _names.FirstOrDefault(n => n.Id == id) is { } found ? found : null;
        var back = chosen is null ? WeekWords.Address(_day) : "/rezepte/" + chosen.Id.ToString("D");
        page.Title("week.plan").AddDialog(new FormDialog<string>("week.plan", "/woche/neu", back, "", _ =>
            [new FormControl("text", "week.f.what", Form, maxLength: MealRules.MaxLine, start: chosen?.Name ?? "").Required().Hints("off").Hint("week.f.what.hint")
                .Suggestions([.. _names.Select(n => n.Name).Distinct()]),
             .. MealForms.When(Form, _day, _meal, "", 1)])
        {
            SubmitKey = "week.plan",
            SubmitIcon = Ic.Plus,
            Hidden = chosen is null ? [] : [("recipe", chosen.Id.ToString("D")), ("recipeName", chosen.Name)],
        });
    }
}

/// <summary>One planned meal: move it to another day or meal, change servings and days, open its recipe, or take it off the week (with Undo).</summary>
[Page("/woche/essen/{id:guid}", "week.write", MaxBody = 8192)]
public sealed class MealPage(ReadMeal read, MoveMeal move, UnplanMeal unplan) : Page
{
    private const string FormId = "meal-form";
    private MealRow _m = new(Guid.Empty, default, 1, Slots.Dinner, "", null, false, 2, 0);

    public override async ValueTask Load(PageContext c)
    {
        var result = await c.Run(read, c.RouteGuid("id") ?? Guid.Empty);
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _m = result.Value;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var id = c.RouteGuid("id") ?? Guid.Empty;
        var back = WeekWords.Day(form.Get("from")) is { } from ? WeekWords.Address(from) : "/woche";
        if (form.Get("do") == "delete")
        {
            var gone = await c.Run(unplan, id);
            return gone.Ok
                ? PageResult.Redirect(back, "hint.meal_removed", action: new HintAction($"/woche/essen/{id:D}/zurueck?tag={form.Get("from")}", "common.undo", Post: true))
                : PageResult.From(gone.Error!);
        }
        var day = WeekWords.Day(form.Get("day"));
        _ = long.TryParse(form.Get("version"), out var version);
        var moved = await c.Run(move, new MealChange(id, day ?? default(DateOnly), form.Get("meal"), MealForms.Number(form.Get("servings")), MealForms.Number(form.Get("days")), version));
        if (!moved.Ok) return moved.Error!.Code == "meal.changed" ? PageResult.Again(moved.Error) : PageResult.From(moved.Error);
        var was = moved.Value;
        if (was.Day == day && was.Meal == form.Get("meal")) return PageResult.Redirect(back, "hint.meal_changed");
        return PageResult.Redirect(WeekWords.Address(day!.Value), "hint.meal_moved",
            action: new HintAction($"/woche/essen/{id:D}/zurueck-verschieben?tag={WeekWords.Iso(was.Day)}&mahlzeit={was.Meal}", "common.undo", Post: true));
    }

    public override void Define(PageBody page)
    {
        var close = WeekWords.Address(_m.Day);
        var action = "/woche/essen/" + _m.Id.ToString("D");
        List<IComponent> start = [new Button("week.remove", ButtonKind.QuietDanger) { FormId = FormId, Name = "do", Value = "delete", NoValidate = true, IconName = Ic.Trash }];
        if (_m.RecipeId is { } recipe) start.Add(new LinkButton("/rezepte/" + recipe.ToString("D"), "week.open_recipe", ButtonKind.Quiet) { IconName = Ic.Book });
        page.Title("week.entry").AddDialog(new FormDialog<MealRow>("week.entry", action, close, _m, m =>
            [new El(Tag.P, m.Text is { } text ? new El(Tag.B, new Text(text)) : new Say(m.Private ? "week.private" : "week.binned")),
             .. MealForms.When(Form, m.Day, m.Meal, m.Servings.ToString(CultureInfo.InvariantCulture), m.Days)])
        {
            FormId = FormId,
            Hidden = [("version", _m.Version.ToString(CultureInfo.InvariantCulture)), ("from", WeekWords.Iso(_m.Day))],
            Start = [.. start],
        });
    }
}

[Page("/woche/essen/{id:guid}/zurueck", "week.write", PostOnly = true, MaxBody = 4096)]
public sealed class MealUndoPage(UndoUnplan undo) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page) { }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var result = await c.Run(undo, c.RouteGuid("id") ?? Guid.Empty);
        var back = WeekWords.Day(c.Query("tag")) is { } day ? WeekWords.Address(day) : "/woche";
        return result.Ok ? PageResult.Redirect(back, "hint.meal_restored") : PageResult.From(result.Error!);
    }
}

[Page("/woche/essen/{id:guid}/zurueck-verschieben", "week.write", PostOnly = true, MaxBody = 4096)]
public sealed class MealMoveBackPage(MoveMeal move) : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;

    public override void Define(PageBody page) { }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        if (WeekWords.Day(c.Query("tag")) is not { } day || c.Query("mahlzeit") is not { } meal) return PageResult.From(Error.Invalid("invalid", "Where to?"));
        var result = await c.Run(move, new MealChange(c.RouteGuid("id") ?? Guid.Empty, day, meal));
        return result.Ok ? PageResult.Redirect(WeekWords.Address(day), "hint.meal_restored") : PageResult.From(result.Error!);
    }
}

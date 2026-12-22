using System.Globalization;
using Cook.Stock;

namespace Cook.Week;

/// <summary>The meals of a day, in the order a day shows them.</summary>
public static class Slots
{
    public const string Breakfast = "breakfast", Lunch = "lunch", Dinner = "dinner", Other = "other";
    public static readonly string[] All = [Breakfast, Lunch, Dinner, Other];
}

/// <summary>The weeks of the plan are ISO weeks: Monday first, week 1 is the one with the year's first Thursday. Pure.</summary>
public static class Weeks
{
    public static DateOnly Monday(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    public static int Number(DateOnly day) => ISOWeek.GetWeekOfYear(day.ToDateTime(default));

    public static int Year(DateOnly day) => ISOWeek.GetYear(day.ToDateTime(default));

    /// <summary>A day the plan takes: far enough from the ends of the calendar that a week around it exists.</summary>
    public static bool Valid(DateOnly day) => day.Year is >= 2000 and <= 2200;
}

/// <param name="Day">A day of the week asked for; left out: this week.</param>
public sealed record WeekInput(DateOnly? Day = null);

/// <summary>
/// One cooking in the plan: its first day, how many days it covers and the meal of the day. <see cref="Text"/> is the recipe's name or the free line; null when the recipe is another person's private one
/// (<see cref="Private"/>) or is in the bin, then <see cref="RecipeId"/> is null too.
/// </summary>
public sealed record MealRow(Guid Id, DateOnly Day, int Days, string Meal, string? Text, Guid? RecipeId, bool Private, int Servings, long Version)
{
    public DateOnly LastDay => Day.AddDays(Days - 1);
    public bool Covers(DateOnly day) => day >= Day && day <= LastDay;
}

public sealed record WeekView(DateOnly Monday, int Year, int Week, DateOnly Today, IReadOnlyList<MealRow> Meals);

/// <param name="Day">The first day.</param>
/// <param name="Meal">breakfast, lunch, dinner or other.</param>
/// <param name="RecipeId">The recipe; else give <see cref="Text"/>.</param>
/// <param name="Text">A free line. A line that is the name of a recipe is that recipe.</param>
/// <param name="Servings">Left out: the recipe's servings, or 2 for a free line.</param>
/// <param name="Days">How many days this one cooking covers, 1 to 7.</param>
public sealed record PlanInput(DateOnly Day, string Meal, Guid? RecipeId = null, string? Text = null, int? Servings = null, int? Days = null);

/// <summary>What changes on a planned meal; what is left out stays.</summary>
public sealed record MealChange(Guid Id, DateOnly? Day = null, string? Meal = null, int? Servings = null, int? Days = null, long? Version = null);

/// <summary>Where a meal stood before a change.</summary>
public sealed record MealPlace(DateOnly Day, string Meal);

/// <param name="Day">A day of the week whose cookings are summed; left out: this week. Not used with <see cref="RecipeId"/>.</param>
/// <param name="RecipeId">Only this recipe, in its own servings.</param>
public sealed record NeedsInput(DateOnly? Day = null, Guid? RecipeId = null);

/// <param name="Amount">What this dish still needs; null: some.</param>
public sealed record NeedDish(Guid RecipeId, string Recipe, decimal? Amount);

/// <summary>One thing in one unit (or units that convert, shown in the first dish's) that is missing: what to buy over all dishes, and each dish's part.</summary>
/// <param name="Amount">What is still missing; null: some.</param>
/// <param name="AtHome">What the stock already covers of it.</param>
public sealed record Need(string Food, string Unit, decimal? Amount, decimal AtHome, IReadOnlyList<NeedDish> Dishes)
{
    /// <summary>What a tick of the dialog posts.</summary>
    public string Key => Food.ToLowerInvariant() + "|" + Quantity.Base(Unit);
}

public sealed record NeedsView(DateOnly Monday, IReadOnlyList<Need> Needs);

/// <param name="Keys">The keys of the chosen needs.</param>
/// <param name="ListId">The list; null or unknown: the first.</param>
public sealed record PutNeedsInput(DateOnly Day, IReadOnlyList<string> Keys, Guid? ListId = null);

/// <summary>A name of a recipe the person sees, to type or pick in the plan dialog.</summary>
public sealed record RecipeName(Guid Id, string Name);

using System.Net;
using System.Text.Json;
using Base.Core;
using Base.Service;
using Cook.Recipes;
using Cook.Shopping;
using Cook.Stock;
using Cook.Week;

namespace Cook.Tests;

public class WeekTests
{
    private static Task<Result<TOut>> Run<TIn, TOut, TService>(AppKit kit, (Guid Id, string Token) person, TIn input) where TService : Service<TIn, TOut> =>
        ShoppingListTests.RunAs<TIn, TOut, TService>(kit, person, input);

    // far ahead: days that are over are not bought for
    private static readonly DateOnly Monday = new(2099, 12, 21);

    private static async Task<Guid> Recipe(AppKit kit, (Guid, string) person, string name, string ingredients, bool isPrivate = false, int servings = 2) =>
        (await Run<RecipeForm, Guid, CreateRecipe>(kit, person, new RecipeForm(name, "", servings.ToString(System.Globalization.CultureInfo.InvariantCulture), "", "", "", ingredients, "", "", false, isPrivate))).Value;

    private static async Task<Guid> Plan(AppKit kit, (Guid, string) person, DateOnly day, Guid? recipe, string? text = null, int? servings = null, int? days = null) =>
        (await Run<PlanInput, Guid, PlanMeal>(kit, person, new PlanInput(day, Slots.Dinner, recipe, text, servings, days))).Value;

    private static async Task<WeekView> Week(AppKit kit, (Guid, string) person, DateOnly day) =>
        (await Run<WeekInput, WeekView, ReadWeek>(kit, person, new WeekInput(day))).Value;

    private static async Task<List<Need>> Needs(AppKit kit, (Guid, string) person, DateOnly day) =>
        [.. (await Run<NeedsInput, NeedsView, ReadShoppingNeeds>(kit, person, new NeedsInput(day))).Value.Needs];

    private static async Task<int> Put(AppKit kit, (Guid, string) person, DateOnly day, IEnumerable<Need> needs) =>
        (await Run<PutNeedsInput, AddResult, PutWeekOnList>(kit, person, new PutNeedsInput(day, needs.Select(n => n.Key).ToList()))).Value.Added;

    private static async Task<List<EntryRow>> List(AppKit kit, (Guid, string) person) =>
        [.. (await Run<ReadListInput, ListView, ReadList>(kit, person, new ReadListInput())).Value.Entries];

    [Fact]
    public async Task A_private_recipes_name_reaches_nobody_else_through_the_week_the_list_or_the_needs()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var b = await kit.AddPersonAsync("Person B", "member");
        var secret = await Recipe(kit, a, "Secret Stew", "200 g Okra", isPrivate: true);
        var meal = await Plan(kit, a, Monday, secret);

        var own = (await Week(kit, a, Monday)).Meals.Single();
        Assert.Equal(("Secret Stew", (Guid?)secret, false), (own.Text, own.RecipeId, own.Private));
        var other = (await Week(kit, b, Monday)).Meals.Single();
        Assert.Equal((null, null, true), (other.Text, other.RecipeId, other.Private));
        // the tools answer what these services answer, written as JSON
        Assert.DoesNotContain("Secret", JsonSerializer.Serialize(await Week(kit, b, Monday)));
        Assert.DoesNotContain(secret.ToString(), JsonSerializer.Serialize(await Week(kit, b, Monday)));
        Assert.Empty(await Needs(kit, b, Monday));
        Assert.Empty((await Run<NeedsInput, NeedsView, ReadShoppingNeeds>(kit, b, new NeedsInput(RecipeId: secret))).Value.Needs);
        Assert.False((await Run<PlanInput, Guid, PlanMeal>(kit, b, new PlanInput(Monday, Slots.Lunch, secret))).Ok);
        // typing the name of another person's recipe makes a free line, never a link to it
        await Plan(kit, b, Monday.AddDays(1), null, "Secret Stew");
        Assert.Null((await Week(kit, b, Monday)).Meals.Single(m => m.Day == Monday.AddDays(1)).RecipeId);

        await Put(kit, a, Monday, await Needs(kit, a, Monday));
        Assert.Equal("Secret Stew", (await List(kit, a)).Single().Recipe);
        Assert.Null((await List(kit, b)).Single().Recipe);

        foreach (var page in new[] { "/woche?tag=2099-12-21", "/woche/essen/" + meal, "/woche/fehlt?tag=2099-12-21", "/liste" })
        {
            var response = await kit.Client.SendAsync(kit.Get(page, b.Token));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain(secret.ToString(), html);
            if (page.StartsWith("/woche/essen", StringComparison.Ordinal) || page == "/liste") Assert.DoesNotContain("Secret Stew", html);
        }
    }

    [Fact]
    public async Task A_cooking_over_the_end_of_a_week_shows_in_both_and_is_bought_once()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var dal = await Recipe(kit, a, "Dal", "200 g Lentils");
        await Plan(kit, a, Monday.AddDays(5), dal, days: 4);
        foreach (var monday in new[] { Monday, Monday.AddDays(7) })
        {
            var meal = (await Week(kit, a, monday)).Meals.Single();
            Assert.Equal((Monday.AddDays(5), 4), (meal.Day, meal.Days));
        }
        Assert.Single(await Needs(kit, a, Monday));
        Assert.Empty(await Needs(kit, a, Monday.AddDays(7)));
        Assert.Empty((await Week(kit, a, Monday.AddDays(14))).Meals);
    }

    [Theory]
    [InlineData("2026-12-31", "2026-12-28", 2026, 53)]
    [InlineData("2027-01-03", "2026-12-28", 2026, 53)]
    [InlineData("2027-01-04", "2027-01-04", 2027, 1)]
    [InlineData("2024-12-30", "2024-12-30", 2025, 1)]
    public void Weeks_are_iso_weeks_over_new_year(string day, string monday, int year, int week)
    {
        var d = DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture);
        var first = Weeks.Monday(d);
        Assert.Equal((monday, year, week), (first.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), Weeks.Year(first), Weeks.Number(first)));
    }

    [Fact]
    public async Task Two_dishes_with_the_same_thing_are_summed_other_units_are_not_and_the_stock_is_taken_off()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var one = await Recipe(kit, a, "One", "200 g Rice\n1 Onion\nSalt");
        var two = await Recipe(kit, a, "Two", "100 g rice\n200 g Onion\n2 Onion");
        await Plan(kit, a, Monday, one, servings: 4);                    // twice the recipe
        await Plan(kit, a, Monday.AddDays(1), two);

        var needs = await Needs(kit, a, Monday);
        Assert.Equal([("Onion", "", 4m), ("Onion", "g", 200m), ("Rice", "g", 500m), ("Salt", "", null)],
            needs.Select(n => (n.Food, n.Unit, n.Amount)).ToArray());

        await Run<PutInput, PutResult, PutInStock>(kit, a, new PutInput("450 g", Name: "Rice"));
        await Run<PutInput, PutResult, PutInStock>(kit, a, new PutInput("1", Name: "Salt"));
        needs = await Needs(kit, a, Monday);
        var rice = needs.Single(n => n.Food == "Rice");
        Assert.Equal((50m, 450m), (rice.Amount, rice.AtHome));
        Assert.DoesNotContain(needs, n => n.Food == "Salt");
    }

    [Fact]
    public async Task Weight_and_volume_convert_in_the_needs_shown_in_the_first_dishs_unit()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        await Plan(kit, a, Monday, await Recipe(kit, a, "One", "500 g Flour\n1,5 l Milk\n200 g Sugar\n1 Pck Yeast\n300 g Rice"));
        await Plan(kit, a, Monday.AddDays(1), await Recipe(kit, a, "Two", "1 kg Rice"));
        await Run<PutInput, PutResult, PutInStock>(kit, a, new PutInput("1 kg", Name: "Flour"));
        await Run<PutInput, PutResult, PutInStock>(kit, a, new PutInput("1000 ml", Name: "Milk"));
        await Run<PutInput, PutResult, PutInStock>(kit, a, new PutInput("1 Pck", Name: "Sugar"));
        await Run<PutInput, PutResult, PutInStock>(kit, a, new PutInput("500 g", Name: "Yeast"));

        var needs = await Needs(kit, a, Monday);
        Assert.Equal([("Milk", "l", 0.5m), ("Rice", "g", 1300m), ("Sugar", "g", 200m), ("Yeast", "Pck", 1m)], needs.Select(n => (n.Food, n.Unit, n.Amount)).ToArray());
        Assert.Equal("rice|g", needs[1].Key);
        Assert.Equal(1m, needs[0].AtHome);

        await Put(kit, a, Monday, needs);
        Assert.Equal(0, await Put(kit, a, Monday, needs));
        Assert.Empty(await Needs(kit, a, Monday));
        Assert.Equal(["0,5 l", "1 Pck", "1000 g", "200 g", "300 g"], (await List(kit, a)).Select(e => e.Amount).Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public async Task Days_that_are_over_are_not_bought_for()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var past = new DateOnly(2024, 1, 1);
        await Plan(kit, a, past, await Recipe(kit, a, "One", "200 g Rice"));
        Assert.Single((await Week(kit, a, past)).Meals);
        Assert.Empty(await Needs(kit, a, past));
    }

    [Fact]
    public async Task Pressing_twice_puts_nothing_there_twice()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        await Plan(kit, a, Monday, await Recipe(kit, a, "One", "200 g Rice"));
        await Plan(kit, a, Monday.AddDays(1), await Recipe(kit, a, "Two", "100 g Rice"));
        var needs = await Needs(kit, a, Monday);
        var both = await Task.WhenAll(Put(kit, a, Monday, needs), Put(kit, a, Monday, needs));
        Assert.Equal(2, both.Sum());
        Assert.Equal(["100 g", "200 g"], (await List(kit, a)).Select(e => e.Amount).Order().ToArray());
        Assert.Empty(await Needs(kit, a, Monday));
    }

    [Fact]
    public async Task A_meal_moves_leaves_and_comes_back()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var meal = await Plan(kit, a, Monday, null, "Leftovers");
        var was = (await Run<MealChange, MealPlace, MoveMeal>(kit, a, new MealChange(meal, Monday.AddDays(2), Slots.Lunch, Version: 1))).Value;
        Assert.Equal(new MealPlace(Monday, Slots.Dinner), was);
        Assert.Equal("meal.changed", (await Run<MealChange, MealPlace, MoveMeal>(kit, a, new MealChange(meal, Monday, Version: 1))).Error!.Code);
        Assert.True((await Run<Guid, None, UnplanMeal>(kit, a, meal)).Ok);
        Assert.Empty((await Week(kit, a, Monday)).Meals);
        Assert.True((await Run<Guid, None, UndoUnplan>(kit, a, meal)).Ok);
        Assert.Equal((Monday.AddDays(2), Slots.Lunch), (await Week(kit, a, Monday)).Meals.Select(m => (m.Day, m.Meal)).Single());
    }

    [Fact]
    public async Task A_viewer_writes_nothing_of_the_week()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var v = await kit.AddPersonAsync("Person V", "viewer");
        var meal = await Plan(kit, a, Monday, await Recipe(kit, a, "One", "200 g Rice"));
        Assert.False((await Run<PlanInput, Guid, PlanMeal>(kit, v, new PlanInput(Monday, Slots.Lunch, Text: "x"))).Ok);
        Assert.False((await Run<MealChange, MealPlace, MoveMeal>(kit, v, new MealChange(meal, Monday.AddDays(1)))).Ok);
        Assert.False((await Run<Guid, None, UnplanMeal>(kit, v, meal)).Ok);
        Assert.False((await Run<PutNeedsInput, AddResult, PutWeekOnList>(kit, v, new PutNeedsInput(Monday, ["rice|g"]))).Ok);
        Assert.Equal(Monday, (await Week(kit, v, Monday)).Meals.Single().Day);
        Assert.Empty(await List(kit, v));
        Assert.Equal(HttpStatusCode.Forbidden, (await kit.Client.SendAsync(kit.Get("/woche/neu", v.Token))).StatusCode);
    }
}

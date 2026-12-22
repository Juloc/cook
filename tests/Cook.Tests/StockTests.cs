using System.Net;
using System.Text.Json;
using Base.Core;
using Base.Service;
using Cook.Recipes;
using Cook.Shopping;
using Cook.Stock;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Cook.Tests;

public class StockTests
{
    private static Task<Result<TOut>> Run<TIn, TOut, TService>(AppKit kit, (Guid Id, string Token) person, TIn input) where TService : Service<TIn, TOut> =>
        ShoppingListTests.RunAs<TIn, TOut, TService>(kit, person, input);

    private static async Task<Guid> Put(AppKit kit, (Guid, string) person, string name, string amount, DateOnly? due = null, bool opened = false) =>
        (await Run<PutInput, PutResult, PutInStock>(kit, person, new PutInput(amount, Name: name, BestBefore: due, Opened: opened))).Value.ThingId;

    private static async Task<StockItem> Thing(AppKit kit, (Guid, string) person, Guid id) =>
        (await Run<StockQuery, StockView, ReadStock>(kit, person, new StockQuery(ThingId: id))).Value.Items.Single();

    private static async Task<UseResult> Use(AppKit kit, (Guid, string) person, Guid thing, string amount) =>
        (await Run<UseInput, UseResult, UseFromStock>(kit, person, new UseInput(thing, amount))).Value;

    private static async Task<List<LowItem>> Low(AppKit kit, (Guid, string) person) =>
        (await Run<LowInput, List<LowItem>, ReadLow>(kit, person, new LowInput(NotOnList: true))).Value;

    private static Task<Result<Guid>> Minimum(AppKit kit, (Guid, string) person, Guid thing, string amount) =>
        Run<MinimumInput, Guid, SetMinimum>(kit, person, new MinimumInput(amount, thing));

    private static DateOnly Day(int days) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(days);

    [Theory]
    [InlineData("6", "6", "")]
    [InlineData("500g", "500", "g")]
    [InlineData("1,5 l", "1.5", "l")]
    [InlineData("3 Rollen", "3", "Rollen")]
    public void A_quantity_is_a_number_and_a_unit(string text, string number, string unit)
    {
        Assert.True(Quantity.TryParse(text, out var n, out var u));
        Assert.Equal((decimal.Parse(number, System.Globalization.CultureInfo.InvariantCulture), unit), (n, u));
    }

    [Fact]
    public async Task Taking_more_than_there_is_stops_at_zero_and_says_so()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var milk = await Put(kit, a, "Milch", "2 l");
        var used = await Use(kit, a, milk, "5 l");
        Assert.Equal((2m, 0m, true), (used.Taken, used.Left, used.Short));
        var after = await Thing(kit, a, milk);
        Assert.True(after.Empty);
        Assert.Equal("0", after.AmountText);
        Assert.Equal(0m, (await Use(kit, a, milk, "1 l")).Taken);
    }

    [Fact]
    public async Task The_opened_lot_goes_first_then_the_one_that_runs_out_first()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var thing = await Put(kit, a, "Joghurt", "4", Day(30));
        await Put(kit, a, "Joghurt", "3", Day(5));
        await Put(kit, a, "Joghurt", "2", Day(60), opened: true);
        Assert.Equal([Day(60), Day(5), Day(30)], (await Thing(kit, a, thing)).Lots.Select(l => l.BestBefore!.Value).ToArray());
        await Use(kit, a, thing, "3");
        var lots = (await Thing(kit, a, thing)).Lots;
        Assert.Equal([(2m, Day(5)), (4m, Day(30))], lots.Select(l => (l.Quantity, l.BestBefore!.Value)).ToArray());
    }

    [Fact]
    public async Task Two_people_taking_at_once_never_go_below_zero()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var b = await kit.AddPersonAsync("Person B", "member");
        var thing = await Put(kit, a, "Eier", "3", Day(10));
        await Put(kit, a, "Eier", "3", Day(20));
        var taken = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Use(kit, i % 2 == 0 ? a : b, thing, "1")));
        Assert.Equal(6m, taken.Sum(t => t.Taken));
        Assert.True((await Thing(kit, a, thing)).Empty);
    }

    [Fact]
    public async Task Units_are_never_mixed()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var thing = await Put(kit, a, "Linsen", "500 g");
        await Put(kit, a, "linsen", "2 Pck");
        await Put(kit, a, "Linsen", "300 g");
        Assert.Equal("800 g + 2 Pck", (await Thing(kit, a, thing)).AmountText);
        var used = await Use(kit, a, thing, "1000 g");
        Assert.Equal(800m, used.Taken);
        Assert.Equal("2 Pck", (await Thing(kit, a, thing)).AmountText);
        // stock in another unit only is not compared with the minimum
        await Minimum(kit, a, thing, "500 g");
        Assert.False((await Thing(kit, a, thing)).Low);
        Assert.Empty(await Low(kit, a));
    }

    [Fact]
    public async Task The_unit_table_is_the_same_in_sql_and_in_code()
    {
        await using var kit = await AppKit.StartAsync();
        string[] units = ["mg", "g", "kg", "ml", "cl", "dl", "l", "KG", "Ml", "L", "Pck", "EL", "tsp", "Rollen", ""];
        await using var cmd = kit.App.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("select unit_base(u), unit_factor(u) from unnest($1::text[]) with ordinality as x(u, n) order by n");
        cmd.Parameters.Add(new NpgsqlParameter { Value = units });
        await using var reader = await cmd.ExecuteReaderAsync();
        var sql = new List<(string, decimal)>();
        while (await reader.ReadAsync()) sql.Add((reader.GetString(0), reader.GetDecimal(1)));
        Assert.Equal(units.Select(u => (Quantity.Base(u), Quantity.Factor(u))).ToList(), sql);
        Assert.Equal(("g", 1000m), (Quantity.Base("Kg"), Quantity.Factor("Kg")));
        Assert.NotEqual(Quantity.Base("Pck"), Quantity.Base("g"));
    }

    [Fact]
    public async Task A_kilo_at_home_is_not_low_covers_the_recipe_and_is_used_by_the_gram()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var flour = await Put(kit, a, "Mehl", "1 kg");
        await Minimum(kit, a, flour, "500 g");
        var thing = await Thing(kit, a, flour);
        Assert.Equal((1000m, false, "1 kg"), (thing.Have!.Value, thing.Low, thing.AmountText));
        Assert.Empty(await Low(kit, a));

        var recipe = (await Run<RecipeForm, Guid, CreateRecipe>(kit, a, new RecipeForm("Bread", "", "2", "", "", "", "500 g Mehl\n2 kg Mehl\n1 Pck Mehl", "", "", false, false))).Value;
        var hints = (await Run<Guid, List<IngredientStock>, ReadRecipeStock>(kit, a, recipe)).Value.OrderBy(h => h.Position).Select(h => h.Have).ToArray();
        Assert.Equal([true, false], hints);      // the packet is not comparable, so it is not named

        var used = await Use(kit, a, flour, "200 g");
        Assert.Equal((200m, 800m, false, "g"), (used.Taken, used.Left, used.Short, used.Unit));
        Assert.Equal("0,8 kg", (await Thing(kit, a, flour)).AmountText);

        // the missing quantity is said in the minimum's unit
        await Minimum(kit, a, flour, "1000 g");
        var low = (await Low(kit, a)).Single();
        Assert.Equal((800m, 200m, "g"), (low.Have, low.Missing, low.Unit));
        Assert.Equal(1, (await Run<AddLowInput, AddResult, AddLowToList>(kit, a, new(flour))).Value.Added);
        Assert.Equal(0, (await Run<AddLowInput, AddResult, AddLowToList>(kit, a, new(flour))).Value.Added);
        Assert.Equal("200 g", (await Run<ReadListInput, ListView, ReadList>(kit, a, new())).Value.Entries.Single().Amount);
    }

    [Fact]
    public async Task Low_is_below_the_minimum_and_on_no_list()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var eggs = await Put(kit, a, "Eier", "2");
        var coffee = (await Run<MinimumInput, Guid, SetMinimum>(kit, a, new MinimumInput("1 Pck", Name: "Kaffee"))).Value;
        await Minimum(kit, a, eggs, "6");
        Assert.Equal(["Eier", "Kaffee"], (await Low(kit, a)).Select(l => l.Name).ToArray());
        Assert.Empty((await Run<ReadListInput, ListView, ReadList>(kit, a, new())).Value.Entries);       // nothing by itself

        var added = (await Run<AddLowInput, AddResult, AddLowToList>(kit, a, new(eggs))).Value;
        Assert.Equal(1, added.Added);
        Assert.Equal("4", (await Run<ReadListInput, ListView, ReadList>(kit, a, new())).Value.Entries.Single().Amount);
        Assert.Equal(["Kaffee"], (await Low(kit, a)).Select(l => l.Name).ToArray());
        Assert.Equal(0, (await Run<AddLowInput, AddResult, AddLowToList>(kit, a, new(eggs))).Value.Added);

        var page = await (await kit.Client.SendAsync(kit.Get("/liste", a.Token))).Content.ReadAsStringAsync();
        Assert.Contains("Kaffee", page);
        await Put(kit, a, "Kaffee", "1 Pck");
        Assert.Empty(await Low(kit, a));
        Assert.NotEqual(Guid.Empty, coffee);
    }

    [Fact]
    public async Task A_viewer_writes_nothing_to_the_stock()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var v = await kit.AddPersonAsync("Viewer", "viewer");
        var thing = await Put(kit, a, "Seife", "1");
        var lot = (await Thing(kit, v, thing)).Lots.Single();
        var place = (await Run<None, List<NamedRow>, ListPlaces>(kit, v, default)).Value.First();

        Assert.False((await Run<PutInput, PutResult, PutInStock>(kit, v, new("1", thing))).Ok);
        Assert.False((await Run<UseInput, UseResult, UseFromStock>(kit, v, new(thing, "1"))).Ok);
        Assert.False((await Run<Guid, None, TakeFromStock>(kit, v, lot.Id)).Ok);
        Assert.False((await Run<Guid, None, DeleteStockThing>(kit, v, thing)).Ok);
        Assert.False((await Minimum(kit, v, thing, "3")).Ok);
        Assert.False((await Run<NameInput, Guid, AddPlace>(kit, v, new("Speicher"))).Ok);
        Assert.False((await Run<NamedInput, None, RenamePlace>(kit, v, new(place.Id, "Speicher"))).Ok);
        Assert.False((await Run<Guid, None, DeletePlace>(kit, v, place.Id)).Ok);
        foreach (var url in new[] { "/vorrat/dazu", "/vorrat/" + thing + "/dazu", "/vorrat/" + thing + "/verbraucht", "/vorrat/" + thing + "/edit", "/vorrat/posten/" + lot.Id, "/settings/places", "/liste/fertig/" + Guid.NewGuid() })
            Assert.Equal(HttpStatusCode.Forbidden, (await kit.Client.SendAsync(kit.Get(url, v.Token))).StatusCode);
        foreach (var url in new[] { "/vorrat", "/vorrat/orte", "/vorrat/" + thing })
        {
            var html = await (await kit.Client.SendAsync(kit.Get(url, v.Token))).Content.ReadAsStringAsync();
            Assert.Contains("Seife", html);
            Assert.DoesNotContain("/vorrat/dazu", html);
            Assert.DoesNotContain("/verbraucht", html);
        }
    }

    [Fact]
    public async Task A_thing_and_a_lot_come_back_and_a_removed_place_keeps_its_lots()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var places = (await Run<None, List<NamedRow>, ListPlaces>(kit, a, default)).Value;
        var cellar = places.Single(p => p.Name == "Keller");
        var thing = (await Run<PutInput, PutResult, PutInStock>(kit, a, new("4", Name: "Batterien", PlaceId: cellar.Id))).Value.ThingId;

        var lot = (await Thing(kit, a, thing)).Lots.Single();
        Assert.True((await Run<Guid, None, TakeFromStock>(kit, a, lot.Id)).Ok);
        Assert.True((await Run<Guid, None, UndoTakeLot>(kit, a, lot.Id)).Ok);
        Assert.True((await Run<Guid, None, DeleteStockThing>(kit, a, thing)).Ok);
        Assert.Empty((await Run<StockQuery, StockView, ReadStock>(kit, a, new())).Value.Items);
        Assert.True((await Run<Guid, None, UndoDeleteStockThing>(kit, a, thing)).Ok);

        Assert.True((await Run<Guid, None, DeletePlace>(kit, a, cellar.Id)).Ok);
        var after = await Thing(kit, a, thing);
        Assert.Equal("4", after.AmountText);
        Assert.Null(after.Lots.Single().PlaceId);
    }

    [Fact]
    public async Task The_stock_pages_by_cursor_in_every_order_and_filters()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        await Put(kit, a, "Apfel", "1", Day(40));
        await Put(kit, a, "Brot", "1", Day(1));
        var empty = await Put(kit, a, "Creme", "1");
        await Use(kit, a, empty, "1");
        foreach (var sort in ReadStock.Sorts)
            foreach (var down in new[] { false, true })
            {
                var names = new List<string>();
                string? after = null;
                do
                {
                    var view = (await Run<StockQuery, StockView, ReadStock>(kit, a, new(Sort: sort, Descending: down, After: after, Limit: 1))).Value;
                    names.AddRange(view.Items.Select(i => i.Name));
                    after = view.Next;
                } while (after is not null);
                Assert.Equal(["Apfel", "Brot", "Creme"], names.Order().ToArray());
            }
        async Task<string[]> With(params string[] states) =>
            (await Run<StockQuery, StockView, ReadStock>(kit, a, new(States: states))).Value.Items.Select(i => i.Name).ToArray();
        Assert.Equal(["Brot"], await With("expiring"));
        Assert.Equal(["Brot", "Creme"], await With("expiring", "empty"));
    }

    [Fact]
    public async Task An_ingredient_of_a_private_recipe_reveals_nothing_to_another_person()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var b = await kit.AddPersonAsync("Person B", "member");
        await Put(kit, a, "Mehl", "500 g");
        await Put(kit, a, "Eier", "1");
        await Put(kit, a, "Milch", "1 l");
        var recipe = (await Run<RecipeForm, Guid, CreateRecipe>(kit, a, new("Geheimtorte", "", "4", "", "", "", "200 g Mehl\n3 Eier\n2 Tassen Milch\n1 Prise Salz", "", "0", false, true))).Value;

        var mine = (await Run<Guid, List<IngredientStock>, ReadRecipeStock>(kit, a, recipe)).Value;
        // enough flour, too few eggs; the milk is in another unit and the salt is not in the stock: no word
        Assert.Equal([(0, true), (1, false)], mine.OrderBy(x => x.Position).Select(x => (x.Position, x.Have)).ToArray());
        var theirs = await Run<Guid, List<IngredientStock>, ReadRecipeStock>(kit, b, recipe);
        Assert.True(!theirs.Ok || theirs.Value.Count == 0);
        Assert.Equal(HttpStatusCode.NotFound, (await kit.Client.SendAsync(kit.Get("/rezepte/" + recipe + "/liste", b.Token))).StatusCode);
        Assert.DoesNotContain("Geheimtorte", JsonSerializer.Serialize((await Run<StockQuery, StockView, ReadStock>(kit, b, new())).Value));
    }

    [Fact]
    public async Task Skipping_the_dialog_leaves_the_list_cleared_and_the_stock_as_it_was_and_bought_things_go_in_once()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        await Run<AddInput, AddResult, AddToList>(kit, a, new([new("2 l Milch"), new("Seife")]));
        foreach (var e in (await Run<ReadListInput, ListView, ReadList>(kit, a, new())).Value.Entries)
            await Run<TickInput, TickResult, Tick>(kit, a, new(e.Id, e.Version));
        var done = (await Run<FinishInput, FinishResult, FinishRun>(kit, a, new())).Value;
        Assert.Equal((2, 2), (done.Cleared, done.ToStock));

        // the dialog is a page that only reads: leaving it ("skip" is a link) changes nothing
        var dialog = await (await kit.Client.SendAsync(kit.Get("/liste/fertig/" + done.RunId, a.Token))).Content.ReadAsStringAsync();
        Assert.Contains("Milch", dialog);
        Assert.Empty((await Run<ReadListInput, ListView, ReadList>(kit, a, new())).Value.Entries);
        Assert.Empty((await Run<StockQuery, StockView, ReadStock>(kit, a, new())).Value.Items);

        var offer = (await Run<Guid, RunOffer, ReadRunOffer>(kit, a, done.RunId)).Value;
        var items = offer.Rows.Select((r, i) => new RunItem(i, r.EntryId, r.Amount, null, null)).ToList();
        Assert.Equal(2, (await Run<RunInput, int, StockRun>(kit, a, new(done.RunId, items))).Value);
        Assert.Equal(0, (await Run<RunInput, int, StockRun>(kit, a, new(done.RunId, items))).Value);
        Assert.Equal(["Milch: 2 l", "Seife: 1"], (await Run<StockQuery, StockView, ReadStock>(kit, a, new())).Value.Items.Select(i => i.Name + ": " + i.AmountText).ToArray());
    }
}

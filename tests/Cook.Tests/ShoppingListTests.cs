using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Base.Core;
using Base.Service;
using Cook.Recipes;
using Cook.Shopping;
using Microsoft.Extensions.DependencyInjection;

namespace Cook.Tests;

public class ShoppingListTests
{
    internal static async Task<Result<TOut>> RunAs<TIn, TOut, TService>(AppKit kit, (Guid Id, string Token) person, TIn input) where TService : Service<TIn, TOut>
    {
        await using var scope = kit.App.Services.CreateAsyncScope();
        var run = scope.ServiceProvider.GetRequiredService<RequestScope>();
        await run.ResolveCallerAsync(person.Token, default);
        return await run.Run(scope.ServiceProvider.GetRequiredService<TService>(), input, default);
    }

    private static Task<Result<AddResult>> Add(AppKit kit, (Guid, string) person, params string[] lines) =>
        RunAs<AddInput, AddResult, AddToList>(kit, person, new AddInput(lines.Select(l => new AddItem(l)).ToList()));

    private static async Task<ListView> Read(AppKit kit, (Guid, string) person) =>
        (await RunAs<ReadListInput, ListView, ReadList>(kit, person, new ReadListInput())).Value;

    [Theory]
    [InlineData("3 Milch", "Milch", "3")]
    [InlineData("200 g Feta", "Feta", "200 g")]
    [InlineData("200g Feta", "Feta", "200 g")]
    [InlineData("3x Eier", "Eier", "3")]
    [InlineData("1,5 l Saft", "Saft", "1,5 l")]
    [InlineData("Brot", "Brot", "")]
    public void A_written_line_is_split(string line, string name, string amount)
    {
        var parsed = ListLines.Parse(line);
        Assert.Equal((name, amount), (parsed.Name, parsed.Amount));
    }

    [Theory]
    [InlineData("200 g", "300 g", "500 g")]
    [InlineData("3", "2", "5")]
    [InlineData("200 g", "1 Pck", "200 g + 1 Pck")]
    [InlineData("200 g + 1 Pck", "1 Pck", "200 g + 2 Pck")]
    [InlineData("", "2", "2")]
    [InlineData("2", "", "2")]
    [InlineData("0,5 l", "1 l", "1,5 l")]
    public void Amounts_of_the_same_unit_are_added(string had, string more, string sum) => Assert.Equal(sum, Amounts.Merge(had, more));

    [Fact]
    public async Task The_same_open_thing_is_merged_and_several_lines_make_several_entries()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var first = (await Add(kit, a, "3 Milch", "200 g Feta", "Brot")).Value;
        Assert.Equal((3, 0), (first.Added, first.Merged));
        var second = (await Add(kit, a, "milch", "100 g Feta", "2 Milch")).Value;
        Assert.Equal((0, 2), (second.Added, second.Merged));
        var rows = (await Read(kit, a)).Entries;
        Assert.Equal(["Brot: ", "Feta: 300 g", "Milch: 5"], rows.Select(r => r.Name + ": " + r.Amount).ToArray());
    }

    [Fact]
    public async Task A_tick_sets_a_state_two_ticks_count_once_and_an_old_one_undoes_nothing()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var b = await kit.AddPersonAsync("Person B", "member");
        await Add(kit, a, "Milch");
        var seen = (await Read(kit, b)).Entries.Single();

        var ticked = (await RunAs<TickInput, TickResult, Tick>(kit, a, new TickInput(seen.Id, seen.Version))).Value;
        Assert.Equal(TickResult.Done, ticked.Result);
        // the other phone ticks the same row on the version it saw before
        var again = (await RunAs<TickInput, TickResult, Tick>(kit, b, new TickInput(seen.Id, seen.Version))).Value;
        Assert.Equal((TickResult.Already, ticked.Version), (again.Result, again.Version));

        // A takes the tick back; B's old tick must not undo that
        Assert.Equal(TickResult.Done, (await RunAs<TickInput, TickResult, Untick>(kit, a, new TickInput(seen.Id, ticked.Version))).Value.Result);
        Assert.Equal(TickResult.Outdated, (await RunAs<TickInput, TickResult, Tick>(kit, b, new TickInput(seen.Id, seen.Version))).Value.Result);
        Assert.False((await Read(kit, a)).Entries.Single().InCart);
    }

    [Fact]
    public async Task A_tick_counts_after_an_edit_and_only_a_newer_tick_or_untick_makes_it_outdated()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        await Add(kit, a, "Milch", "Brot");
        async Task<EntryRow> Row(string name) => (await Read(kit, a)).Entries.Single(e => e.Name == name);
        async Task<string> Set<TService>(Guid id, long version) where TService : Service<TickInput, TickResult> =>
            (await RunAs<TickInput, TickResult, TService>(kit, a, new TickInput(id, version))).Value.Result;

        // somebody changes amount and note; the tick made on the old row still counts
        var old = await Row("Milch");
        await Add(kit, a, "2 Milch");
        Assert.Equal(TickResult.Done, await Set<Tick>(old.Id, old.Version));
        var ticked = await Row("Milch");
        Assert.True(ticked.InCart);

        // only the text changes while it is in the cart: a late untick still works
        Assert.True((await RunAs<EntryChange, None, UpdateEntry>(kit, a, new(ticked.Id, ticked.Version, "Milch", "3", "fresh", null, true))).Ok);
        Assert.Equal(TickResult.Done, await Set<Untick>(ticked.Id, ticked.Version));
        var open = await Row("Milch");

        // unticked after that version: the old tick is outdated
        Assert.Equal(TickResult.Outdated, await Set<Tick>(open.Id, old.Version));

        // ticked again after the version an untick was made on: the late untick is dropped
        Assert.Equal(TickResult.Done, await Set<Tick>(open.Id, open.Version));
        var first = await Row("Milch");
        Assert.Equal(TickResult.Done, await Set<Untick>(first.Id, first.Version));
        Assert.Equal(TickResult.Done, await Set<Tick>(first.Id, (await Row("Milch")).Version));
        Assert.Equal(TickResult.Outdated, await Set<Untick>(first.Id, first.Version));
        Assert.True((await Row("Milch")).InCart);

        // gone
        var bread = await Row("Brot");
        Assert.True((await RunAs<RemoveInput, int, RemoveFromList>(kit, a, new RemoveInput([bread.Id]))).Ok);
        Assert.Equal(TickResult.Outdated, await Set<Tick>(bread.Id, bread.Version));
        Assert.Equal(TickResult.Outdated, await Set<Untick>(bread.Id, bread.Version));
    }

    [Fact]
    public async Task The_cursor_is_in_the_field_only_after_an_add_and_the_settings_can_be_sorted()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        async Task<string> Html(string url) => await (await kit.Client.SendAsync(kit.Get(url, a.Token))).Content.ReadAsStringAsync();
        var list = (await Read(kit, a)).ListId;
        Assert.DoesNotContain("autofocus", await Html("/liste"));
        Assert.Contains("autofocus", await Html("/liste?list=" + list + "&neu=1"));
        var aisles = await Html("/settings/aisles");
        Assert.Contains("value=\"up\"", aisles);
        Assert.Contains("value=\"down\"", aisles);
    }

    [Fact]
    public async Task Shopping_done_clears_the_cart_and_undo_puts_it_back()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        await Add(kit, a, "Milch", "Brot");
        var milk = (await Read(kit, a)).Entries.Single(e => e.Name == "Milch");
        await RunAs<TickInput, TickResult, Tick>(kit, a, new TickInput(milk.Id, milk.Version));
        var done = (await RunAs<FinishInput, FinishResult, FinishRun>(kit, a, new FinishInput())).Value;
        Assert.Equal(1, done.Cleared);
        Assert.Equal(["Brot"], (await Read(kit, a)).Entries.Select(e => e.Name).ToArray());
        Assert.Equal(1, (await RunAs<Guid, int, UndoFinishRun>(kit, a, done.RunId)).Value);
        Assert.True((await Read(kit, a)).Entries.Single(e => e.Name == "Milch").InCart);
    }

    [Fact]
    public async Task A_viewer_reads_and_writes_nothing_through_pages_or_tools()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var v = await kit.AddPersonAsync("Viewer", "viewer");
        await Add(kit, a, "Milch");
        var row = (await Read(kit, v)).Entries.Single();
        var listId = (await Read(kit, v)).ListId;

        Assert.False((await Add(kit, v, "Brot")).Ok);
        Assert.False((await RunAs<TickInput, TickResult, Tick>(kit, v, new TickInput(row.Id, row.Version))).Ok);
        Assert.False((await RunAs<RemoveInput, int, RemoveFromList>(kit, v, new RemoveInput([row.Id]))).Ok);
        Assert.False((await RunAs<NameInput, Guid, AddList>(kit, v, new NameInput("Baumarkt"))).Ok);
        Assert.False((await RunAs<NameInput, Guid, AddAisle>(kit, v, new NameInput("Neu"))).Ok);
        foreach (var url in new[] { "/settings/aisles", "/settings/lists", "/liste/eintrag/" + row.Id })
            Assert.Equal(HttpStatusCode.Forbidden, (await kit.Client.SendAsync(kit.Get(url, v.Token))).StatusCode);

        var page = await (await kit.Client.SendAsync(kit.Get("/liste?list=" + listId, v.Token))).Content.ReadAsStringAsync();
        Assert.Contains("Milch", page);
        Assert.DoesNotContain("name=\"do\"", page);
    }

    [Fact]
    public async Task A_private_recipes_name_never_reaches_another_person()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var b = await kit.AddPersonAsync("Person B", "member");
        var recipe = (await RunAs<RecipeForm, Guid, CreateRecipe>(kit, a, new("Geheimtorte", "", "4", "", "", "", "200 g Mehl\n3 Eier", "", "0", false, true))).Value;
        var added = (await RunAs<RecipeItemsInput, AddResult, AddRecipeToList>(kit, a, new(recipe, null, [0, 1]))).Value;
        Assert.Equal(2, added.Added);
        // pressing twice doubles nothing
        var again = (await RunAs<RecipeItemsInput, AddResult, AddRecipeToList>(kit, a, new(recipe, null, [0, 1]))).Value;
        Assert.Equal((0, 0), (again.Added, again.Merged));
        // B cannot put it on the list, and cannot take it off by its id
        Assert.False((await RunAs<RecipeItemsInput, AddResult, AddRecipeToList>(kit, b, new(recipe, null, [0]))).Ok);
        Assert.False((await RunAs<WithdrawInput, int, WithdrawSource>(kit, b, new(recipe))).Ok);

        Assert.All((await Read(kit, a)).Entries, e => Assert.Equal("Geheimtorte", e.Recipe));
        var forB = await Read(kit, b);
        Assert.Equal(2, forB.Entries.Count);
        Assert.All(forB.Entries, e => Assert.Null(e.Recipe));
        Assert.DoesNotContain("Geheimtorte", JsonSerializer.Serialize(forB));           // what the tool answers
        foreach (var url in new[] { "/liste", "/liste/teil?list=" + forB.ListId })
        {
            var request = kit.Get(url, b.Token);
            request.Headers.Add("X-Base-Part", "1");
            var html = await (await kit.Client.SendAsync(request)).Content.ReadAsStringAsync();
            Assert.Contains("Mehl", html);
            Assert.DoesNotContain("Geheimtorte", html);
        }
        Assert.Contains("Geheimtorte", await (await kit.Client.SendAsync(kit.Get("/liste", a.Token))).Content.ReadAsStringAsync());

        Assert.Equal(2, (await RunAs<WithdrawInput, int, WithdrawSource>(kit, a, new(recipe))).Value);
        Assert.Empty((await Read(kit, a)).Entries);
    }

    [Fact]
    public async Task Removing_an_aisle_keeps_its_things_and_the_last_list_stays()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        await Add(kit, a, "Seife");
        var aisles = (await RunAs<None, List<NamedRow>, ReadAisles>(kit, a, default)).Value;
        var drugstore = aisles.Single(x => x.Name == "Drogerie");
        var row = (await Read(kit, a)).Entries.Single();
        Assert.Null(row.Aisle);
        Assert.True((await RunAs<EntryChange, None, UpdateEntry>(kit, a, new(row.Id, row.Version, "Seife", "2", "", drugstore.Id, false))).Ok);
        Assert.Equal("Drogerie", (await Read(kit, a)).Entries.Single().Aisle);
        Assert.False((await RunAs<EntryChange, None, UpdateEntry>(kit, a, new(row.Id, row.Version, "Seife", "9", "", null, false))).Ok);        // the old version

        Assert.True((await RunAs<Guid, None, DeleteAisle>(kit, a, drugstore.Id)).Ok);
        var after = (await Read(kit, a)).Entries.Single();
        Assert.Equal(("Seife", "2", null), (after.Name, after.Amount, after.Aisle));

        Assert.False((await RunAs<Guid, None, DeleteList>(kit, a, (await Read(kit, a)).ListId)).Ok);
    }
}

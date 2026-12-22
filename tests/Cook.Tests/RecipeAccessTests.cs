using System.Net;
using Base.Core;
using Base.Service;
using Cook.Recipes;
using Microsoft.Extensions.DependencyInjection;

namespace Cook.Tests;

public class RecipeAccessTests
{
    private static RecipeForm Form(string name, bool isPrivate) => new(name, "", "4", "5", "10", "", "200 g Reis\n1 Zwiebel", "Kochen\n\nEssen", "3", false, isPrivate);

    /// <summary>Runs a service as the person with this session, as a page would: the caller is read from the session, then the service checks its permission.</summary>
    private static async Task<Result<TOut>> RunAs<TIn, TOut, TService>(AppKit kit, (Guid Id, string Token) person, TIn input) where TService : Service<TIn, TOut>
    {
        await using var scope = kit.App.Services.CreateAsyncScope();
        var run = scope.ServiceProvider.GetRequiredService<RequestScope>();
        await run.ResolveCallerAsync(person.Token, default);
        return await run.Run(scope.ServiceProvider.GetRequiredService<TService>(), input, default);
    }

    [Fact]
    public async Task A_private_recipe_of_A_is_never_listed_or_readable_for_B()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var b = await kit.AddPersonAsync("Person B", "member");
        var priv = await RunAs<RecipeForm, Guid, CreateRecipe>(kit, a, Form("Geheim", true));
        var shared = await RunAs<RecipeForm, Guid, CreateRecipe>(kit, a, Form("Offen", false));
        Assert.True(priv.Ok && shared.Ok);

        var list = await RunAs<RecipesQuery, Page<RecipeRow>, ReadRecipes>(kit, b, new RecipesQuery());
        Assert.Equal(["Offen"], list.Value.Items.Select(r => r.Name).ToArray());
        Assert.False((await RunAs<Guid, RecipeDetail, ReadRecipe>(kit, b, priv.Value)).Ok);
        Assert.True((await RunAs<Guid, RecipeDetail, ReadRecipe>(kit, b, shared.Value)).Ok);
        Assert.False((await RunAs<RecipeChange, None, UpdateRecipe>(kit, b, new RecipeChange(priv.Value, Form("Mein", false)))).Ok);
        Assert.False((await RunAs<Guid, None, DeleteRecipe>(kit, b, priv.Value)).Ok);

        // A sees both, and the search finds them by an ingredient
        var own = await RunAs<RecipesQuery, Page<RecipeRow>, ReadRecipes>(kit, a, new RecipesQuery(Search: "zwiebel"));
        Assert.Equal(2, own.Value.Items.Count);
    }

    [Fact]
    public async Task A_viewer_cannot_create()
    {
        await using var kit = await AppKit.StartAsync();
        var v = await kit.AddPersonAsync("Viewer", "viewer");
        var result = await RunAs<RecipeForm, Guid, CreateRecipe>(kit, v, Form("Nein", false));
        Assert.False(result.Ok);
    }

    [Fact]
    public async Task B_gets_404_on_every_read_and_write_of_As_private_recipe_also_through_restore()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var b = await kit.AddPersonAsync("Person B", "member");
        var id = (await RunAs<RecipeForm, Guid, CreateRecipe>(kit, a, Form("Geheim", true))).Value;

        async Task AllNotFoundForB()
        {
            AssertNotFound(await RunAs<Guid, RecipeDetail, ReadRecipe>(kit, b, id));
            AssertNotFound(await RunAs<RecipeChange, None, UpdateRecipe>(kit, b, new RecipeChange(id, Form("Mein", false))));
            AssertNotFound(await RunAs<Guid, None, DeleteRecipe>(kit, b, id));
            AssertNotFound(await RunAs<Guid, None, UndoDeleteRecipe>(kit, b, id));
        }

        await AllNotFoundForB();
        AssertNotFound(await RunAs<Guid, string, ReadRecipeName>(kit, b, id));
        foreach (var url in new[] { $"/rezepte/{id}", $"/rezepte/{id}/edit" })
            Assert.Equal(HttpStatusCode.NotFound, (await kit.Client.SendAsync(kit.Get(url, b.Token))).StatusCode);

        // in the bin it is as unreachable as before, and B cannot take it out
        Assert.True((await RunAs<Guid, None, DeleteRecipe>(kit, a, id)).Ok);
        await AllNotFoundForB();
        AssertNotFound(await RunAs<Guid, string, ReadRecipeName>(kit, b, id));

        // A still can, and finds it as it was
        Assert.True((await RunAs<Guid, None, UndoDeleteRecipe>(kit, a, id)).Ok);
        Assert.Equal("Geheim", (await RunAs<Guid, RecipeDetail, ReadRecipe>(kit, a, id)).Value.Name);
    }

    [Fact]
    public async Task A_member_adds_reads_changes_deletes_and_undoes_and_the_pages_show_it()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        var id = (await RunAs<RecipeForm, Guid, CreateRecipe>(kit, a, Form("Suppe", false))).Value;
        var page = await (await kit.Client.SendAsync(kit.Get($"/rezepte/{id}", a.Token))).Content.ReadAsStringAsync();
        Assert.Contains("Suppe", page);
        Assert.Contains("Zwiebel", page);
        Assert.Contains("Essen", page);
        Assert.Contains("Suppe", await (await kit.Client.SendAsync(kit.Get("/", a.Token))).Content.ReadAsStringAsync());

        Assert.True((await RunAs<RecipeChange, None, UpdateRecipe>(kit, a, new RecipeChange(id, Form("Eintopf", false)))).Ok);
        Assert.Equal("Eintopf", (await RunAs<Guid, RecipeDetail, ReadRecipe>(kit, a, id)).Value.Name);

        Assert.True((await RunAs<Guid, None, DeleteRecipe>(kit, a, id)).Ok);
        AssertNotFound(await RunAs<Guid, RecipeDetail, ReadRecipe>(kit, a, id));
        Assert.Empty((await RunAs<RecipesQuery, Page<RecipeRow>, ReadRecipes>(kit, a, new RecipesQuery())).Value.Items);
        Assert.True((await RunAs<Guid, None, UndoDeleteRecipe>(kit, a, id)).Ok);
        Assert.Equal(2, (await RunAs<Guid, RecipeDetail, ReadRecipe>(kit, a, id)).Value.Ingredients.Count);
    }

    [Fact]
    public async Task The_list_filters_by_time_and_sorts_and_pages_by_cursor()
    {
        await using var kit = await AppKit.StartAsync();
        var a = await kit.AddPersonAsync("Person A", "member");
        foreach (var (name, minutes) in new[] { ("Slow", "90"), ("Quick", "20"), ("Unknown", ""), ("Middle", "45") })
            Assert.True((await RunAs<RecipeForm, Guid, CreateRecipe>(kit, a, Form(name, false) with { PrepMin = "", CookMin = minutes })).Ok);

        async Task<List<string>> All(RecipesQuery query)
        {
            var names = new List<string>();
            string? after = null;
            do
            {
                var page = (await RunAs<RecipesQuery, Page<RecipeRow>, ReadRecipes>(kit, a, query with { After = after, Limit = 1 })).Value;
                names.AddRange(page.Items.Select(r => r.Name));
                after = page.Next;
            }
            while (after is not null);
            return names;
        }

        Assert.Equal(["Middle", "Quick", "Slow", "Unknown"], await All(new RecipesQuery()));
        Assert.Equal(["Quick", "Middle", "Slow", "Unknown"], await All(new RecipesQuery(Sort: "time")));
        Assert.Equal(["Slow", "Middle", "Quick", "Unknown"], await All(new RecipesQuery(Sort: "time", Descending: true)));
        Assert.Equal(["Quick"], await All(new RecipesQuery(MaxMinutes: 30)));
        Assert.Equal(["Middle", "Quick"], await All(new RecipesQuery(MaxMinutes: 60)));

        // a cursor of another order is the start of the list, not an error
        var byName = (await RunAs<RecipesQuery, Page<RecipeRow>, ReadRecipes>(kit, a, new RecipesQuery(Limit: 1))).Value;
        var byTime = (await RunAs<RecipesQuery, Page<RecipeRow>, ReadRecipes>(kit, a, new RecipesQuery(After: byName.Next, Limit: 1, Sort: "time"))).Value;
        Assert.Equal("Quick", byTime.Items[0].Name);
    }

    private static void AssertNotFound<T>(Result<T> result)
    {
        Assert.False(result.Ok);
        Assert.Equal(ErrorKind.NotFound, result.Error!.Kind);
    }
}

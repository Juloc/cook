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
}

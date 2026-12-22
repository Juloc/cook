using Base.Accounts;
using Base.Core;
using Base.Data;
using Base.Service;
using Base.Ui;
using Base.Web;

namespace Cook;

/// <summary>
/// The app's own part: its definition (id, name, roles with their permissions, migrations) and the four calls of the base. Everything else (the data sources,
/// the accounts, the door, the guard, the headers, the texts and files) is the base's.
/// </summary>
public static class CookHost
{
    public const string AppIdValue = "cook";

    public static MigrationSet Migrations => MigrationSet.FromAssembly(typeof(CookHost).Assembly, "cook");

    /// <summary>The app's definition. The roles and their permissions are the one table of SEC-03; the role "admin" holds every permission and names none.</summary>
    public static BaseAppOptions Options => new(AppIdValue, "Haushalt", typeof(CookHost).Assembly)
    {
        Migrations = [Migrations],
        Description = new Localized("Household: the recipes of the home, typed in once and found again.", "Haushalt: die Rezepte zu Hause, einmal eingetippt und schnell wiedergefunden."),
        Icon = "fork",
        // black and white (the base mirrors a neutral accent: dark on light, light on dark); the same value as --accent-color in Assets/app.css
        AccentColor = "#1f1f1f",
        // the menu: the list, and the settings at the foot (and in the person menu)
        Places =
        [
            new("/", "nav.recipes", "book", "recipes.read"),
            new("/settings", "settings.title", "sliders", Permissions.Session, Foot: true),
        ],
        Roles =
        [
            new(Roles.Admin, new Localized("Administrator", "Administration")),
            new("member", new Localized("Member", "Mitglied"), ["recipes.read", "recipes.write"]),
            new("viewer", new Localized("Viewer", "Leser"), ["recipes.read"]),
        ],
    };

    /// <summary>
    /// Makes the app. The connection string comes from the setting BASE_DB. <paramref name="configure"/> lets a test change the host (for example the test server); <paramref name="options"/> lets it
    /// change the app's definition (a place of the menu that only some roles may open).
    /// </summary>
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null, Func<BaseAppOptions, BaseAppOptions>? options = null)
    {
        var builder = WebApplication.CreateSlimBuilder(args);
        configure?.Invoke(builder);
        var definition = options is null ? Options : options(Options);
        builder.Services.AddBinPurge("recipes");        // the housekeeping of the bin (decision 484): what went into it more than 30 days ago is removed
        builder.Services.AddScoped<IHintNames, Recipes.RecipeHintNames>();        // the name in the toast of a delete (decision 571): the title, only if the person may read the entry
        builder.AddBase(definition);
        var app = builder.Build();
        app.UseBase();
        app.MapBase();
        return app;
    }

    /// <summary>Brings the schema up to date, writes the setup code to the log while there is no account, then starts.</summary>
    public static async Task StartAsync(WebApplication app)
    {
        await app.StartBaseAsync();
        await app.StartAsync();
    }
}

public static class CookProgram
{
    public static async Task Main(string[] args)
    {
        var app = CookHost.Build(args);
        await CookHost.StartAsync(app);
        await app.WaitForShutdownAsync();
    }
}

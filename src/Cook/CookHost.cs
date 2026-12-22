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
        // the drawn icon set of the app family (Directory.Build.props embeds it: BaseAppIcon)
        AppIcon = "cookbook",
        // black and white (the base mirrors a neutral accent: dark on light, light on dark); the same value as --accent-color in Assets/app.css
        AccentColor = "#1f1f1f",
        // the menu: the shopping list, the recipes, and the settings at the foot (and in the person menu)
        Places =
        [
            new("/liste", "nav.list", "list", "list.read"),
            new("/woche", "nav.week", "calendar", "week.read"),
            new("/vorrat", "nav.stock", "archive", "stock.read"),
            new("/", "nav.recipes", "book", "recipes.read"),
            new("/settings", "settings.title", "sliders", Permissions.Session, Foot: true),
            new("/settings/aisles", "aisles.title", "grid", "list.write", MenuOnly: true, SettingsGroup: "settings.group.household", SubKey: "settings.sub.aisles"),
            new("/settings/lists", "lists.title", "list", "list.write", MenuOnly: true, SettingsGroup: "settings.group.household", SubKey: "settings.sub.lists"),
            new("/settings/places", "places.title", "home", "stock.write", MenuOnly: true, SettingsGroup: "settings.group.household", SubKey: "settings.sub.places"),
        ],
        Roles =
        [
            new(Roles.Admin, new Localized("Administrator", "Administration")),
            new("member", new Localized("Member", "Mitglied"), ["recipes.read", "recipes.write", "list.read", "list.write", "stock.read", "stock.write", "week.read", "week.write"]),
            new("viewer", new Localized("Viewer", "Leser"), ["recipes.read", "list.read", "stock.read", "week.read"]),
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
        builder.Services.AddBinPurge("recipes", "shopping_entries", "shopping_lists", "stock_lots", "meals");        // the housekeeping of the bin (decision 484): what went into it more than 30 days ago is removed
        builder.Services.AddScoped<IHintNames, HintNames>();        // the name in the toast of a delete (decision 571), only if the person may read the thing
        builder.AddBase(definition);
        var app = builder.Build();
        app.UseBase();
        app.MapBase();
        LiveList(app);
        return app;
    }

    /// <summary>
    /// The live stream of the shopping list: after a committed write of the list, or of a recipe (its name stands on rows), every open list is told to ask its rows again. The event names the
    /// region only, never data: each browser asks with its own session and gets what that person may see.
    /// </summary>
    private static void LiveList(WebApplication app)
    {
        app.MapLiveStream("/api/live/list", "list.read", _ => "list");
        var hub = app.Services.GetRequiredService<LiveHub>();
        app.Services.GetRequiredService<WriteNotifier>().Subscribe(done =>
        {
            if (done.Service.Namespace is "Cook.Shopping" or "Cook.Recipes" or "Cook.Stock" or "Cook.Week") hub.PublishRegion("list", "list");
        });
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

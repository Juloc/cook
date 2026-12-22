namespace Cook.Recipes;

public sealed record IngredientRow(decimal? Amount, string Unit, string Food, string Note, string Original);

public sealed record RecipeDetail(Guid Id, string Name, string Description, int Servings, int PrepMin, int CookMin, int TotalMin, string SourceUrl, int Rating, bool Favourite, bool Private,
    int TimesCooked, IReadOnlyList<IngredientRow> Ingredients, IReadOnlyList<string> Steps);

/// <param name="After">The cursor of the previous page. Null, or a text that is no cursor, is the start.</param>
/// <param name="Search">Part of a name or of an ingredient (the food or the line as typed), or null.</param>
/// <param name="FavouritesOnly">Only the favourites.</param>
public sealed record RecipesQuery(string? After = null, int Limit = Base.Core.PageRequest.DefaultLimit, string? Search = null, bool FavouritesOnly = false);

public sealed record RecipeRow(Guid Id, string Name, int TotalMin, int Rating, bool Favourite, bool Private);

public sealed record RecipeChange(Guid Id, RecipeForm Form);

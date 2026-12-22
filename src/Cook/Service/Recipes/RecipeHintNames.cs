using Base.Service;

namespace Cook.Recipes;

/// <summary>The name in the toast of a delete (decision 571), only if the person may see the recipe.</summary>
public sealed class RecipeHintNames(RequestScope scope, ReadRecipeName read) : Base.Ui.IHintNames
{
    public async ValueTask<string?> NameOf(string kind, Guid id, Caller caller, CancellationToken ct)
    {
        if (kind != "recipe") return null;
        var result = await scope.Run(read, id, ct);
        return result.Ok ? result.Value : null;
    }
}

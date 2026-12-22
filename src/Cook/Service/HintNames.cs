using Base.Core;
using Base.Service;
using Cook.Recipes;
using Cook.Shopping;

namespace Cook;

/// <summary>The name in the toast of a delete (decision 571), only if the person may see the thing.</summary>
public sealed class HintNames(RequestScope scope, ReadRecipeName recipe, ReadListName list, Cook.Stock.ReadThingName thing) : Base.Ui.IHintNames
{
    public async ValueTask<string?> NameOf(string kind, Guid id, Caller caller, CancellationToken ct)
    {
        if (kind == "recipe") return await Name(scope.Run(recipe, id, ct));
        if (kind is "thing" or "lot") return await Name(scope.Run(thing, (kind, id), ct));
        return kind is "entry" or "list" ? await Name(scope.Run(list, (kind, id), ct)) : null;
    }

    private static async ValueTask<string?> Name(ValueTask<Result<string>> call) => await call is { Ok: true } r ? r.Value : null;
}

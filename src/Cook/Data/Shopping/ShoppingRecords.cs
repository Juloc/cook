namespace Cook.Shopping;

public sealed record ListInfo(Guid Id, string Name);

/// <summary>One entry as a person sees it. <see cref="Recipe"/> is the name of the recipe it is for, only when the person may see that recipe; else null.</summary>
public sealed record EntryRow(Guid Id, long Version, string Name, string Amount, string Note, string? Aisle, bool InCart, string? AddedBy, string? Recipe);

/// <param name="Lists">All live lists of the household, in order.</param>
/// <param name="ListId">The list the rows belong to (the asked one, else the first).</param>
/// <param name="Entries">Open rows by aisle first, then the cart.</param>
/// <param name="More">True when there are more rows than are answered.</param>
public sealed record ListView(IReadOnlyList<ListInfo> Lists, Guid ListId, IReadOnlyList<EntryRow> Entries, bool More);

/// <param name="ListId">The list; null or unknown: the first list.</param>
public sealed record ReadListInput(Guid? ListId = null);

/// <summary>One thing to put on a list: what was written ("3 Milch") or the name with its amount apart.</summary>
public sealed record AddItem(string Name, string Amount = "", string Note = "");

public sealed record AddInput(IReadOnlyList<AddItem> Items, Guid? ListId = null, Guid? RecipeId = null);

/// <param name="Added">New entries made.</param>
/// <param name="Merged">Entries whose amount grew.</param>
/// <param name="ListId">The list they went to.</param>
public sealed record AddResult(int Added, int Merged, Guid ListId);

public sealed record RecipeItemsInput(Guid RecipeId, Guid? ListId, IReadOnlyList<int> Positions);

/// <param name="Id">The entry.</param>
/// <param name="Version">The row version the tick was made on (as read).</param>
public sealed record TickInput(Guid Id, long Version);

/// <param name="Result">done, already (it was so before) or outdated (ticked or unticked since that version, or gone).</param>
/// <param name="Version">The version of the row now.</param>
public sealed record TickResult(string Result, long Version)
{
    public const string Done = "done", Already = "already", Outdated = "outdated";
}

public sealed record EntryDetail(Guid Id, long Version, Guid ListId, string Name, string Amount, string Note, Guid? AisleId, bool Edible, IReadOnlyList<NamedRow> Aisles);

public sealed record EntryChange(Guid Id, long Version, string Name, string Amount, string Note, Guid? AisleId, bool Edible);

/// <param name="ToStock">How many of the cleared entries have not gone into the stock yet.</param>
public sealed record FinishResult(int Cleared, Guid RunId, int ToStock);

public sealed record NamedInput(Guid Id, string Name);

/// <param name="Up">True: one place up; false: one place down.</param>
public sealed record MoveInput(Guid Id, bool Up);

/// <param name="Ids">The entries to take off.</param>
public sealed record RemoveInput(IReadOnlyList<Guid> Ids);

public sealed record WithdrawInput(Guid RecipeId);

public sealed record FinishInput(Guid? ListId = null);

public sealed record NameInput(string Name);

public sealed record NamedRow(Guid Id, string Name);

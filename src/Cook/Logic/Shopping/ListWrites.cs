using Base.Core;
using Base.Data;

namespace Cook.Shopping;

/// <summary>Writes of the shopping list that take more than one statement; each takes the service's transaction.</summary>
internal static class ListWrites
{
    public const int MaxItems = 100, MaxName = 200, MaxNote = 500;

    /// <summary>The live list asked for, or the first one. Null: the asked list does not exist.</summary>
    public static async ValueTask<Guid?> ListAsync(SqlTx tx, Guid? asked, CancellationToken ct)
    {
        var rows = await tx.QueryAsync("select id from shopping_lists where deleted_at is null and ($1::uuid is null or id = $1) order by position, lower(name) limit 1", r => r.GetGuid(0), ct, asked);
        return rows.Count == 1 ? rows[0] : null;
    }

    /// <summary>
    /// The thing with this name (not by case), made when it is new: a new thing has no aisle ("other") and the unit it was written with; a known one keeps what it has.
    /// The update on conflict locks the row until the commit, so two people adding the same thing at once cannot make two entries of it.
    /// </summary>
    public static async ValueTask<Guid> ThingAsync(SqlTx tx, Guid person, string name, string unit, CancellationToken ct) =>
        (await tx.QueryAsync("insert into things (id, name, unit, created_by) values ($1, $2, $3, $4) on conflict (lower(name)) do update set updated_at = things.updated_at returning id",
            r => r.GetGuid(0), ct, Ids.New(), name, unit, person))[0];

    /// <summary>
    /// Puts the lines on the list. The same open thing from the same source (written by hand, or one recipe) is merged: amounts of one unit are added. Adding a recipe again changes nothing
    /// for a thing that is already there from it (open or in the cart).
    /// </summary>
    public static async ValueTask<AddResult> AddAsync(SqlTx tx, Guid person, Guid listId, IReadOnlyList<ListLine> lines, Guid? recipeId, CancellationToken ct)
    {
        var kind = recipeId is null ? "" : "recipe";
        var merged = new Dictionary<string, ListLine>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
            merged[line.Name] = merged.TryGetValue(line.Name, out var had)
                ? had with { Amount = Amounts.Merge(had.Amount, line.Amount), Note = JoinNotes(had.Note, line.Note) }
                : line;
        int added = 0, grown = 0;
        // the things are locked in the same order by every call, so two adds cannot wait for each other
        foreach (var line in merged.Values.OrderBy(l => l.Name.ToLowerInvariant(), StringComparer.Ordinal))
        {
            var thing = await ThingAsync(tx, person, line.Name, line.Unit, ct);
            var had = await tx.QueryAsync("""
                select id, amount, note from shopping_entries
                where list_id = $1 and thing_id = $2 and deleted_at is null and source_kind = $3 and source_id is not distinct from $4 and ($3 <> '' or ticked_at is null)
                order by (ticked_at is not null), created_at limit 1 for update
                """, r => (Id: r.GetGuid(0), Amount: r.GetString(1), Note: r.GetString(2)), ct, listId, thing, kind, recipeId);
            if (had.Count == 1)
            {
                if (recipeId is not null) continue;
                await tx.ExecAsync("update shopping_entries set amount = $2, note = $3 where id = $1", ct, had[0].Id, Amounts.Merge(had[0].Amount, line.Amount), JoinNotes(had[0].Note, line.Note));
                grown++;
                continue;
            }
            await tx.ExecAsync("insert into shopping_entries (id, list_id, thing_id, amount, note, source_kind, source_id, added_by) values ($1, $2, $3, $4, $5, $6, $7, $8)", ct,
                Ids.New(), listId, thing, line.Amount, line.Note, kind, recipeId, person);
            added++;
        }
        return new AddResult(added, grown, listId);
    }

    private static string JoinNotes(string a, string b)
    {
        if (b.Length == 0 || a.Contains(b, StringComparison.OrdinalIgnoreCase)) return a;
        var text = a.Length == 0 ? b : a + ", " + b;
        return text.Length > MaxNote ? a : text;
    }

    /// <summary>Whether the person may see this recipe (a household recipe or their own private one, not in the bin).</summary>
    public static async ValueTask<bool> MaySeeRecipeAsync(SqlTx tx, Guid person, Guid recipe, CancellationToken ct) =>
        (await tx.QueryAsync("select 1 from recipes where id = $1 and deleted_at is null and (owner is null or owner = $2)", r => r.GetInt32(0), ct, recipe, person)).Count == 1;
}

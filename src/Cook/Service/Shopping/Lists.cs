using System.Text.Json.Nodes;
using Base.Core;
using Base.Service;
using Npgsql;

namespace Cook.Shopping;

/// <summary>The household's lists with their order.</summary>
[Tool]
public sealed class ListLists : Service<None, List<ListInfo>>
{
    public override ServiceInfo Info => new(Op.Read, "list.read");

    protected override async ValueTask<Result<List<ListInfo>>> Run(Call<None> c) =>
        await c.Sql.QueryAsync("select id, name from shopping_lists where deleted_at is null order by position, lower(name) limit 50", r => new ListInfo(r.GetGuid(0), r.GetString(1)), c.Ct);
}

/// <summary>Names of lists and aisles: the checks they share.</summary>
internal static class Names
{
    public const int MaxName = 60, MaxLists = 30, MaxAisles = 100;

    public static (string Name, Validator Check) Clean(string? name)
    {
        var v = new Validator();
        return (v.Text("name", name, MaxName), v);
    }

    public static Error Taken => new(ErrorKind.Invalid, "invalid", "Some fields are not valid.", new Dictionary<string, string> { ["name"] = "taken" });
}

[Tool]
public sealed class AddList : Service<NameInput, Guid>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override Error? Validate(NameInput input) => Names.Clean(input.Name).Check.Error;

    protected override async ValueTask<Result<Guid>> Run(Call<NameInput> c)
    {
        var name = Names.Clean(c.In.Name).Name;
        var rows = await c.Tx.QueryAsync("""
            insert into shopping_lists (id, name, position)
            select $1, $2, coalesce(max(position), 0) + 1 from shopping_lists where deleted_at is null having count(*) < $3
            on conflict do nothing returning id
            """, r => r.GetGuid(0), c.Ct, Ids.New(), name, Names.MaxLists);
        if (rows.Count == 1) return rows[0];
        var taken = await c.Tx.QueryAsync("select 1 from shopping_lists where deleted_at is null and lower(name) = lower($1)", r => r.GetInt32(0), c.Ct, name);
        return taken.Count > 0 ? Names.Taken : Error.Conflict("list.too_many", "There are too many lists.");
    }
}

[Tool]
public sealed class RenameList : Service<NamedInput, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override Error? Validate(NamedInput input) => Names.Clean(input.Name).Check.Error;

    protected override async ValueTask<Result<None>> Run(Call<NamedInput> c)
    {
        var name = Names.Clean(c.In.Name).Name;
        if ((await c.Tx.QueryAsync("select 1 from shopping_lists where deleted_at is null and id <> $1 and lower(name) = lower($2)", r => r.GetInt32(0), c.Ct, c.In.Id, name)).Count > 0) return Names.Taken;
        return await c.Tx.ExecAsync("update shopping_lists set name = $2, updated_at = now() where id = $1 and deleted_at is null", c.Ct, c.In.Id, name) == 1 ? new None() : Error.NotFound();
    }
}

/// <summary>Moves a list to the bin with its entries (30 days). The last list stays.</summary>
[Tool]
public sealed class DeleteList(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write") { Danger = Danger.Dangerous, Restore = typeof(RestoreList) };

    protected override async ValueTask<Result<None>> Run(Call<Guid> c)
    {
        // the live lists are locked, so two deletes at once cannot leave none
        var live = await c.Tx.QueryAsync("select id, name from shopping_lists where deleted_at is null order by id for update", r => new ListInfo(r.GetGuid(0), r.GetString(1)), c.Ct);
        if (live.FirstOrDefault(l => l.Id == c.In) is not { } list) return Error.NotFound();
        if (live.Count == 1) return Error.Conflict("list.last", "The last list stays.");
        await c.Tx.ExecAsync("update shopping_lists set deleted_at = $2 where id = $1", c.Ct, c.In, clock.GetUtcNow());
        c.Archive("shopping_list", c.In.ToString("D"), new JsonObject { ["name"] = list.Name });
        return new None();
    }
}

internal static class ListBin
{
    public static async ValueTask<Result<None>> RestoreAsync(Base.Data.SqlTx tx, Guid id, DateTimeOffset now, CancellationToken ct)
    {
        var row = await tx.QueryAsync("select name from shopping_lists where id = $1 and deleted_at is not null and deleted_at > $2 for update", r => r.GetString(0), ct, id, now - Base.Data.Bin.Keep);
        if (row.Count == 0) return Error.NotFound();
        if ((await tx.QueryAsync("select 1 from shopping_lists where deleted_at is null and lower(name) = lower($1)", r => r.GetInt32(0), ct, row[0])).Count > 0) return Error.Conflict("list.name_taken", "A list with that name exists again.");
        await tx.ExecAsync("update shopping_lists set deleted_at = null where id = $1", ct, id);
        return new None();
    }
}

[NoTool("the person's own Undo")]
public sealed class UndoDeleteList(TimeProvider clock) : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override ValueTask<Result<None>> Run(Call<Guid> c) => ListBin.RestoreAsync(c.Tx, c.In, clock.GetUtcNow(), c.Ct);
}

/// <summary>The restore of "what my AI did" (TOOL-06).</summary>
[NoTool("an AI never restores for itself")]
public sealed class RestoreList(TimeProvider clock) : Service<AiArchived, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override ValueTask<Result<None>> Run(Call<AiArchived> c) =>
        Guid.TryParse(c.In.Id, out var id) ? ListBin.RestoreAsync(c.Tx, id, clock.GetUtcNow(), c.Ct) : ValueTask.FromResult<Result<None>>(Error.NotFound());
}

[NoTool("the order is the household's own taste")]
public sealed class MoveList : Service<MoveInput, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override ValueTask<Result<None>> Run(Call<MoveInput> c) => Order.MoveAsync(c.Tx, "shopping_lists", "where deleted_at is null", c.In, c.Ct);
}

/// <summary>The household's order of rows with a position.</summary>
internal static class Order
{
    /// <summary>Swaps a row with its neighbour and numbers the rows anew. The table and the filter are the code's own words.</summary>
    public static async ValueTask<Result<None>> MoveAsync(Base.Data.SqlTx tx, string table, string filter, MoveInput move, CancellationToken ct)
    {
        var ids = await tx.QueryAsync($"select id from {table} {filter} order by position, lower(name) for update", r => r.GetGuid(0), ct);
        var at = ids.ToList().IndexOf(move.Id);
        if (at < 0) return Error.NotFound();
        var list = ids.ToList();
        var to = move.Up ? at - 1 : at + 1;
        if (to >= 0 && to < list.Count) (list[at], list[to]) = (list[to], list[at]);
        await tx.ExecAsync($"update {table} t set position = o.ord, updated_at = now() from unnest($1::uuid[]) with ordinality as o(id, ord) where t.id = o.id", ct, list.ToArray());
        return new None();
    }
}

[NoTool("the lists are read by list_lists; the aisles are a page of the settings")]
public sealed class ReadAisles : Service<None, List<NamedRow>>
{
    public override ServiceInfo Info => new(Op.Read, "list.write");

    protected override async ValueTask<Result<List<NamedRow>>> Run(Call<None> c) =>
        await c.Sql.QueryAsync("select id, name from aisles order by position, lower(name) limit 200", r => new NamedRow(r.GetGuid(0), r.GetString(1)), c.Ct);
}

[NoTool("the aisles are the household's own settings")]
public sealed class AddAisle : Service<NameInput, Guid>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override Error? Validate(NameInput input) => Names.Clean(input.Name).Check.Error;

    protected override async ValueTask<Result<Guid>> Run(Call<NameInput> c)
    {
        var name = Names.Clean(c.In.Name).Name;
        var rows = await c.Tx.QueryAsync("""
            insert into aisles (id, name, position)
            select $1, $2, coalesce(max(position), 0) + 1 from aisles having count(*) < $3
            on conflict do nothing returning id
            """, r => r.GetGuid(0), c.Ct, Ids.New(), name, Names.MaxAisles);
        if (rows.Count == 1) return rows[0];
        var taken = await c.Tx.QueryAsync("select 1 from aisles where lower(name) = lower($1)", r => r.GetInt32(0), c.Ct, name);
        return taken.Count > 0 ? Names.Taken : Error.Conflict("aisle.too_many", "There are too many aisles.");
    }
}

[NoTool("the aisles are the household's own settings")]
public sealed class RenameAisle : Service<NamedInput, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override Error? Validate(NamedInput input) => Names.Clean(input.Name).Check.Error;

    protected override async ValueTask<Result<None>> Run(Call<NamedInput> c)
    {
        var name = Names.Clean(c.In.Name).Name;
        if ((await c.Tx.QueryAsync("select 1 from aisles where id <> $1 and lower(name) = lower($2)", r => r.GetInt32(0), c.Ct, c.In.Id, name)).Count > 0) return Names.Taken;
        return await c.Tx.ExecAsync("update aisles set name = $2, updated_at = now() where id = $1", c.Ct, c.In.Id, name) == 1 ? new None() : Error.NotFound();
    }
}

[NoTool("the aisles are the household's own settings")]
public sealed class MoveAisle : Service<MoveInput, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write");

    protected override ValueTask<Result<None>> Run(Call<MoveInput> c) => Order.MoveAsync(c.Tx, "aisles", "", c.In, c.Ct);
}

/// <summary>Removes an aisle for good; its things stay and stand under "other" (the foreign key sets their aisle to null).</summary>
[NoTool("the aisles are the household's own settings")]
public sealed class DeleteAisle : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "list.write") { Danger = Danger.Dangerous };

    protected override async ValueTask<Result<None>> Run(Call<Guid> c) =>
        await c.Tx.ExecAsync("delete from aisles where id = $1", c.Ct, c.In) == 1 ? new None() : Error.NotFound();
}

/// <summary>The name of an entry or a list for the toast of a delete (decision 571), live or in the bin.</summary>
[NoTool("the name in a toast after the person's own step")]
public sealed class ReadListName : Service<(string Kind, Guid Id), string>
{
    public override ServiceInfo Info => new(Op.Read, "list.read");

    protected override async ValueTask<Result<string>> Run(Call<(string Kind, Guid Id)> c)
    {
        var sql = c.In.Kind == "list" ? "select name from shopping_lists where id = $1" : "select t.name from shopping_entries e join things t on t.id = e.thing_id where e.id = $1";
        var rows = await c.Sql.QueryAsync(sql, r => r.GetString(0), c.Ct, c.In.Id);
        return rows.Count == 1 ? rows[0] : Error.NotFound();
    }
}

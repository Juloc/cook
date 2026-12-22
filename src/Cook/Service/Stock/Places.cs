using Base.Core;
using Base.Service;
using Cook.Shopping;

namespace Cook.Stock;

[Tool]
public sealed class ListPlaces : Service<None, List<NamedRow>>
{
    public override ServiceInfo Info => new(Op.Read, "stock.read");

    protected override async ValueTask<Result<List<NamedRow>>> Run(Call<None> c) =>
        await c.Sql.QueryAsync("select id, name from places order by position, lower(name) limit 200", r => new NamedRow(r.GetGuid(0), r.GetString(1)), c.Ct);
}

[Tool]
public sealed class AddPlace : Service<NameInput, Guid>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override Error? Validate(NameInput input) => Names.Clean(input.Name).Check.Error;

    protected override async ValueTask<Result<Guid>> Run(Call<NameInput> c)
    {
        var name = Names.Clean(c.In.Name).Name;
        var rows = await c.Tx.QueryAsync("""
            insert into places (id, name, position)
            select $1, $2, coalesce(max(position), 0) + 1 from places having count(*) < $3
            on conflict do nothing returning id
            """, r => r.GetGuid(0), c.Ct, Ids.New(), name, Names.MaxAisles);
        if (rows.Count == 1) return rows[0];
        var taken = await c.Tx.QueryAsync("select 1 from places where lower(name) = lower($1)", r => r.GetInt32(0), c.Ct, name);
        return taken.Count > 0 ? Names.Taken : Error.Conflict("place.too_many", "There are too many places.");
    }
}

[Tool]
public sealed class RenamePlace : Service<NamedInput, None>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override Error? Validate(NamedInput input) => Names.Clean(input.Name).Check.Error;

    protected override async ValueTask<Result<None>> Run(Call<NamedInput> c)
    {
        var name = Names.Clean(c.In.Name).Name;
        if ((await c.Tx.QueryAsync("select 1 from places where id <> $1 and lower(name) = lower($2)", r => r.GetInt32(0), c.Ct, c.In.Id, name)).Count > 0) return Names.Taken;
        return await c.Tx.ExecAsync("update places set name = $2, updated_at = now() where id = $1", c.Ct, c.In.Id, name) == 1 ? new None() : Error.NotFound();
    }
}

[NoTool("the order is the household's own taste")]
public sealed class MovePlace : Service<MoveInput, None>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write");

    protected override ValueTask<Result<None>> Run(Call<MoveInput> c) => Order.MoveAsync(c.Tx, "places", "", c.In, c.Ct);
}

/// <summary>Removes a place for good; what lay there stays and has no place (the foreign keys set it to null).</summary>
[Tool]
public sealed class DeletePlace : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "stock.write") { Danger = Danger.Dangerous, NoUndo = true };

    protected override async ValueTask<Result<None>> Run(Call<Guid> c) =>
        await c.Tx.ExecAsync("delete from places where id = $1", c.Ct, c.In) == 1 ? new None() : Error.NotFound();
}

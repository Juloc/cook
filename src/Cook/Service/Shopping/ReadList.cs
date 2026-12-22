using Base.Core;
using Base.Service;

namespace Cook.Shopping;

/// <summary>
/// The household's lists and the entries of one of them, open rows by aisle first, then the cart. The name of a recipe an entry is for stands only for a person who may see that recipe:
/// another person's private recipe shows no source at all (DATA-01, DATA-03). Two statements.
/// </summary>
[Tool(Main = true)]
public sealed class ReadList : Service<ReadListInput, ListView>
{
    /// <summary>A shopping list is read whole; more rows than this are counted as "more".</summary>
    public const int MaxRows = 150;

    public override ServiceInfo Info => new(Op.Read, "list.read");

    private const string Sql = """
        select e.id, e.version, t.name, e.amount, e.note, a.name, e.ticked_at is not null, u.name, r.name
        from shopping_entries e
        join things t on t.id = e.thing_id
        left join aisles a on a.id = t.aisle_id
        left join users u on u.id = e.added_by
        left join recipes r on e.source_kind = 'recipe' and r.id = e.source_id and r.deleted_at is null and (r.owner is null or r.owner = $2)
        where e.deleted_at is null and e.list_id = $1
        order by (e.ticked_at is not null), a.position nulls last, lower(a.name), lower(t.name), e.created_at, e.id
        limit $3
        """;

    protected override async ValueTask<Result<ListView>> Run(Call<ReadListInput> c)
    {
        var lists = await c.Sql.QueryAsync("select id, name from shopping_lists where deleted_at is null order by position, lower(name) limit 50", r => new ListInfo(r.GetGuid(0), r.GetString(1)), c.Ct);
        if (lists.Count == 0) return Error.NotFound();
        var id = lists.FirstOrDefault(l => l.Id == c.In.ListId)?.Id ?? lists[0].Id;
        var rows = await c.Sql.QueryAsync(Sql, r => new EntryRow(r.GetGuid(0), r.GetInt64(1), r.GetString(2), r.GetString(3), r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), r.GetBoolean(6),
            r.IsDBNull(7) ? null : r.GetString(7), r.IsDBNull(8) ? null : r.GetString(8)), c.Ct, id, c.UserId, MaxRows + 1);
        var more = rows.Count > MaxRows;
        return new ListView(lists, id, more ? rows.Take(MaxRows).ToList() : rows, more);
    }
}

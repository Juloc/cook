using Base.Ui;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>What the two pages of the stock share: the filter in the address (both forms of the page take the same), the state tag of a thing and the words of its date.</summary>
internal sealed record StockFilter(string Search, IReadOnlyList<Guid> Places, IReadOnlyList<string> States)
{
    public static StockFilter Read(PageContext c)
    {
        var search = (c.Query("q") ?? "").Trim();
        if (search.Length > 100) search = search[..100];
        var places = c.QueryAll("place").Select(p => Guid.TryParse(p, out var id) ? id : Guid.Empty).Where(p => p != Guid.Empty).Distinct().Take(50).ToList();
        var states = c.QueryAll("state").Where(ReadStock.States.Contains).Distinct().ToList();
        return new StockFilter(search, places, states);
    }

    public bool Active => Search.Length > 0 || Places.Count > 0 || States.Count > 0;

    public StockQuery Query(string? sort, bool descending, string? after, int limit) =>
        new(Search.Length == 0 ? null : Search, Places, States, sort, descending, after, limit);

    /// <summary>The address of one of the two pages with this filter and more parts.</summary>
    public string Address(string path, params string?[] more)
    {
        var parts = new List<string>(8);
        if (Search.Length > 0) parts.Add("q=" + Uri.EscapeDataString(Search));
        parts.AddRange(Places.Select(p => "place=" + p.ToString("D")));
        parts.AddRange(States.Select(s => "state=" + s));
        parts.AddRange(more.OfType<string>());
        return parts.Count == 0 ? path : path + "?" + string.Join('&', parts);
    }

    public FilterBar Bar(string path, IReadOnlyList<NamedRow> places, IReadOnlyList<(string, string)> keep) =>
        new("stock.filter", path,
        [
            FilterItem.Multi("place", "stock.place", [.. places.Select(p => new CheckRow(p.Id.ToString("D"), null, Places.Contains(p.Id), p.Name))]),
            FilterItem.Multi("state", "stock.col.state", [.. ReadStock.States.Select(s => new CheckRow(s, "stock.state." + s, States.Contains(s)))]),
        ])
        { SearchValue = Search, SearchPlaceholderKey = "stock.search", Keep = keep };
}

internal static class StockTags
{
    /// <summary>One word for a thing: empty before low before running out before frozen.</summary>
    public static (string Kind, string Key) Of(StockItem i) =>
        i.Empty ? ("blocked", "stock.state.empty") : i.Low ? ("warn", "stock.state.low") : i.Expiring ? ("waiting", "stock.state.expiring")
        : i.Frozen ? ("hidden", "stock.state.frozen") : ("ok", "stock.state.ok");

    public static StateTag Tag(StockItem i)
    {
        var (kind, key) = Of(i);
        return new StateTag(kind) { TextKey = key, Icon = i.Frozen && kind == "hidden" ? Ic.Info : null };
    }

    public static void Write(ref Html h, StockItem i) => Tag(i).Write(ref h);

    /// <summary>The names of the places where the thing lies now; without any, its usual place.</summary>
    public static string Places(StockItem i)
    {
        var names = i.Lots.Where(l => l.Place is not null && l.Quantity > 0).Select(l => l.Place!).Distinct().ToList();
        return names.Count > 0 ? string.Join(", ", names) : i.UsualPlace ?? "";
    }

    public static void AtLeast(ref Html h, StockItem i)
    {
        if (i.Minimum is not null) new Say("stock.at_least", ("n", i.MinimumText)).Write(ref h);
    }
}

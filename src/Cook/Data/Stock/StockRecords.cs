using Cook.Shopping;

namespace Cook.Stock;

/// <summary>One lot: what lies somewhere with one unit and one date.</summary>
public sealed record LotRow(Guid Id, long Version, decimal Quantity, string Unit, Guid? PlaceId, string? Place, DateOnly? BestBefore, DateOnly? OpenedOn, DateOnly? FrozenOn);

/// <summary>The sum of the lots of one unit.</summary>
public sealed record StockAmount(decimal Quantity, string Unit);

/// <summary>
/// One thing of the stock. <see cref="Lots"/> stand in the order they are used (opened first, then the earliest best before). <see cref="Have"/> is what there is in the unit of the least quantity;
/// null when there is stock only in units that do not convert to it (then nothing is compared).
/// </summary>
public sealed record StockItem(Guid Id, string Name, bool Edible, Guid? AisleId, string? Aisle, Guid? PlaceId, string? UsualPlace, Guid? ProposedPlaceId, decimal? Minimum, string MinUnit, decimal? Have,
    IReadOnlyList<LotRow> Lots, DateOnly? BestBefore, bool Empty, bool Low, bool Expiring, bool Frozen, bool OnList)
{
    /// <summary>The sums per unit, in the order the units first appear.</summary>
    public IReadOnlyList<StockAmount> Amounts =>
        Lots.Where(l => l.Quantity > 0).GroupBy(l => l.Unit.ToLowerInvariant()).Select(g => new StockAmount(g.Sum(l => l.Quantity), g.First().Unit)).ToList();

    /// <summary>"500 g + 2 Pck"; "0" when there is none.</summary>
    public string AmountText => Amounts.Count == 0 ? "0" : string.Join(" + ", Amounts.Select(a => Quantity.Text(a.Quantity, a.Unit)));

    public string MinimumText => Minimum is { } m ? Quantity.Text(m, MinUnit) : "";
}

/// <param name="Places">Only things that lie in one of these places; none: all.</param>
/// <param name="States">Only things with one of these states: low, empty, expiring, frozen; none: all.</param>
public sealed record StockQuery(string? Search = null, IReadOnlyList<Guid>? Places = null, IReadOnlyList<string>? States = null, string? Sort = null, bool Descending = false,
    string? After = null, int Limit = 50, Guid? ThingId = null);

public sealed record StockView(IReadOnlyList<StockItem> Items, string? Next, IReadOnlyList<NamedRow> Places);

public sealed record ExpiringInput(int Days = 7);

public sealed record ExpiringLot(Guid LotId, Guid ThingId, string Name, decimal Quantity, string Unit, string? Place, DateOnly BestBefore);

/// <param name="NotOnList">Only those that are on no shopping list yet.</param>
public sealed record LowInput(bool NotOnList = false);

public sealed record LowItem(Guid ThingId, string Name, decimal Have, decimal Minimum, string Unit, bool OnList)
{
    public decimal Missing => Minimum - Have;
}

/// <param name="Amount">"6", "500 g", "1,5 l"; several units as "200 g + 1 Pck". Empty: 1.</param>
/// <param name="ThingId">The thing; else <paramref name="Name"/>.</param>
/// <param name="PlaceId">Null: the place proposed from last time; all zeros: no place.</param>
public sealed record PutInput(string Amount = "", Guid? ThingId = null, string? Name = null, Guid? PlaceId = null, DateOnly? BestBefore = null, bool Opened = false, bool Frozen = false);

public sealed record PutResult(Guid ThingId, string Name, int Lots);

/// <param name="Amount">"2", "200 g": one unit.</param>
public sealed record UseInput(Guid ThingId, string Amount);

/// <param name="Taken">What was taken; less than asked when there was not that much.</param>
/// <param name="Left">What is left in that unit.</param>
public sealed record UseResult(Guid ThingId, string Name, decimal Asked, decimal Taken, decimal Left, string Unit)
{
    public bool Short => Taken < Asked;
}

public sealed record LotDetail(LotRow Lot, Guid ThingId, string Name, IReadOnlyList<NamedRow> Places);

public sealed record LotChange(Guid Id, long Version, string Amount, Guid? PlaceId, DateOnly? BestBefore, bool Opened, bool Frozen);

/// <param name="Amount">The least quantity ("6", "500 g"); empty: no minimum.</param>
public sealed record MinimumInput(string Amount, Guid? ThingId = null, string? Name = null);

public sealed record ThingChange(Guid Id, string Name, Guid? PlaceId, string Minimum, Guid? AisleId, bool Edible);

public sealed record AddLowInput(Guid ThingId, Guid? ListId = null);

public sealed record OfferRow(Guid EntryId, string Name, string Amount, Guid? PlaceId);

public sealed record RunOffer(IReadOnlyList<OfferRow> Rows, IReadOnlyList<NamedRow> Places);

public sealed record IngredientStock(int Position, bool Have);

/// <param name="Row">The row of the dialog, to name the field that is wrong.</param>
public sealed record RunItem(int Row, Guid EntryId, string Amount, Guid? PlaceId, DateOnly? BestBefore);

public sealed record RunInput(Guid RunId, IReadOnlyList<RunItem> Items);

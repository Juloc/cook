using System.Globalization;
using Base.Core;
using Base.Ui;
using Cook.Shopping;

namespace Cook.Stock;

/// <summary>The fields the dialogs of the stock share.</summary>
internal static class StockForms
{
    public static string Id(Guid? id) => (id ?? Guid.Empty).ToString("D");

    public static FormSelect Place(string name, string labelKey, FormState state, IReadOnlyList<NamedRow> places, Guid? chosen) =>
        new(name, labelKey, state, [new Choice(Guid.Empty.ToString("D"), "stock.no_place"), .. places.Select(p => new Choice(p.Id.ToString("D"), "", Text: p.Name))], Id(chosen));

    public static FormControl Date(string name, FormState state, DateOnly? start) =>
        new(name, "stock.best_before", state, ControlKind.Date, start: start?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "");

    public static FormControl Amount(FormState state, string start, string name = "amount") =>
        new FormControl(name, "list.amount", state, maxLength: 100, start: start).Hints("off");

    /// <summary>The place as posted: all zeros is "no place"; a form without the field says nothing.</summary>
    public static Guid? Posted(FormData form, string name) => Guid.TryParse(form.Get(name), out var id) ? id : null;

    /// <summary>A day as posted; an empty field is no day. False: not a day.</summary>
    public static bool Day(FormData form, string name, out DateOnly? day)
    {
        day = null;
        var text = form.Get(name);
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return false;
        day = d;
        return true;
    }

    public static PageResult BadDay(string name) =>
        PageResult.From(new Error(ErrorKind.Invalid, "invalid", "Some fields are not valid.", new Dictionary<string, string> { [name] = Validator.NotValid }));

    /// <summary>The fields of "add to the stock"; the name only for a thing that is not chosen yet.</summary>
    public static IEnumerable<IComponent> PutFields(FormState state, bool name, IReadOnlyList<NamedRow> places, Guid? proposed, string amount)
    {
        if (name) yield return new FormControl("name", "list.name", state, maxLength: ListWrites.MaxName).Required().Hints("off");
        yield return Amount(state, amount).Hint("stock.amount.hint");
        yield return Place("place", "stock.place", state, places, proposed);
        yield return Date("bestBefore", state, null);
        yield return new FormCheck("opened", "stock.opened", state);
        yield return new FormCheck("frozen", "stock.state.frozen", state);
    }

    public static async ValueTask<PageResult> Put(PageContext c, FormData form, PutInStock put, Guid? thing, string back)
    {
        if (!Day(form, "bestBefore", out var due)) return BadDay("bestBefore");
        var result = await c.Run(put, new PutInput(form.Get("amount"), thing, thing is null ? form.Get("name") : null, Posted(form, "place"), due, form.Get("opened") == "1", form.Get("frozen") == "1"));
        return result.Ok ? PageResult.Redirect(back, "hint.stock_added", item: new HintItem("thing", result.Value.ThingId)) : PageResult.From(result.Error!);
    }
}

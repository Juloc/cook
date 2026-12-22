using System.Globalization;
using Base.Ui;
using Cook.Shopping;

namespace Cook.Week;

/// <summary>The addresses and words the pages of the week share.</summary>
internal static class WeekWords
{
    public static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static DateOnly? Day(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && Weeks.Valid(d) ? d : null;

    public static string Address(DateOnly day) => "/woche?tag=" + Iso(Weeks.Monday(day));

    public static string Weekday(DateOnly day) => "fmt.weekday." + (((int)day.DayOfWeek + 6) % 7 + 1).ToString(CultureInfo.InvariantCulture);

    public static string Name(string meal) => "week.meal." + meal;

    public static Choice[] Meals => [.. Slots.All.Select(s => new Choice(s, Name(s)))];
}

/// <summary>
/// The week: one card for each day, side by side on a computer and one below the other on a phone. Each card has lunch and dinner, breakfast and
/// "other" only when used; an empty lunch or dinner is a quiet plus. A cooking that covers several days is named once with how far it reaches, the later days say which of its days they are.
/// </summary>
[Page("/woche", "week.read")]
[Budget(Trips = 6)]        // the week, and for a person who may write the list what is still missing of it (recipes, stock, lists)
public sealed class WeekPage(ReadWeek read, ReadShoppingNeeds needs) : Page
{
    private WeekView _week = new(default, 0, 0, default, []);
    private bool _canPlan;
    private int _missing;

    public override async ValueTask Load(PageContext c)
    {
        _canPlan = c.Allows("week.write");
        var result = await c.Run(read, new WeekInput(WeekWords.Day(c.Query("tag"))));
        if (!result.Ok) { c.Fail(result.Error!); return; }
        _week = result.Value;
        if (!c.Allows("list.write") || !_week.Meals.Any(m => m.RecipeId is not null && m.Day >= _week.Monday)) return;
        var missing = await c.Run(needs, new NeedsInput(_week.Monday));
        if (!missing.Ok) { c.Fail(missing.Error!); return; }
        _missing = missing.Value.Needs.Count;
    }

    public override void Define(PageBody page)
    {
        page.Title("week.title");
        var monday = _week.Monday;
        page.Add(new Stepper(_week));
        page.Add(new PanelRow([.. Enumerable.Range(0, 7).Select(i => (1, (IComponent)DayCard(monday.AddDays(i))))]));

        List<IComponent> actions = [];
        if (_canPlan)
        {
            var day = _week.Today >= monday && _week.Today <= monday.AddDays(6) ? _week.Today : monday;
            actions.Add(new LinkButton("/woche/neu?tag=" + WeekWords.Iso(day), "week.plan", ButtonKind.Primary) { IconName = Ic.Plus, Dialog = true });
        }
        if (_missing > 0)
            actions.Add(new LinkButton("/woche/fehlt?tag=" + WeekWords.Iso(monday), "week.missing", _canPlan ? ButtonKind.Quiet : ButtonKind.Primary)
            { IconName = Ic.List, Dialog = true, Words = [("n", _missing.ToString(CultureInfo.InvariantCulture))] });
        if (actions.Count > 0) page.Add(new ActionBar(null, null, [.. actions]));
    }

    private Card DayCard(DateOnly day)
    {
        var today = day == _week.Today;
        var head = new El(Tag.H2, new DayName(day, today));
        List<IComponent> parts = [head];
        foreach (var meal in Slots.All)
        {
            var here = _week.Meals.Where(m => m.Meal == meal && m.Covers(day)).ToList();
            if (here.Count > 0)
                parts.Add(new RowList(here.Select(m => Row(m, day)).ToArray()) { Variant = ListVariant.Dense });
            else if (meal is Slots.Lunch or Slots.Dinner)
                parts.Add(_canPlan
                    ? new LinkButton("/woche/neu?tag=" + WeekWords.Iso(day) + "&mahlzeit=" + meal, WeekWords.Name(meal), ButtonKind.Quiet) { IconName = Ic.Plus, Dialog = true, Mini = true }
                    : new El(Tag.P, new Say(WeekWords.Name(meal) + ".none")));
        }
        return new Card(null, [.. parts]) { Id = "tag-" + WeekWords.Iso(day) };
    }

    private IComponent Row(MealRow m, DateOnly day)
    {
        IComponent title = m.Text is { } text ? new Text(text) : new Say(m.Private ? "week.private" : "week.binned");
        var href = _canPlan ? "/woche/essen/" + m.Id.ToString("D") : m.RecipeId is { } recipe ? "/rezepte/" + recipe.ToString("D") : null;
        return new ListRow(null, title, new MealLine(m, day)) { Href = href };
    }

    /// <summary>"Mo 21." and, for today, a mark.</summary>
    private sealed class DayName(DateOnly day, bool today) : IComponent
    {
        public void Write(ref Html h)
        {
            h.T(WeekWords.Weekday(day)); h.Text(" "); h.Number(day.Day); h.Text(".");
            if (!today) return;
            h.Text(" ");
            new Badge("day.today", BadgeKind.Neutral).Write(ref h);
        }
    }

    /// <summary>The meal of the day with the servings and how far the cooking reaches, or which of its days this is.</summary>
    private sealed class MealLine(MealRow m, DateOnly day) : IComponent
    {
        public void Write(ref Html h)
        {
            h.T(WeekWords.Name(m.Meal));
            h.Text(" · ");
            if (day > m.Day) { h.T("week.day_of", ("n", N(day.DayNumber - m.Day.DayNumber + 1)), ("days", N(m.Days))); return; }
            h.Plural("week.servings", m.Servings);
            if (m.Days > 1) { h.Text(", "); h.T("week.until", ("day", h.Plain(WeekWords.Weekday(m.LastDay)))); }
        }

        private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The week before, the shown week with its days, the week after, and the way back to this week.</summary>
    private sealed class Stepper(WeekView week) : IComponent
    {
        private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);

        public void Write(ref Html h)
        {
            var monday = week.Monday;
            new El(Tag.Div,
                new LinkButton(WeekWords.Address(monday.AddDays(-7)), "week.previous", ButtonKind.Quiet) { IconName = Ic.Left, IconOnly = true },
                new El(Tag.B, new Label(week)),
                new LinkButton(WeekWords.Address(monday.AddDays(7)), "week.next", ButtonKind.Quiet) { IconName = Ic.Right, IconOnly = true },
                week.Today >= monday && week.Today <= monday.AddDays(6) ? new El(Tag.Span) : new LinkButton("/woche", "week.current", ButtonKind.Quiet) { Mini = true })
                .Class("cluster").Write(ref h);
        }

        private sealed class Label(WeekView week) : IComponent
        {
            public void Write(ref Html h)
            {
                var (first, last) = (week.Monday, week.Monday.AddDays(6));
                h.T("week.label", ("n", N(week.Week)), ("d1", N(first.Day)), ("m1", N(first.Month)), ("d2", N(last.Day)), ("m2", N(last.Month)));
            }
        }
    }
}

/// <summary>The missing ingredients of the shown week, ticked; the ticked ones go on the list with their dish.</summary>
[Page("/woche/fehlt", "list.write", MaxBody = 65536)]
[Budget(Trips = 6)]        // the missing things and the lists
public sealed class WeekNeedsPage(ReadShoppingNeeds needs, ListLists lists, PutWeekOnList put) : Page
{
    private NeedsView _view = new(default, []);
    private IReadOnlyList<ListInfo> _lists = [];

    public override async ValueTask Load(PageContext c)
    {
        var missing = await c.Run(needs, new NeedsInput(WeekWords.Day(c.Query("tag"))));
        if (!missing.Ok) { c.Fail(missing.Error!); return; }
        _view = missing.Value;
        var l = await c.Run(lists, default);
        if (!l.Ok) { c.Fail(l.Error!); return; }
        _lists = l.Value;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        var day = WeekWords.Day(c.Query("tag")) ?? default;
        Guid? list = Guid.TryParse(form.Get("list"), out var l) ? l : null;
        var result = await c.Run(put, new PutNeedsInput(day, form.GetAll("needs").ToList(), list));
        return result.Ok ? PageResult.Redirect(WeekWords.Address(day), "hint.to_list", [("n", result.Value.Added)]) : PageResult.From(result.Error!);
    }

    public override void Define(PageBody page)
    {
        var back = WeekWords.Address(_view.Monday);
        var action = "/woche/fehlt?tag=" + WeekWords.Iso(_view.Monday);
        page.Title("week.missing.title");
        if (_view.Needs.Count == 0)
        {
            page.AddDialog(new DialogCard("week.missing.title", back, [new EmptyState(Ic.CheckCircle, "week.missing.none") { Compact = true }], [],
                [new LinkButton(back, "common.close", ButtonKind.Neutral) { IconName = Ic.X }]));
            return;
        }
        var rows = _view.Needs.Select(n => new CheckRow(n.Key, null, true, Label(n))).ToArray();
        page.AddDialog(new FormDialog<NeedsView>("week.missing.title", action, back, _view, _ =>
        {
            List<IComponent> fields = [new CheckList("needs", "list.from_recipe.pick", Form, rows)];
            if (_lists.Count > 1)
                fields.Add(new FormSelect("list", "list.choose", Form, [.. _lists.Select(x => new Choice(x.Id.ToString("D"), "", Text: x.Name))], _lists[0].Id.ToString("D")));
            return fields;
        }) { SubmitKey = "list.add", SubmitIcon = Ic.Plus });
    }

    private const int MaxDishes = 2;        // more are counted ("+3"), so a row stays short on a phone

    private static string Label(Need n)
    {
        var amount = ListLines.AmountText(n.Amount, n.Unit);
        var what = amount.Length == 0 ? n.Food : amount + " " + n.Food;
        var dishes = string.Join(", ", n.Dishes.Take(MaxDishes).Select(d => d.Recipe));
        return what + " · " + (n.Dishes.Count > MaxDishes ? dishes + " +" + (n.Dishes.Count - MaxDishes).ToString(CultureInfo.InvariantCulture) : dishes);
    }
}

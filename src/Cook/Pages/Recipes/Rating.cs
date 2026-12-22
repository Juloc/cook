using System.Globalization;
using Base.Ui;

namespace Cook.Recipes;

/// <summary>A rating as one base badge: the star and the number, read out as "4 of 5 stars". Nothing for no rating.</summary>
internal static class Rating
{
    public static Badge Badge(int stars) => Base.Ui.Badge.Of(new Content(stars));

    private sealed class Content(int stars) : IComponent
    {
        public void Write(ref Html h)
        {
            var n = stars.ToString(CultureInfo.InvariantCulture);
            Icon.Write(ref h, Ic.Star);
            h.Open(Tag.Span); h.Set(Attr.Role, "img"); h.Set(Attr.AriaLabel, h.Plain("recipes.stars_of").Replace("{n}", n, StringComparison.Ordinal));
            h.Text(n);
            h.Close(Tag.Span);
        }
    }
}

using System.Globalization;
using Base.Ui;

namespace Cook.Recipes;

/// <summary>Five small stars, the first <c>n</c> filled; the words for a screen reader come from the count.</summary>
internal static class Stars
{
    public static void Write(ref Html h, int n)
    {
        h.Open(Tag.Span); h.Set(Attr.Role, "img"); h.Set(Attr.AriaLabel, n.ToString(CultureInfo.InvariantCulture) + " / 5");
        for (var i = 1; i <= 5; i++) Icon.Write(ref h, Ic.Star, null, i <= n);
        h.Close(Tag.Span);
    }

    /// <summary>The heart of a favourite, named for a screen reader.</summary>
    public static void Heart(ref Html h)
    {
        h.Open(Tag.Span); h.Set(Attr.Role, "img"); h.AttrT(Attr.AriaLabel, "recipes.favourite");
        Icon.Write(ref h, "heart", null, true);
        h.Close(Tag.Span);
    }
}

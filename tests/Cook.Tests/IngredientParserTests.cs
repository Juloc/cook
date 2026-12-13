using Cook.Recipes;

namespace Cook.Tests;

public class IngredientParserTests
{
    [Theory]
    [InlineData("200 g Reis", 200, "g", "Reis")]
    [InlineData("1 Zwiebel", 1, "", "Zwiebel")]
    [InlineData("2 EL Öl", 2, "EL", "Öl")]
    [InlineData("1/2 TL Salz", 0.5, "TL", "Salz")]
    [InlineData("1,5 l Milch", 1.5, "l", "Milch")]
    [InlineData("0.25 l Wasser", 0.25, "l", "Wasser")]
    [InlineData("1 1/2 TL Zimt", 1.5, "TL", "Zimt")]
    [InlineData("200g Mehl", 200, "g", "Mehl")]
    [InlineData("3 Zauberkugeln", 3, "", "Zauberkugeln")]       // an unknown unit belongs to the food
    public void A_line_is_split_and_the_original_is_kept(string line, double amount, string unit, string food)
    {
        var p = IngredientParser.Parse(line);
        Assert.Equal((decimal)amount, p.Amount);
        Assert.Equal(unit, p.Unit);
        Assert.Equal(food, p.Food);
        Assert.Equal(line, p.Original);
    }

    [Fact]
    public void A_line_without_an_amount_is_the_food()
    {
        var p = IngredientParser.Parse("Salz");
        Assert.Null(p.Amount);
        Assert.Equal("", p.Unit);
        Assert.Equal("Salz", p.Food);
        Assert.Equal("Salz", p.Original);
    }

    [Fact]
    public void A_note_after_a_comma_is_split_off()
    {
        var p = IngredientParser.Parse("1 Zwiebel, fein gehackt");
        Assert.Equal("Zwiebel", p.Food);
        Assert.Equal("fein gehackt", p.Note);
    }

    [Fact]
    public void An_amount_alone_keeps_the_whole_line_as_food()
    {
        var p = IngredientParser.Parse("200 g");
        Assert.Null(p.Amount);
        Assert.Equal("200 g", p.Food);
    }
}

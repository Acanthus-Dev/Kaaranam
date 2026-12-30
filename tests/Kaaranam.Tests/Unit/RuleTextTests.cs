using Kaaranam.Rules;

namespace Kaaranam.Tests.Unit;

public class RuleTextTests
{
    [Theory]
    // A caller sends an int for "int?" too, and "int[]" says more than "int<…>".
    [InlineData("Nullable<int>", "int")]
    [InlineData("Nullable<Guid>", "Guid")]
    [InlineData("Nullable<System.DayOfWeek>", "DayOfWeek")]
    [InlineData("int[]", "int[]")]
    [InlineData("Nullable<int>[]", "int[]")]
    [InlineData("Shop.Orders.Order[]", "Order[]")]
    [InlineData("List<int>[]", "List<…>[]")]
    // Everything else keeps its form.
    [InlineData("int", "int")]
    [InlineData("System.Int32", "Int32")]
    [InlineData("Shop.Orders.IOrderStore", "IOrderStore")]
    [InlineData("Shop.Outer+Inner", "Inner")]
    [InlineData("List<int>", "List<…>")]
    [InlineData("Shop.IRepository`1[Shop.Order]", "IRepository<…>")]
    [InlineData("Shop.IRepository`1[Shop.Order[]]", "IRepository<…>")]
    [InlineData("Shop.NullableStore", "NullableStore")]
    [InlineData("", "a value")]
    [InlineData(null, "a value")]
    public void Types_are_short_and_readable(string? type, string expected) => Assert.Equal(expected, RuleText.ShortType(type));
}

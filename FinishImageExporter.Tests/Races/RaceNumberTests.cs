using FinishImageExporter.Core.Races;

namespace FinishImageExporter.Tests.Races;

public class RaceNumberTests
{
    [Theory]
    [InlineData("05A", "5A")]
    [InlineData("5A", "5A")]
    [InlineData("5a", "5A")]
    [InlineData(" 012b ", "12B")]
    [InlineData("0", "0")]
    [InlineData("00A", "0A")]
    [InlineData("15bc", "15BC")]
    [InlineData("A1", "A1")]
    [InlineData("", "")]
    public void A_race_number_has_no_leading_zeros_and_upper_case_letters(string typed, string expected) =>
        Assert.Equal(expected, RaceNumber.Normalize(typed));

    [Fact]
    public void Race_numbers_sort_by_their_number_then_by_their_letters()
    {
        string[] numbers = ["10A", "05B", "2A", "X", "5A", "15BC", "15C", "15B"];

        Assert.Equal(["2A", "5A", "05B", "10A", "15B", "15BC", "15C", "X"], numbers.Order(RaceNumber.Comparer));
    }

    [Fact]
    public void Race_numbers_that_differ_only_in_leading_zeros_or_case_sort_as_the_same_number() =>
        Assert.Equal(0, RaceNumber.Comparer.Compare("05a", "5A"));
}

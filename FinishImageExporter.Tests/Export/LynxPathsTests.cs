using FinishImageExporter.Core.Export;

namespace FinishImageExporter.Tests.Export;

public class LynxPathsTests
{
    [Theory]
    [InlineData("38D", "38D")]
    [InlineData("10 C/D", "10_C_D")]
    [InlineData("", "race")]
    public void A_race_number_is_made_safe_for_a_file_name(string number, string expected) =>
        Assert.Equal(expected, LynxPaths.SafeName(number));
}

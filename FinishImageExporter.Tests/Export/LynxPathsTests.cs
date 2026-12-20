using FinishImageExporter.Core.Export;

namespace FinishImageExporter.Tests.Export;

public class LynxPathsTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("C:\\Lynx\\Tmp", "C:\\Lynx\\Tmp\\1-1\\M 1000 (38D).evn")]
    [InlineData("C:\\Lynx\\Tmp\\", "C:\\Lynx\\Tmp\\1-1\\M 1000 (38D).evn")]
    [InlineData("D:", "D:\\1-1\\M 1000 (38D).evn")]
    [InlineData("/Volumes/Lynx/Tmp", "/Volumes/Lynx/Tmp/1-1/M 1000 (38D).evn")]
    public void A_path_as_finishlynx_sees_it_uses_the_separator_of_its_folder(string forLynx, string expected)
    {
        var local = Path.Combine(_folder.Path, "1-1", "M 1000 (38D).evn");

        Assert.Equal(expected, LynxPaths.ForLynx(local, _folder.Path, forLynx));
    }

    [Fact]
    public void Without_a_folder_for_finishlynx_the_path_is_the_local_one()
    {
        var local = Path.Combine(_folder.Path, "1-1", "M 1000 (38D).evn");

        Assert.Equal(local, LynxPaths.ForLynx(local, _folder.Path, ""));
    }

    [Theory]
    [InlineData("38D", "38D")]
    [InlineData("10 C/D", "10_C_D")]
    [InlineData("", "race")]
    public void A_race_number_is_made_safe_for_a_file_name(string number, string expected) =>
        Assert.Equal(expected, LynxPaths.SafeName(number));
}

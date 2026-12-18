using FinishImageExporter.Core.Export;

namespace FinishImageExporter.Tests.Export;

public class TemporaryFoldersTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void An_export_folder_is_named_after_the_race_and_the_time()
    {
        var path = TemporaryFolders.Create(_folder.Path, "38D", new DateTime(2026, 12, 17, 9, 5, 7));

        Assert.Equal(Path.Combine(_folder.Path, "38D-20261217-090507"), path);
        Assert.True(Directory.Exists(path));
    }

    [Theory]
    [InlineData("C:\\Lynx\\Tmp", "C:\\Lynx\\Tmp\\38D-20261217-090507\\cam1.jpg")]
    [InlineData("C:\\Lynx\\Tmp\\", "C:\\Lynx\\Tmp\\38D-20261217-090507\\cam1.jpg")]
    [InlineData("D:", "D:\\38D-20261217-090507\\cam1.jpg")]
    [InlineData("/Volumes/Lynx/Tmp", "/Volumes/Lynx/Tmp/38D-20261217-090507/cam1.jpg")]
    public void A_path_as_finishlynx_sees_it_uses_the_separator_of_its_folder(string forLynx, string expected)
    {
        var local = Path.Combine(_folder.Path, "38D-20261217-090507", "cam1.jpg");

        Assert.Equal(expected, TemporaryFolders.ForLynx(local, _folder.Path, forLynx));
    }

    [Fact]
    public void Without_a_folder_for_finishlynx_the_path_is_the_local_one()
    {
        var local = Path.Combine(_folder.Path, "38D-20261217-090507", "cam1.jpg");

        Assert.Equal(local, TemporaryFolders.ForLynx(local, _folder.Path, ""));
    }

    [Fact]
    public void Cleanup_deletes_earlier_export_folders_but_not_the_kept_one_a_locked_one_or_other_folders()
    {
        string[] names = ["38D-20261217-090507", "38C-20261217-090000-2", "1A-20261216-180000", "Keep me", "notes"];
        foreach (var name in names)
        {
            Directory.CreateDirectory(Path.Combine(_folder.Path, name));
        }

        var locked = Path.Combine(_folder.Path, "1A-20261216-180000");
        var deleted = TemporaryFolders.CleanUp(_folder.Path, Path.Combine(_folder.Path, "38D-20261217-090507"),
            path => { if (path == locked) { throw new IOException("in use"); } Directory.Delete(path, true); });

        Assert.Equal(1, deleted);
        Assert.Equal(["1A-20261216-180000", "38D-20261217-090507", "Keep me", "notes"],
            Directory.EnumerateDirectories(_folder.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Cleanup_of_a_missing_folder_does_nothing() =>
        Assert.Equal(0, TemporaryFolders.CleanUp(Path.Combine(_folder.Path, "none"), null));

    [Theory]
    [InlineData("38D", "38D")]
    [InlineData("10 C/D", "10_C_D")]
    [InlineData("", "race")]
    public void A_race_number_is_made_safe_for_a_file_name(string number, string expected) =>
        Assert.Equal(expected, TemporaryFolders.SafeName(number));
}

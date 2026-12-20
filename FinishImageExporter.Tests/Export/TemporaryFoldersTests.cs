using FinishImageExporter.Core.Export;

namespace FinishImageExporter.Tests.Export;

public class TemporaryFoldersTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Cleanup_deletes_earlier_copy_folders_but_not_the_kept_one_a_locked_one_or_other_folders()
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

}

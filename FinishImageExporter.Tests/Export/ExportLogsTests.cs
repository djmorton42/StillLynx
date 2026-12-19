using FinishImageExporter.Core.Export;

namespace FinishImageExporter.Tests.Export;

public sealed class ExportLogsTests : IDisposable
{
    private readonly TempFolder _root = new();

    public void Dispose() => _root.Dispose();

    private void Write(params string[] names)
    {
        foreach (var name in names)
        {
            File.WriteAllText(Path.Combine(_root.Path, name), "log");
        }
    }

    [Fact]
    public void Logs_are_listed_by_race_newest_first_and_other_files_are_ignored()
    {
        Write("38D-20261217-101500.log", "38D-20261217-101500-2.log", "38D-20261218-090000.log", "38d-20261216-080000.log", "40A-20261217-101500.log", "notes.log", "38D-20261217-101500.txt");

        var logs = ExportLogs.List(_root.Path);

        Assert.Equal(2, logs.Count);
        Assert.Equal(["38D-20261218-090000.log", "38D-20261217-101500-2.log", "38D-20261217-101500.log", "38d-20261216-080000.log"],
            logs["38D"].Select(log => Path.GetFileName(log.Path)));
        Assert.Equal(new DateTime(2026, 12, 18, 9, 0, 0), logs["38D"][0].Time);
    }

    [Fact]
    public void Prune_keeps_the_newest_logs_only()
    {
        Write("38D-20261217-101500.log", "38D-20261217-101600.log", "40A-20261217-101700.log", "notes.log");

        ExportLogs.Prune(_root.Path, keep: 2);

        Assert.Equal(["38D-20261217-101600.log", "40A-20261217-101700.log", "notes.log"],
            Directory.EnumerateFiles(_root.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_log_of_an_export_folder_has_its_name()
    {
        Assert.Equal(Path.Combine("logs", "38D-20261217-101500.log"), ExportLogs.PathFor("logs", Path.Combine("tmp", "38D-20261217-101500")));
    }

    [Fact]
    public void A_missing_folder_has_no_logs() => Assert.Empty(ExportLogs.List(Path.Combine(_root.Path, "none")));
}

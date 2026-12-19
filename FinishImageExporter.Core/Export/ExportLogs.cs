using System.Globalization;
using System.Text.RegularExpressions;

namespace FinishImageExporter.Core.Export;

/// <summary>A remote-control log of an export: <c>&lt;race&gt;-yyyyMMdd-HHmmss[-n].log</c>, the name of its export folder.</summary>
/// <param name="Time">The export time, from the name.</param>
/// <param name="Number">1, or the <c>-n</c> of a second export in the same second.</param>
public sealed record ExportLog(string Race, string Path, DateTime Time, int Number = 1);

/// <summary>
/// The logs of the exports, in a folder of their own. Reason: the temporary export folders are deleted at the next export,
/// and the logs must stay to be read in the app. The newest <see cref="Keep"/> are kept.
/// </summary>
public static partial class ExportLogs
{
    public const int Keep = 200;

    /// <summary><c>FinishImageExporter/logs</c> in the user's local application data folder.</summary>
    public static string Default { get; } =
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FinishImageExporter", "logs");

    /// <summary>The log file of an export folder.</summary>
    public static string PathFor(string logFolder, string exportFolder) =>
        System.IO.Path.Combine(logFolder, System.IO.Path.GetFileName(exportFolder.TrimEnd('/', '\\')) + ".log");

    /// <summary>The logs in a folder, by race file name part (any case), newest first. None if the folder cannot be read.</summary>
    public static Dictionary<string, IReadOnlyList<ExportLog>> List(string logFolder)
    {
        var logs = new List<ExportLog>();
        try
        {
            if (Directory.Exists(logFolder))
            {
                foreach (var file in Directory.EnumerateFiles(logFolder, "*.log"))
                {
                    if (Parse(file) is { } log)
                    {
                        logs.Add(log);
                    }
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The next scan tries again.
        }

        return logs.GroupBy(log => log.Race, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<ExportLog>)[.. group.OrderByDescending(log => log.Time).ThenByDescending(log => log.Number)],
                StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Deletes all but the newest <paramref name="keep"/> logs. A log that cannot be deleted stays.</summary>
    public static void Prune(string logFolder, int keep = Keep)
    {
        try
        {
            var old = Directory.EnumerateFiles(logFolder, "*.log").Select(Parse).OfType<ExportLog>()
                .OrderByDescending(log => log.Time).ThenByDescending(log => log.Number).Skip(keep);
            foreach (var log in old)
            {
                try
                {
                    File.Delete(log.Path);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Open in an editor: it goes next time.
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The folder cannot be read: nothing to prune.
        }
    }

    private static ExportLog? Parse(string path)
    {
        var match = NamePattern().Match(System.IO.Path.GetFileName(path));
        return match.Success && DateTime.TryParseExact(match.Groups["time"].Value, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? new ExportLog(match.Groups["race"].Value, path, time, match.Groups["n"].Success ? int.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture) : 1)
            : null;
    }

    [GeneratedRegex(@"^(?<race>[A-Za-z0-9_-]+?)-(?<time>\d{8}-\d{6})(-(?<n>\d+))?\.log$")]
    private static partial Regex NamePattern();
}

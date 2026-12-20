using System.Globalization;
using System.Text.RegularExpressions;

namespace FinishImageExporter.Core.Export;

/// <summary>A remote-control log of an export: <c>&lt;export id&gt;.log</c>, where the id is <c>&lt;race&gt;-yyyyMMdd-HHmmss[-n]</c>.</summary>
/// <param name="Time">The export time, from the name.</param>
/// <param name="Number">1, or the <c>-n</c> of a second export in the same second.</param>
public sealed record ExportLog(string Race, string Path, DateTime Time, int Number = 1);

/// <summary>
/// The logs of the exports, in a folder of their own, to be read in the app. The newest <see cref="Keep"/> are kept.
/// </summary>
public static partial class ExportLogs
{
    public const int Keep = 200;

    /// <summary><c>FinishImageExporter/logs</c> in the user's local application data folder.</summary>
    public static string Default { get; } =
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FinishImageExporter", "logs");

    /// <summary>The log file of an export.</summary>
    public static string PathFor(string logFolder, string exportId) => System.IO.Path.Combine(logFolder, exportId + ".log");

    /// <summary>
    /// The id of a new export: <c>&lt;race&gt;-yyyyMMdd-HHmmss</c>, with <c>-2</c>, <c>-3</c>, … if that log already exists.
    /// It names the log and the images FinishLynx exports.
    /// </summary>
    public static string NewId(string? logFolder, string raceNumber, DateTime localNow)
    {
        var baseId = $"{LynxPaths.SafeName(raceNumber)}-{localNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}";
        for (var n = 1; ; n++)
        {
            var id = n == 1 ? baseId : $"{baseId}-{n.ToString(CultureInfo.InvariantCulture)}";
            if (logFolder is null || !File.Exists(PathFor(logFolder, id)))
            {
                return id;
            }
        }
    }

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

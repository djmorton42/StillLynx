using System.Globalization;
using System.Text.RegularExpressions;

namespace FinishImageExporter.Core.Export;

/// <summary>
/// The temporary export folders: <c>&lt;temporary folder&gt;/&lt;race&gt;-&lt;yyyyMMdd-HHmmss&gt;</c>, a new one for each export.
/// Reason: the render FinishLynx keeps the last copy open, and Windows does not delete or overwrite open files.
/// </summary>
public static partial class TemporaryFolders
{
    /// <summary>
    /// The temporary folder when FinishLynx is on this computer: <c>FinishImageExporter</c> in the system's temporary folder
    /// (<c>%TEMP%</c> on Windows, usually <c>C:\Users\&lt;user&gt;\AppData\Local\Temp</c>).
    /// </summary>
    public static string Default { get; } = Path.Combine(Path.GetTempPath(), "FinishImageExporter");

    /// <summary>The default of version 0.1.0 and before. Reason: its old copies are cleaned up too.</summary>
    public static string Legacy { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FinishImageExporter", "tmp");

    /// <summary>Makes a new export folder for a race. Two exports in the same second get <c>-2</c>, <c>-3</c>, ….</summary>
    /// <returns>The full path of the new folder.</returns>
    public static string Create(string temporaryFolder, string raceNumber, DateTime localNow)
    {
        Directory.CreateDirectory(temporaryFolder);
        var baseName = $"{SafeName(raceNumber)}-{localNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}";
        for (var n = 1; ; n++)
        {
            var path = Path.Combine(temporaryFolder, n == 1 ? baseName : $"{baseName}-{n}");
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
                return path;
            }
        }
    }

    /// <summary>
    /// A path in the export folder as the render FinishLynx sees it.
    /// Without <paramref name="temporaryFolderForLynx"/> it is the local path.
    /// With it, the separator is <c>\</c> if that folder is a Windows path (a drive letter or a backslash), else <c>/</c>.
    /// </summary>
    public static string ForLynx(string localPath, string temporaryFolder, string temporaryFolderForLynx)
    {
        if (string.IsNullOrWhiteSpace(temporaryFolderForLynx))
        {
            return localPath;
        }

        var relative = Path.GetRelativePath(temporaryFolder, localPath);
        var root = temporaryFolderForLynx.Trim();
        var separator = root.Contains('\\') || WindowsDrive().IsMatch(root) ? '\\' : '/';
        var parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return root.TrimEnd('\\', '/') + separator + string.Join(separator, parts);
    }

    /// <summary>
    /// Deletes the export folders in the temporary folder, except <paramref name="keep"/>. A folder that cannot be deleted is left for next time.
    /// Only folders with the name of an export folder are deleted. Reason: the temporary folder can be a shared folder.
    /// </summary>
    /// <param name="delete">Deletes a folder and all in it. Tests give their own.</param>
    /// <returns>How many folders were deleted.</returns>
    public static int CleanUp(string temporaryFolder, string? keep, Action<string>? delete = null)
    {
        delete ??= path => Directory.Delete(path, recursive: true);
        if (!Directory.Exists(temporaryFolder))
        {
            return 0;
        }

        var deleted = 0;
        IEnumerable<string> folders;
        try
        {
            folders = Directory.EnumerateDirectories(temporaryFolder).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 0;
        }

        foreach (var folder in folders)
        {
            if (!ExportFolderName().IsMatch(Path.GetFileName(folder))
                || (keep is not null && Path.GetFullPath(folder).Equals(Path.GetFullPath(keep), StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            try
            {
                delete(folder);
                deleted++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // FinishLynx has it open. The next cleanup tries again.
            }
        }

        return deleted;
    }

    /// <summary>The race number with only letters, digits, <c>-</c> and <c>_</c>. Reason: it is part of a folder name and a file name.</summary>
    public static string SafeName(string raceNumber)
    {
        var safe = new string(raceNumber.Trim().Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray());
        return safe.Length == 0 ? "race" : safe;
    }

    [GeneratedRegex(@"^[A-Za-z0-9_-]+-\d{8}-\d{6}(-\d+)?$")]
    private static partial Regex ExportFolderName();

    [GeneratedRegex(@"^[A-Za-z]:")]
    private static partial Regex WindowsDrive();
}

using System.Text.RegularExpressions;

namespace StillLynx.Core.Export;

/// <summary>
/// The race copies that versions 0.1.x made for FinishLynx: <c>&lt;temporary folder&gt;/&lt;race&gt;-&lt;yyyyMMdd-HHmmss&gt;</c>.
/// Exports no longer copy; the app deletes these leftovers at start.
/// </summary>
public static partial class TemporaryFolders
{
    /// <summary><c>FinishImageExporter</c> (the app's earlier name) in the system's temporary folder, where the last 0.1.x versions copied races.</summary>
    public static string Default { get; } = Path.Combine(Path.GetTempPath(), "FinishImageExporter");

    /// <summary>The default of version 0.1.0 and before. Reason: its old copies are cleaned up too.</summary>
    public static string Legacy { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FinishImageExporter", "tmp");

    /// <summary>
    /// Deletes the copy folders in a temporary folder, except <paramref name="keep"/>. A folder that cannot be deleted is left for next time.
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
                // FinishLynx still has it open. The next start tries again.
            }
        }

        return deleted;
    }

    [GeneratedRegex(@"^[A-Za-z0-9_-]+-\d{8}-\d{6}(-\d+)?$")]
    private static partial Regex ExportFolderName();

}

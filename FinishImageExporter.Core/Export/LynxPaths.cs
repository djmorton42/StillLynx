using System.Text.RegularExpressions;

namespace FinishImageExporter.Core.Export;

/// <summary>Names and paths for the files of an export.</summary>
public static partial class LynxPaths
{
    /// <summary>
    /// A path in a folder as the render FinishLynx sees it.
    /// Without <paramref name="folderForLynx"/> it is the local path.
    /// With it, the separator is <c>\</c> if that folder is a Windows path (a drive letter or a backslash), else <c>/</c>.
    /// </summary>
    public static string ForLynx(string localPath, string localFolder, string folderForLynx)
    {
        if (string.IsNullOrWhiteSpace(folderForLynx))
        {
            return localPath;
        }

        var relative = Path.GetRelativePath(localFolder, localPath);
        var root = folderForLynx.Trim();
        var separator = root.Contains('\\') || WindowsDrive().IsMatch(root) ? '\\' : '/';
        var parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return root.TrimEnd('\\', '/') + separator + string.Join(separator, parts);
    }

    /// <summary>The race number with only letters, digits, <c>-</c> and <c>_</c>. Reason: it is part of file names.</summary>
    public static string SafeName(string raceNumber)
    {
        var safe = new string(raceNumber.Trim().Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray());
        return safe.Length == 0 ? "race" : safe;
    }

    [GeneratedRegex(@"^[A-Za-z]:")]
    private static partial Regex WindowsDrive();
}

namespace FinishImageExporter.Core.Export;

/// <summary>Names for the files of an export.</summary>
public static class LynxPaths
{
    /// <summary>The race number with only letters, digits, <c>-</c> and <c>_</c>. Reason: it is part of file names.</summary>
    public static string SafeName(string raceNumber)
    {
        var safe = new string(raceNumber.Trim().Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray());
        return safe.Length == 0 ? "race" : safe;
    }
}

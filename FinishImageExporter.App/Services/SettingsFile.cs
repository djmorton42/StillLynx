namespace FinishImageExporter.App.Services;

/// <summary>Writes a settings file of the app.</summary>
internal static class SettingsFile
{
    /// <summary>
    /// Writes the text to <c>path.tmp</c>, then moves that file over the file.
    /// Reason: if the app stops during the write, the old file stays as it was.
    /// If the write fails, the temporary file is deleted.
    /// </summary>
    /// <exception cref="IOException">The file cannot be written, for example because another program has it locked.</exception>
    /// <exception cref="UnauthorizedAccessException">The operator cannot write to the folder or the file.</exception>
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        try
        {
            File.WriteAllText(temporary, text);
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            File.Delete(temporary);
            throw;
        }
    }
}

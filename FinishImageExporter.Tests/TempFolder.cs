namespace FinishImageExporter.Tests;

/// <summary>An empty temp folder, deleted on dispose.</summary>
internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("FinishImageExporterTests-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}

namespace StillLynx.Tests;

/// <summary>An empty temp folder, deleted on dispose.</summary>
internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("StillLynxTests-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}

namespace FinishImageExporter.Core.Export;

/// <summary>Why an export stopped.</summary>
public enum ExportFailure
{
    /// <summary>The temporary export folder could not be made.</summary>
    TemporaryFolder,

    /// <summary>A file of the race could not be copied.</summary>
    Copy,

    /// <summary>The event has no <c>.evn</c> or the <c>.lif</c> has no race.</summary>
    ReadResults,

    /// <summary>No connection to FinishLynx.</summary>
    Connect,

    /// <summary><c>EventOpen</c> did not reply <c>Ok</c>.</summary>
    OpenEvent,

    /// <summary>The event has no image window.</summary>
    NoImage,

    /// <summary>A command for a camera window did not reply <c>Ok</c>, or replied without a value the export needs.</summary>
    Camera,

    /// <summary><c>ImageExport</c> did not reply <c>Ok</c>, or the file it wrote is missing or has the wrong size.</summary>
    ExportImage,

    /// <summary>The finished image could not be written to the output folder.</summary>
    WriteImage,
}

/// <summary>An export stopped. <see cref="Failure"/> names the step; the app says it in the operator's language.</summary>
/// <param name="Detail">What went wrong, in English, for diagnosis: the command, the reply, the system's error.</param>
public sealed class ExportException(ExportFailure failure, string detail, int window = 0, Exception? inner = null)
    : Exception(detail, inner)
{
    public ExportFailure Failure { get; } = failure;

    /// <summary>The window number for <see cref="ExportFailure.Camera"/> and <see cref="ExportFailure.ExportImage"/>, otherwise 0.</summary>
    public int Window { get; } = window;

    public string Detail { get; } = detail;

    /// <summary>The temporary export folder, if it was made. It stays, for diagnosis.</summary>
    public string? ExportFolder { get; init; }
}

using FinishImageExporter.Core.Render;

namespace FinishImageExporter.Core.Export;

/// <summary>What an export needs to know besides the race.</summary>
/// <param name="OutputFolder">Where the finished images go.</param>
/// <param name="LynxOutputFolder">
/// The folder where the render FinishLynx writes its results (<c>.lif</c>), as this computer sees it: the results folder.
/// <c>ImageExport</c> accepts only a file name, and writes the image there.
/// </param>
/// <param name="EventsFolder">The events folder (<c>.evn</c>, <c>.iNN</c>) as this computer sees it.</param>
/// <param name="EventsFolderForLynx">The same folder as the render FinishLynx sees it, or empty if it is the same path.</param>
public sealed record ExportSettings(string OutputFolder, string LynxOutputFolder, string EventsFolder, string EventsFolderForLynx, RenderOptions Render)
{
    /// <summary>How long to wait for the connection to FinishLynx.</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>The wait between two tries of a <c>.lif</c> read that failed. Reason: FinishLynx can have the file locked for a moment.</summary>
    public TimeSpan ReadRetryDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>The label of a finish line: a <see cref="Core.Render.LabelTemplate"/>.</summary>
    public string FinishLabel { get; init; } = Core.Render.LabelTemplate.DefaultFinish;

    /// <summary>True: a line at each result's last split too, when that time is on the image.</summary>
    public bool ShowSplits { get; init; } = true;

    /// <summary>The label of a split line: a <see cref="Core.Render.LabelTemplate"/>.</summary>
    public string SplitLabel { get; init; } = Core.Render.LabelTemplate.DefaultSplit;

    /// <summary>Where the remote-control log of the export goes (see <see cref="ExportLogs"/>), or null for no log.</summary>
    public string? LogFolder { get; init; }

    /// <summary>The texts on the image.</summary>
    public ExportTexts Texts { get; init; } = new();
}

/// <summary>The texts that the export writes on the image, as composite format strings. The app gives them in the language of the UI.</summary>
/// <param name="Camera"><c>{0}</c>: the window number.</param>
/// <param name="Exported"><c>{0}</c>: the export time.</param>
/// <param name="NoTime"><c>{0}</c>: the place code (DNF, DQ) or empty; <c>{1}</c>: the skater (lane or ID).</param>
/// <param name="NotInImage"><c>{0}</c>: the label of the mark.</param>
/// <param name="Approximate"><c>{0}</c>: the label of the mark.</param>
public sealed record ExportTexts(
    string Camera = "Camera {0}",
    string Exported = "Exported {0}",
    string NoTime = "{0}  {1}",
    string NotInImage = "{0}: not in the image",
    string Approximate = "{0}: approximate (capture gap, dashed line)",
    string NoPlace = "No time");

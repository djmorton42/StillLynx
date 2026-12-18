namespace FinishImageExporter.Core.Export;

/// <summary>The step that an export is at.</summary>
public enum ExportStage
{
    Copying,
    Connecting,
    OpeningEvent,
    FindingCameras,
    Camera,
    CleaningUp,
}

/// <summary>Progress of an export, for the message bar.</summary>
/// <param name="Window">For <see cref="ExportStage.Camera"/>: the window number, from 1.</param>
/// <param name="WindowCount">For <see cref="ExportStage.Camera"/>: how many windows the event has.</param>
public sealed record ExportProgress(ExportStage Stage, string RaceNumber, int Window = 0, int WindowCount = 0);

namespace FinishImageExporter.Core.Export;

/// <summary>A finished export.</summary>
/// <param name="Files">The finished images in the output folder, one per camera window.</param>
/// <param name="ExportFolder">The temporary export folder that FinishLynx has open.</param>
/// <param name="Cameras">The notes of each camera: how many lines, the marks not in the image, the approximate marks.</param>
public sealed record ExportResult(IReadOnlyList<string> Files, string ExportFolder, IReadOnlyList<CameraNotes> Cameras);

/// <param name="Window">The window number, from 1.</param>
/// <param name="File">The finished image of this camera.</param>
/// <param name="Drawn">How many lines the image has.</param>
/// <param name="NotInImage">Labels of the marks outside the image of this camera.</param>
/// <param name="Approximate">Labels of the marks in a capture gap (dashed lines).</param>
public sealed record CameraNotes(int Window, string File, int Drawn, IReadOnlyList<string> NotInImage, IReadOnlyList<string> Approximate);

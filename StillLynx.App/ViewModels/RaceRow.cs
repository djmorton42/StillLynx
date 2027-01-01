using StillLynx.Core.Export;
using CommunityToolkit.Mvvm.ComponentModel;
using StillLynx.App.Localization;
using StillLynx.Core.Lynx;

namespace StillLynx.App.ViewModels;

/// <summary>A row of the race list: one <c>.lif</c> file of the results folder, or the files of a merged race.</summary>
public sealed partial class RaceRow(Localizer localizer, EventRace source) : ObservableObject
{
    /// <summary>The key of the row: <see cref="EventRace.Key"/>.</summary>
    public string Key { get; } = source.Key;

    /// <summary>The race with its files, as the last scan found it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EventFileText), nameof(HasFileProblem))]
    public partial EventRace Source { get; private set; } = source;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RaceNumber), nameof(EventName), nameof(Finishers), nameof(ChangedText), nameof(Results))]
    public partial LifRace Race { get; private set; } = new("", "", "", []);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EventFileText), nameof(HasEventFile), nameof(HasFileProblem))]
    public partial EventFileMatch EventFile { get; private set; } = new(EventFileStatus.NotFound, null);

    /// <summary>The finished images of the race in the output folder, by camera.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LastExport), nameof(LastExportText), nameof(ImageCount))]
    public partial IReadOnlyList<ExportedImage> Images { get; private set; } = [];

    /// <summary>The time of the last export: the write time of the first camera's image.</summary>
    public DateTime? LastExport => Images.Count > 0 ? Images[0].WriteTime : null;

    public int ImageCount => Images.Count;

    /// <summary>The logs of the race's exports, newest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LogCount))]
    public partial IReadOnlyList<ExportLog> Logs { get; private set; } = [];

    public int LogCount => Logs.Count;

    public string RaceNumber => Race.RaceNumber.Length > 0 ? Race.RaceNumber : Race.FileName;

    public string EventName => Race.EventName;

    public int Finishers => Race.Finishers.Count();

    public string ChangedText => Race.WriteTimeUtc is { } utc ? localizer.Time(utc.ToLocalTime()) : "";

    public bool HasEventFile => EventFile.Status == EventFileStatus.Found;

    /// <summary>True if the event file is missing or doubtful, or a race of a merged race has no <c>.lif</c>.</summary>
    public bool HasFileProblem => !HasEventFile || Source.Missing.Count > 0;

    public string EventFileText => EventFile.Status switch
    {
        EventFileStatus.Found when Source.Missing.Count > 0 => localizer.Format("RaceWithoutLif", string.Join(", ", Source.Missing)),
        EventFileStatus.Found => localizer["EventFileFound"],
        EventFileStatus.Several => localizer["EventFileSeveral"],
        _ => localizer["EventFileNotFound"],
    };

    public string LastExportText => LastExport is { } time ? localizer.Time(time) : "";

    public IReadOnlyList<ResultRow> Results => [.. Race.Results.Select(result => new ResultRow(result))];

    public void Update(EventRace source, IReadOnlyList<ExportedImage> images, IReadOnlyList<ExportLog> logs)
    {
        if (!logs.SequenceEqual(Logs))
        {
            Logs = logs;
        }

        Source = source;
        Race = source.Race;
        EventFile = source.EventFile;
        // A new list only when an image changed. Reason: the viewer loads the image again on a change.
        if (!images.SequenceEqual(Images))
        {
            Images = images;
        }
    }

    /// <summary>Tells the view to read the texts again in the new language.</summary>
    public void Relocalize()
    {
        OnPropertyChanged(nameof(EventFileText));
        OnPropertyChanged(nameof(ChangedText));
        OnPropertyChanged(nameof(LastExportText));
    }
}

/// <summary>A finished image in the output folder: <c>&lt;race&gt;-cam&lt;Camera&gt;.jpg</c>.</summary>
/// <param name="WriteTime">The local write time. A new export gives a new time, so the viewer loads the file again.</param>
public sealed record ExportedImage(int Camera, string Path, DateTime WriteTime);

/// <summary>A result of the selected race.</summary>
public sealed record ResultRow(LifResult Result)
{
    public string Place => Result.Place;

    /// <summary>The race of the skater in a merged race, or empty.</summary>
    public string Race => Result.Race;

    public int? Lane => Result.Lane;

    public string Id => Result.Id;

    public string Name => string.Join(", ", new[] { Result.LastName, Result.FirstName }.Where(part => part.Length > 0));

    public string Time => Result.Time;
}

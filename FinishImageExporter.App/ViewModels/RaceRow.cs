using CommunityToolkit.Mvvm.ComponentModel;
using FinishImageExporter.App.Localization;
using FinishImageExporter.Core.Lynx;

namespace FinishImageExporter.App.ViewModels;

/// <summary>A row of the race list: one <c>.lif</c> file of the results folder.</summary>
public sealed partial class RaceRow(Localizer localizer, string lifPath) : ObservableObject
{
    /// <summary>The full path of the <c>.lif</c> file. It is the key of the row.</summary>
    public string LifPath { get; } = lifPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RaceNumber), nameof(EventName), nameof(Finishers), nameof(ChangedText), nameof(Results))]
    public partial LifRace Race { get; private set; } = new("", "", "", []);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EventFileText), nameof(HasEventFile))]
    public partial EventFileMatch EventFile { get; private set; } = new(EventFileStatus.NotFound, null);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LastExportText))]
    public partial DateTime? LastExport { get; private set; }

    public string RaceNumber => Race.RaceNumber.Length > 0 ? Race.RaceNumber : Path.GetFileName(LifPath);

    public string EventName => Race.EventName;

    public int Finishers => Race.Finishers.Count();

    public string ChangedText => Race.WriteTimeUtc is { } utc ? localizer.Time(utc.ToLocalTime()) : "";

    public bool HasEventFile => EventFile.Status == EventFileStatus.Found;

    public string EventFileText => localizer[EventFile.Status switch
    {
        EventFileStatus.Found => "EventFileFound",
        EventFileStatus.Several => "EventFileSeveral",
        _ => "EventFileNotFound",
    }];

    public string LastExportText => LastExport is { } time ? localizer.Time(time) : "";

    public IReadOnlyList<ResultRow> Results => [.. Race.Results.Select(result => new ResultRow(result))];

    public void Update(LifRace race, EventFileMatch eventFile, DateTime? lastExport)
    {
        Race = race;
        EventFile = eventFile;
        LastExport = lastExport;
    }

    /// <summary>Tells the view to read the texts again in the new language.</summary>
    public void Relocalize()
    {
        OnPropertyChanged(nameof(EventFileText));
        OnPropertyChanged(nameof(ChangedText));
        OnPropertyChanged(nameof(LastExportText));
    }
}

/// <summary>A result of the selected race.</summary>
public sealed record ResultRow(LifResult Result)
{
    public string Place => Result.Place;

    public int? Lane => Result.Lane;

    public string Id => Result.Id;

    public string Name => string.Join(", ", new[] { Result.LastName, Result.FirstName }.Where(part => part.Length > 0));

    public string Time => Result.Time;
}

using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinishImageExporter.App.Localization;
using FinishImageExporter.App.Services;
using FinishImageExporter.Core.Export;
using FinishImageExporter.Core.Lynx;
using FinishImageExporter.Core.Render;

namespace FinishImageExporter.App.ViewModels;

/// <summary>The main window: the races of the results folder, the results of the selected race, and Export Image.</summary>
/// <summary>How an image is sized in the Images tab.</summary>
public enum ImageZoom
{
    /// <summary>All of the image in the panel.</summary>
    Fit,

    /// <summary>The height of the panel, with a scroll bar across. Reason: a finish image is wide.</summary>
    Height,

    /// <summary>One image pixel to one screen pixel, with scroll bars.</summary>
    Actual,
}

public sealed partial class MainWindowViewModel : ObservableObject
{
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Reread = TimeSpan.FromMinutes(1);

    private readonly IDialogs _dialogs;
    private readonly Func<UserPreferences, FinishImageExport> _newExport;
    private LifFolderScanner? _scanner;

    /// <param name="newExport">Makes the export for the current settings. Tests give one with a fake FinishLynx.</param>
    public MainWindowViewModel(Localizer localizer, IDialogs dialogs, UserPreferencesStore store, Func<UserPreferences, FinishImageExport>? newExport = null)
    {
        L = localizer;
        _dialogs = dialogs;
        _newExport = newExport ?? (preferences => new FinishImageExport(FinishImageExport.Tcp(preferences.LynxHost, preferences.LynxPort)));
        var preferences = store.Load();
        L.SetCulture(preferences.Language == "fr" ? Localizer.French : Localizer.English);
        Settings = new SettingsViewModel(localizer, preferences, store, dialogs);
        Settings.Changed += (_, _) => OnSettingsChanged();
        UpdateFolderWarning();
    }

    public Localizer L { get; }

    public SettingsViewModel Settings { get; }

    private UserPreferences Preferences => Settings.Preferences;

    public string Version { get; } =
        typeof(MainWindowViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";

    public ObservableCollection<RaceRow> Races { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial RaceRow? SelectedRace { get; set; }

    /// <summary>The tab under the race list: 0 results, 1 images.</summary>
    [ObservableProperty]
    public partial int DetailTab { get; set; }

    /// <summary>Where the export logs go. Tests set their own.</summary>
    public string LogFolder { get; init; } = ExportLogs.Default;

    /// <summary>The log shown in the Log tab: one of the selected race, or null.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenLogCommand))]
    public partial ExportLog? SelectedLog { get; set; }

    /// <summary>The text of <see cref="SelectedLog"/>.</summary>
    [ObservableProperty]
    public partial string LogText { get; private set; } = "";

    partial void OnSelectedLogChanged(ExportLog? value)
    {
        try
        {
            LogText = value is null ? "" : File.ReadAllText(value.Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            LogText = e.Message;
        }
    }

    /// <summary>Shows the newest log of the selected race, unless the one shown is still in its list (and unchanged).</summary>
    private void ShowLog(bool newest)
    {
        var logs = SelectedRace?.Logs ?? [];
        SelectedLog = !newest && SelectedLog is { } shown && logs.Contains(shown) ? logs.First(log => log == shown) : logs.FirstOrDefault();
    }

    private bool CanOpenLog() => SelectedLog is not null;

    /// <summary>Opens the shown log in the usual text editor.</summary>
    [RelayCommand(CanExecute = nameof(CanOpenLog))]
    private void OpenLog()
    {
        if (SelectedLog is { } log && File.Exists(log.Path))
        {
            _dialogs.Open(log.Path);
        }
    }

    /// <summary>Opens the folder of the logs.</summary>
    [RelayCommand]
    private void OpenLogFolder()
    {
        Directory.CreateDirectory(LogFolder);
        _dialogs.Open(LogFolder);
    }

    /// <summary>The image shown in the Images tab: a camera of the selected race, or null.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenImageCommand))]
    public partial ExportedImage? SelectedImage { get; set; }

    /// <summary>How the image is sized in the panel.</summary>
    [ObservableProperty]
    public partial ImageZoom Zoom { get; set; } = ImageZoom.Height;

    partial void OnSelectedRaceChanged(RaceRow? oldValue, RaceRow? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= OnSelectedRaceImagesChanged;
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += OnSelectedRaceImagesChanged;
        }

        ShowCamera(SelectedImage?.Camera);
        ShowLog(newest: true);
    }

    private void OnSelectedRaceImagesChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RaceRow.Images))
        {
            ShowCamera(SelectedImage?.Camera);
        }
        else if (e.PropertyName == nameof(RaceRow.Logs))
        {
            // A new log of this race: it is the newest, so show it.
            ShowLog(newest: true);
        }
    }

    /// <summary>Shows the image of a camera of the selected race, or its first image. Reason: the camera stays when the race or its images change.</summary>
    private void ShowCamera(int? camera)
    {
        var images = SelectedRace?.Images ?? [];
        SelectedImage = images.FirstOrDefault(image => image.Camera == camera) ?? images.FirstOrDefault();
    }

    private bool CanOpenImage() => SelectedImage is not null;

    /// <summary>Opens the shown image in the usual image app.</summary>
    [RelayCommand(CanExecute = nameof(CanOpenImage))]
    private void OpenImage()
    {
        if (SelectedImage is { } image && File.Exists(image.Path))
        {
            _dialogs.Open(image.Path);
        }
    }

    /// <summary>Why the race list is empty or cannot be read, or null.</summary>
    [ObservableProperty]
    public partial string? FolderWarning { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial bool IsExporting { get; private set; }

    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    public partial MessageKind MessageKind { get; private set; }

    [ObservableProperty]
    public partial string? MessageTime { get; private set; }

    /// <summary>True when the message is about finished images: it has an Open Folder button.</summary>
    [ObservableProperty]
    public partial bool MessageHasFolder { get; private set; }

    public bool IsFrench => L.Culture.Equals(Localizer.French);

    public bool IsEnglish => !IsFrench;

    /// <summary>True when the results folder is set and exists, but has no <c>.lif</c> file.</summary>
    public bool ShowEmptyHint => Races.Count == 0 && FolderWarning is null;

    [RelayCommand]
    private void SetLanguage(string language)
    {
        L.SetCulture(language == "fr" ? Localizer.French : Localizer.English);
        Settings.Preferences.Language = language == "fr" ? "fr" : "en";
        Settings.Save();
        foreach (var row in Races)
        {
            row.Relocalize();
        }

        UpdateFolderWarning();
        OnPropertyChanged(nameof(IsFrench));
        OnPropertyChanged(nameof(IsEnglish));
    }

    [RelayCommand]
    private Task OpenSettings() => _dialogs.ShowSettingsAsync(Settings);

    [RelayCommand]
    private void CloseMessage() => Message = null;

    [RelayCommand]
    private void OpenOutputFolder()
    {
        if (Directory.Exists(Preferences.OutputFolder))
        {
            _dialogs.Open(Preferences.OutputFolder);
        }
    }

    /// <summary>F5: reads the folders again now. A file that has not settled is still not read.</summary>
    [RelayCommand]
    public Task Refresh() => RefreshAsync();

    /// <summary>Reads the folders and updates the race list, then, with auto-export on, exports what needs it. The app calls it every 2 s.</summary>
    public async Task RefreshAsync()
    {
        await ScanAsync();
        if (AutoExport)
        {
            await RunAutoExportAsync();
        }
    }

    private Task? _scan;

    private Task? _autoRun;

    /// <summary>Reads the folders and updates the race list. A call during a scan waits for that scan.</summary>
    private Task ScanAsync()
    {
        lock (_runGate)
        {
            return _scan is { IsCompleted: false } running ? running : _scan = ScanCoreAsync();
        }
    }

    /// <summary>Makes the check for a running scan or auto-export and its start one step. Reason: without a UI thread (tests), two callers can race.</summary>
    private readonly Lock _runGate = new();

    private async Task ScanCoreAsync()
    {
        try
        {
            UpdateFolderWarning();
            if (FolderWarningBlocksScan())
            {
                SyncRaces([]);
                return;
            }

            var resultsFolder = Preferences.ResultsFolder;
            if (_scanner is null || _scanner.Directory != resultsFolder)
            {
                _scanner = new LifFolderScanner(resultsFolder, Settle, Reread);
            }

            var scanner = _scanner;
            var eventsFolder = Preferences.EventsFolder;
            var outputFolder = Preferences.OutputFolder;
            var logFolder = LogFolder;
            var rows = await Task.Run(() =>
            {
                var races = scanner.Scan(DateTime.UtcNow);
                IReadOnlyList<string> events = [];
                try
                {
                    events = Directory.Exists(eventsFolder) ? EventFiles.List(eventsFolder) : [];
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // The events folder is on a network drive that is gone for a moment. The next scan tries again.
                }

                var images = ImagesIn(outputFolder);
                var logs = ExportLogs.List(logFolder);
                return races.Select(race => (Race: race, Event: EventFiles.Find(events, race),
                    Images: images.TryGetValue(TemporaryFolders.SafeName(race.RaceNumber), out var list) ? list : (IReadOnlyList<ExportedImage>)[],
                    Logs: logs.TryGetValue(TemporaryFolders.SafeName(race.RaceNumber), out var raceLogs) ? raceLogs : (IReadOnlyList<ExportLog>)[])).ToList();
            });
            SyncRaces(rows);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The results folder is gone or cannot be read: UpdateFolderWarning says so at the next scan.
            FolderWarning = L.Format("ResultsFolderMissing", Preferences.ResultsFolder);
        }
        finally
        {
            OnPropertyChanged(nameof(ShowEmptyHint));
        }
    }

    private bool CanExport() =>
        !IsExporting && SelectedRace is { HasEventFile: true } && FolderWarning is null && Directory.Exists(Preferences.OutputFolder);

    /// <summary>Exports the selected race: one finished image per camera in the output folder.</summary>
    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task Export()
    {
        if (SelectedRace is not { } row)
        {
            return;
        }

        var exported = await ExportRowAsync(row, automatic: false);
        if (SelectedRace != row)
        {
            return;
        }

        if (exported)
        {
            // Show the new images.
            ShowCamera(1);
            DetailTab = 1;
        }
        else if (row.Logs.Count > 0 && Preferences.WriteLog)
        {
            // Show what FinishLynx was sent and replied.
            ShowLog(newest: true);
            DetailTab = 2;
        }
    }

    /// <summary>
    /// True: each settled <c>.lif</c> newer than its race's first image (or with no image) is exported, oldest change first.
    /// Off at each start. Reason: an export takes over the render FinishLynx, so the operator turns it on only when nobody uses that copy.
    /// </summary>
    [ObservableProperty]
    public partial bool AutoExport { get; set; }

    partial void OnAutoExportChanged(bool value)
    {
        _autoFailed.Clear();
        if (value)
        {
            _ = RefreshAsync();
        }
    }

    /// <summary>The <c>.lif</c> write time of each race whose automatic export failed. Reason: it is tried again only when the file changes.</summary>
    private readonly Dictionary<string, DateTime> _autoFailed = new(StringComparer.Ordinal);


    /// <summary>The next race to export automatically, or null: one with an event file and a finisher whose .lif is newer than its first image.</summary>
    private RaceRow? NextAutoExport() => Races
        .Where(row => row.HasEventFile && row.Finishers > 0 && row.Race.WriteTimeUtc is { } lifTime
            && (row.LastExport is not { } exported || lifTime > exported.ToUniversalTime())
            && !(_autoFailed.TryGetValue(row.LifPath, out var failed) && failed == lifTime))
        .OrderBy(row => row.Race.WriteTimeUtc)
        .FirstOrDefault();

    /// <summary>Exports, one at a time, each race that <see cref="NextAutoExport"/> gives, while auto-export is on. A call during a run waits for that run.</summary>
    private Task RunAutoExportAsync()
    {
        lock (_runGate)
        {
            return _autoRun is { IsCompleted: false } running ? running : _autoRun = RunAutoExportCoreAsync();
        }
    }

    private async Task RunAutoExportCoreAsync()
    {
        {
            while (AutoExport && !IsExporting && FolderWarning is null && Directory.Exists(Preferences.OutputFolder) && NextAutoExport() is { } row)
            {
                var lifTime = row.Race.WriteTimeUtc!.Value;
                if (!await ExportRowAsync(row, automatic: true))
                {
                    _autoFailed[row.LifPath] = lifTime;
                }
            }
        }
    }

    /// <summary>Exports a race and shows the result. False if it failed. Then reads the folders again, so the race shows its new images.</summary>
    private async Task<bool> ExportRowAsync(RaceRow row, bool automatic)
    {
        if (row.EventFile.Path is not { } eventFile)
        {
            return false;
        }

        IsExporting = true;
        var raceNumber = row.RaceNumber;
        var settings = new ExportSettings(Preferences.OutputFolder, Preferences.ResultsFolder, Settings.EffectiveTemporaryFolder, Settings.EffectiveTemporaryFolderForLynx,
            new RenderOptions(Preferences.CropToFinish, Preferences.Margin, Preferences.LineColour, Preferences.LineOutline, Preferences.SplitColour))
        {
            LogFolder = Preferences.WriteLog ? LogFolder : null,
            FinishLabel = Preferences.FinishLabel,
            ShowSplits = Preferences.ShowSplits,
            SplitLabel = Preferences.SplitLabel,
            Texts = new ExportTexts(L["ImageCamera"], L["ImageExported"], "{0}  {1}", L["ImageNotInImage"], L["ImageApproximate"], L["ImageNoPlace"]),
        };
        var exported = false;

        // A progress report that comes after the result is ignored. Reason: reports are posted, and a late one must not replace the result.
        var finished = false;
        var gate = new Lock();
        var progress = new Progress<ExportProgress>(step =>
        {
            lock (gate)
            {
                if (!finished)
                {
                    ShowProgress(step);
                }
            }
        });
        void Finish(Action show)
        {
            lock (gate)
            {
                finished = true;
                show();
            }
        }

        try
        {
            var result = await Task.Run(() => _newExport(Preferences).RunAsync(row.LifPath, eventFile, raceNumber, settings, progress));
            Finish(() => ShowDone(raceNumber, row.Race, result, automatic));
            exported = true;
        }
        catch (ExportException e)
        {
            Finish(() => ShowError((automatic ? L.Format("AutoExportFailed", raceNumber) + " " : "") + ErrorText(e) + " " + e.Detail + (e.ExportFolder is { } folder ? " " + L.Format("ErrorCopyKept", folder) + (Preferences.WriteLog ? " " + L["ErrorSeeLog"] : "") : "")));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Finish(() => ShowError(L["ErrorUnexpected"] + " " + e.Message));
        }
        finally
        {
            IsExporting = false;
        }

        await ScanAsync();
        return exported;
    }

    /// <summary>Deletes the temporary export folders of earlier runs. FinishLynx can have the last one open: it is left for next time.</summary>
    public Task CleanUpTemporaryFoldersAsync()
    {
        var folders = new[] { Settings.EffectiveTemporaryFolder, TemporaryFolders.Default, TemporaryFolders.Legacy }.Distinct(StringComparer.Ordinal).ToList();
        return Task.Run(() =>
        {
            foreach (var folder in folders)
            {
                TemporaryFolders.CleanUp(folder, keep: null);
            }
        });
    }

    private string ErrorText(ExportException e) => e.Failure switch
    {
        ExportFailure.TemporaryFolder => L["ErrorTemporaryFolder"],
        ExportFailure.Copy => L["ErrorCopy"],
        ExportFailure.ReadResults => L["ErrorReadResults"],
        ExportFailure.Connect => L.Format("ErrorConnect", $"{Preferences.LynxHost}:{Preferences.LynxPort.ToString(CultureInfo.InvariantCulture)}"),
        ExportFailure.OpenEvent => L["ErrorOpenEvent"],
        ExportFailure.NoImage => L["ErrorNoImage"],
        ExportFailure.Camera => L.Format("ErrorCamera", e.Window),
        ExportFailure.ExportImage => L.Format("ErrorExportImage", e.Window),
        ExportFailure.WriteImage => L.Format("ErrorWriteImage", e.Window),
        _ => L["ErrorUnexpected"],
    };

    private void ShowProgress(ExportProgress progress) => ShowMessage(MessageKind.Info, progress.Stage switch
    {
        ExportStage.Copying => L.Format("ProgressCopying", progress.RaceNumber),
        ExportStage.Connecting => L["ProgressConnecting"],
        ExportStage.OpeningEvent => L["ProgressOpening"],
        ExportStage.FindingCameras => L["ProgressFindingCameras"],
        ExportStage.Camera => L.Format("ProgressCamera", progress.Window, progress.WindowCount),
        _ => L["ProgressCleaningUp"],
    }, hasFolder: false);

    private void ShowDone(string raceNumber, LifRace race, ExportResult result, bool automatic)
    {
        var notes = new List<string>();
        if (!race.Finishers.Any())
        {
            notes.Add(L["NoteNoFinishers"]);
        }

        foreach (var camera in result.Cameras)
        {
            notes.AddRange(camera.NotInImage.Select(label => L.Format("NoteNotInImage", camera.Window, label)));
            notes.AddRange(camera.Approximate.Select(label => L.Format("NoteApproximate", camera.Window, label)));
        }

        var text = string.Join(" ", [L.Format(automatic ? "AutoExportDone" : "ExportDone", raceNumber, Preferences.OutputFolder), .. notes]);
        ShowMessage(notes.Count == 0 ? MessageKind.Success : MessageKind.Warning, text, hasFolder: true);
    }

    private void ShowError(string text) => ShowMessage(MessageKind.Error, text, hasFolder: false);

    private void ShowMessage(MessageKind kind, string text, bool hasFolder)
    {
        MessageKind = kind;
        Message = text;
        MessageTime = L.Time(DateTime.Now);
        MessageHasFolder = hasFolder;
    }

    private void OnSettingsChanged()
    {
        UpdateFolderWarning();
        ExportCommand.NotifyCanExecuteChanged();
        _ = RefreshAsync();
    }

    /// <summary>Sets <see cref="FolderWarning"/> to the first folder that is not set or is missing, or null.</summary>
    private void UpdateFolderWarning()
    {
        FolderWarning = Check(Preferences.ResultsFolder, "ResultsFolderNotSet", "ResultsFolderMissing")
                        ?? Check(Preferences.EventsFolder, "EventsFolderNotSet", "EventsFolderMissing")
                        ?? Check(Preferences.OutputFolder, "OutputFolderNotSet", "OutputFolderMissing");
        ExportCommand.NotifyCanExecuteChanged();

        string? Check(string folder, string notSet, string missing) =>
            folder.Length == 0 ? L[notSet] : !Directory.Exists(folder) ? L.Format(missing, folder) : null;
    }

    /// <summary>True if the results folder cannot be read. Other missing folders still show the races.</summary>
    private bool FolderWarningBlocksScan() => Preferences.ResultsFolder.Length == 0 || !Directory.Exists(Preferences.ResultsFolder);

    /// <summary>The finished images in the output folder (<c>&lt;race&gt;-cam&lt;n&gt;.jpg</c>), by race file name part, in camera order.</summary>
    private static Dictionary<string, IReadOnlyList<ExportedImage>> ImagesIn(string outputFolder)
    {
        var images = new Dictionary<string, List<ExportedImage>>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (outputFolder.Length > 0 && Directory.Exists(outputFolder))
            {
                foreach (var file in new DirectoryInfo(outputFolder).EnumerateFiles("*-cam*.jpg"))
                {
                    var name = Path.GetFileNameWithoutExtension(file.Name);
                    var at = name.LastIndexOf("-cam", StringComparison.OrdinalIgnoreCase);
                    if (at > 0 && int.TryParse(name[(at + 4)..], NumberStyles.None, CultureInfo.InvariantCulture, out var camera))
                    {
                        var race = name[..at];
                        if (!images.TryGetValue(race, out var list))
                        {
                            images[race] = list = [];
                        }

                        list.Add(new ExportedImage(camera, file.FullName, file.LastWriteTime));
                    }
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The output folder is on a network drive that is gone for a moment. The next scan tries again.
        }

        return images.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<ExportedImage>)[.. pair.Value.OrderBy(image => image.Camera)], StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Makes the race list the same as <paramref name="races"/>, in its order. A row that stays keeps its object, so the selection stays.</summary>
    private void SyncRaces(IReadOnlyList<(LifRace Race, EventFileMatch Event, IReadOnlyList<ExportedImage> Images, IReadOnlyList<ExportLog> Logs)> races)
    {
        var existing = Races.ToDictionary(row => row.LifPath, StringComparer.Ordinal);
        var folder = Preferences.ResultsFolder;
        for (var i = 0; i < races.Count; i++)
        {
            var (race, eventFile, images, logs) = races[i];
            var path = Path.Combine(folder, race.FileName);
            if (!existing.TryGetValue(path, out var row))
            {
                row = new RaceRow(L, path);
                existing[path] = row;
                Races.Insert(i, row);
            }
            else if (Races.IndexOf(row) is var index && index != i)
            {
                Races.Move(index, i);
            }

            row.Update(race, eventFile, images, logs);
        }

        while (Races.Count > races.Count)
        {
            if (Races[^1] == SelectedRace)
            {
                SelectedRace = null;
            }

            Races.RemoveAt(Races.Count - 1);
        }

        ExportCommand.NotifyCanExecuteChanged();
    }
}

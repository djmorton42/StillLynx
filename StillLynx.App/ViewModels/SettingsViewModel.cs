using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StillLynx.App.Localization;
using StillLynx.App.Services;
using StillLynx.Core.Export;
using StillLynx.Core.Lynx;
using StillLynx.Core.Render;
using StillLynx.Core.RemoteControl;

namespace StillLynx.App.ViewModels;

/// <summary>
/// The Settings window. Each change is saved at once and takes effect at once, so the window has no OK or Cancel.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly UserPreferences _preferences;
    private readonly UserPreferencesStore _store;
    private readonly IDialogs _dialogs;
    private readonly Func<string, int, CancellationToken, Task<ILynxRemote>> _connect;

    public SettingsViewModel(Localizer localizer, UserPreferences preferences, UserPreferencesStore store, IDialogs dialogs,
        Func<string, int, CancellationToken, Task<ILynxRemote>>? connect = null)
    {
        L = localizer;
        // The default legend texts are in the language of the app.
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(FinishLegend));
            OnPropertyChanged(nameof(SplitLegend));
        };
        _preferences = preferences;
        _store = store;
        _dialogs = dialogs;
        _connect = connect ?? (async (host, port, cancellationToken) =>
            await LynxRemoteClient.ConnectAsync(host, port, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), cancellationToken));
        PortText = preferences.LynxPort.ToString(CultureInfo.InvariantCulture);
        MarginText = preferences.Margin.ToString(CultureInfo.InvariantCulture);
        GapMarginText = preferences.GapMargin.ToString(CultureInfo.InvariantCulture);
        FinishColour = new ColourChoice(localizer, () => _preferences.LineColour, value => Set(value, _preferences.LineColour, v => _preferences.LineColour = v, property: null));
        SplitColour = new ColourChoice(localizer, () => _preferences.SplitColour, value => Set(value, _preferences.SplitColour, v => _preferences.SplitColour = v, property: null));
    }

    public Localizer L { get; }

    /// <summary>A setting changed. The main window checks the folders and reads the races again.</summary>
    public event EventHandler? Changed;

    public UserPreferences Preferences => _preferences;

    /// <summary>Saves the preferences, for a change made outside this window (the language).</summary>
    public void Save() => _store.Save(_preferences);

    public string ResultsFolder
    {
        get => _preferences.ResultsFolder;
        set => Set(value.Trim(), _preferences.ResultsFolder, v => _preferences.ResultsFolder = v);
    }

    public string EventsFolder
    {
        get => _preferences.EventsFolder;
        set => Set(value.Trim(), _preferences.EventsFolder, v => _preferences.EventsFolder = v);
    }

    public string OutputFolder
    {
        get => _preferences.OutputFolder;
        set => Set(value.Trim(), _preferences.OutputFolder, v => _preferences.OutputFolder = v);
    }

    /// <summary>The port as typed. A valid port is saved at once; an invalid one shows <see cref="PortError"/> and is not saved.</summary>
    [ObservableProperty]
    public partial string PortText { get; set; }

    [ObservableProperty]
    public partial string? PortError { get; private set; }

    partial void OnPortTextChanged(string value)
    {
        if (int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is >= 1 and <= 65535)
        {
            PortError = null;
            Set(port, _preferences.LynxPort, v => _preferences.LynxPort = v, property: null);
        }
        else
        {
            PortError = L["PortInvalid"];
        }
    }

    [ObservableProperty]
    public partial string MarginText { get; set; }

    [ObservableProperty]
    public partial string? MarginError { get; private set; }

    [ObservableProperty]
    public partial string GapMarginText { get; set; }

    [ObservableProperty]
    public partial string? GapMarginError { get; private set; }

    partial void OnGapMarginTextChanged(string value)
    {
        if (int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var margin) && margin is >= 0 and <= 10000)
        {
            GapMarginError = null;
            Set(margin, _preferences.GapMargin, v => _preferences.GapMargin = v, property: null);
        }
        else
        {
            GapMarginError = L["MarginInvalid"];
        }
    }

    public bool CutGaps
    {
        get => _preferences.CutGaps;
        set
        {
            Set(value, _preferences.CutGaps, v => _preferences.CutGaps = v);
            OnPropertyChanged(nameof(CutGapsActive));
        }
    }

    /// <summary>True when gaps are cut: cropping is on and so is cutting. The gap margin can be changed only then.</summary>
    public bool CutGapsActive => CropToFinish && CutGaps;

    partial void OnMarginTextChanged(string value)
    {
        if (int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var margin) && margin is >= 0 and <= 10000)
        {
            MarginError = null;
            Set(margin, _preferences.Margin, v => _preferences.Margin = v, property: null);
        }
        else
        {
            MarginError = L["MarginInvalid"];
        }
    }

    /// <summary>The colour of the finish lines.</summary>
    public ColourChoice FinishColour { get; }

    /// <summary>The colour of the split lines.</summary>
    public ColourChoice SplitColour { get; }

    /// <summary>True: a line at each result's last split too.</summary>
    public bool ShowSplits
    {
        get => _preferences.ShowSplits;
        set => Set(value, _preferences.ShowSplits, v => _preferences.ShowSplits = v);
    }

    /// <summary>The template of the finish labels. Saved at once; the preview uses a sample result.</summary>
    public string FinishLabel
    {
        get => _preferences.FinishLabel;
        set
        {
            Set(value, _preferences.FinishLabel, v => _preferences.FinishLabel = v);
            OnPropertyChanged(nameof(FinishLabelPreview));
        }
    }

    /// <summary>The template of the split labels.</summary>
    public string SplitLabel
    {
        get => _preferences.SplitLabel;
        set
        {
            Set(value, _preferences.SplitLabel, v => _preferences.SplitLabel = v);
            OnPropertyChanged(nameof(SplitLabelPreview));
        }
    }

    /// <summary>The finish label of a sample result: <c>Example: L4  1:45.121</c>.</summary>
    public string FinishLabelPreview => L.Format("SettingsLabelPreview", LabelTemplate.Format(FinishLabel, SampleResult));

    public string SplitLabelPreview => L.Format("SettingsLabelPreview", LabelTemplate.Format(SplitLabel, SampleResult, SampleResult.LastSplit));

    /// <summary>The result the previews use: lane 4 of a 1000 m final.</summary>
    internal static LifResult SampleResult { get; } = new("1", "203651", 4, "WANG", "Jianing", "ON", "1:45.121", "0.258")
    {
        Splits = LifSplit.ParseList("1:24.614 (10.181),1:34.809 (10.195),1:45.119 (10.310)"),
    };

    /// <summary>The fields the label editor offers: the text to insert and its name.</summary>
    public IReadOnlyList<LabelField> LabelFields => [.. LabelTemplate.Fields.Select(name => new LabelField("{" + name + "}", L["Field_" + name]))];

    /// <summary>The legend text of the finish lines: the setting, or "Finish" in the app's language. Empty: no legend entry.</summary>
    public string FinishLegend
    {
        get => _preferences.FinishLegend ?? L["ImageLegendFinish"];
        set => Set<string?>(value, _preferences.FinishLegend, v => _preferences.FinishLegend = v);
    }

    /// <summary>The legend text of the split lines: the setting, or "Last split" in the app's language. Empty: no legend entry.</summary>
    public string SplitLegend
    {
        get => _preferences.SplitLegend ?? L["ImageLegendSplit"];
        set => Set<string?>(value, _preferences.SplitLegend, v => _preferences.SplitLegend = v);
    }

    /// <summary>Puts the default templates and legend texts back.</summary>
    [RelayCommand]
    private void ResetLabels()
    {
        FinishLabel = LabelTemplate.DefaultFinish;
        SplitLabel = LabelTemplate.DefaultSplit;
        Set<string?>(null, _preferences.FinishLegend, v => _preferences.FinishLegend = v, nameof(FinishLegend));
        Set<string?>(null, _preferences.SplitLegend, v => _preferences.SplitLegend = v, nameof(SplitLegend));
    }

    public bool WriteLog
    {
        get => _preferences.WriteLog;
        set => Set(value, _preferences.WriteLog, v => _preferences.WriteLog = v);
    }

    public bool LineOutline
    {
        get => _preferences.LineOutline;
        set => Set(value, _preferences.LineOutline, v => _preferences.LineOutline = v);
    }

    public bool SplitOutline
    {
        get => _preferences.SplitOutline;
        set => Set(value, _preferences.SplitOutline, v => _preferences.SplitOutline = v);
    }

    public bool FinishDashed
    {
        get => _preferences.FinishDashed;
        set => Set(value, _preferences.FinishDashed, v => _preferences.FinishDashed = v);
    }

    public bool SplitDashed
    {
        get => _preferences.SplitDashed;
        set => Set(value, _preferences.SplitDashed, v => _preferences.SplitDashed = v);
    }

    public bool CropToFinish
    {
        get => _preferences.CropToFinish;
        set
        {
            Set(value, _preferences.CropToFinish, v => _preferences.CropToFinish = v);
            OnPropertyChanged(nameof(FullImage));
            OnPropertyChanged(nameof(CutGapsActive));
        }
    }

    public bool FullImage
    {
        get => !CropToFinish;
        set => CropToFinish = !value;
    }


    [ObservableProperty]
    public partial string? TestResult { get; private set; }

    [ObservableProperty]
    public partial MessageKind TestResultKind { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TestConnectionCommand), nameof(SendCommandCommand))]
    public partial bool IsTesting { get; private set; }

    [RelayCommand]
    private async Task BrowseResultsFolder()
    {
        if (await _dialogs.PickFolderAsync(L["SettingsResultsFolder"].Replace("_", "", StringComparison.Ordinal), ResultsFolder) is { } folder)
        {
            ResultsFolder = folder;
            // The events are often in the same folder.
            if (EventsFolder.Length == 0)
            {
                EventsFolder = folder;
            }
        }
    }

    [RelayCommand]
    private async Task BrowseEventsFolder()
    {
        if (await _dialogs.PickFolderAsync(L["SettingsEventsFolder"].Replace("_", "", StringComparison.Ordinal), EventsFolder.Length > 0 ? EventsFolder : ResultsFolder) is { } folder)
        {
            EventsFolder = folder;
        }
    }

    [RelayCommand]
    private async Task BrowseOutputFolder()
    {
        if (await _dialogs.PickFolderAsync(L["SettingsOutputFolder"].Replace("_", "", StringComparison.Ordinal), OutputFolder) is { } folder)
        {
            OutputFolder = folder;
        }
    }

    private bool CanTestConnection() => !IsTesting;

    /// <summary>A remote-control command to send by hand, for the checks on equipment. The reply shows in <see cref="TestResult"/>.</summary>
    [ObservableProperty]
    public partial string CommandText { get; set; } = "Command=ImageGetInfo;Window=1;Options=;";

    /// <summary>Connects to FinishLynx and sends <c>ImageGetInfo</c> for window 1. Shows the reply or the error.</summary>
    [RelayCommand(CanExecute = nameof(CanTestConnection))]
    private Task TestConnection() => SendAsync(LynxCommands.Format("ImageGetInfo", ("Window", "1"), ("Options", "")));

    /// <summary>Sends <see cref="CommandText"/> as it is and shows the reply. Reason: the checks on the FinishLynx computer need no other tool.</summary>
    [RelayCommand(CanExecute = nameof(CanTestConnection))]
    private Task SendCommand() => SendAsync(CommandText.Trim());

    private async Task SendAsync(string command)
    {
        if (command.Length == 0)
        {
            return;
        }

        IsTesting = true;
        TestResultKind = MessageKind.Info;
        TestResult = L["TestRunning"];
        try
        {
            await using var remote = await _connect(_preferences.LynxHost, _preferences.LynxPort, CancellationToken.None);
            var reply = await remote.SendAsync(command);
            TestResultKind = MessageKind.Success;
            TestResult = L.Format("TestOk", $"Reply={reply.Status};" + string.Concat(reply.Values.Select(pair => $"{pair.Key}={pair.Value};"))) + "\n" + command;
        }
        catch (LynxRemoteException e)
        {
            TestResultKind = MessageKind.Warning;
            TestResult = L.Format("TestError", e.Status) + "\n" + command;
        }
        catch (Exception e) when (e is System.Net.Sockets.SocketException or TimeoutException or IOException or ArgumentException)
        {
            TestResultKind = MessageKind.Error;
            TestResult = L.Format("TestFailed", e.Message);
        }
        finally
        {
            IsTesting = false;
        }
    }

    private void Set<T>(T value, T current, Action<T> apply, [System.Runtime.CompilerServices.CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(value, current))
        {
            return;
        }

        apply(value);
        _store.Save(_preferences);
        // The port and the margin are typed: their text properties tell the view already.
        if (property is not null)
        {
            OnPropertyChanged(property);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>
/// A colour setting: a text box (<c>#RRGGBB</c>), a swatch of the saved colour, and preset swatches.
/// A valid colour is saved at once; an invalid one shows <see cref="Error"/> and is not saved.
/// </summary>
public sealed partial class ColourChoice : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly Func<string> _saved;
    private readonly Action<string> _save;

    public ColourChoice(Localizer localizer, Func<string> saved, Action<string> save)
    {
        _localizer = localizer;
        _saved = saved;
        _save = save;
        Text = saved();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    public partial string Text { get; set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    partial void OnTextChanged(string value)
    {
        if (RenderOptions.ParseColour(value) is { } colour)
        {
            Error = null;
            _save($"#{colour.Red:X2}{colour.Green:X2}{colour.Blue:X2}");
        }
        else
        {
            Error = _localizer["LineColourInvalid"];
        }
    }

    /// <summary>The saved colour.</summary>
    public string Preview => _saved();

    /// <summary>The colours offered as swatches.</summary>
    public IReadOnlyList<string> Presets { get; } = ["#FFE000", "#FF2020", "#00E5FF", "#FF00FF", "#40FF40", "#FFFFFF"];

    [RelayCommand]
    private void Choose(string colour) => Text = colour;
}

/// <summary>A field the label editor offers: the text to insert, such as <c>{lane}</c>, and its name.</summary>
public sealed record LabelField(string Token, string Name);

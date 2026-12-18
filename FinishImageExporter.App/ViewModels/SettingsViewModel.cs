using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinishImageExporter.App.Localization;
using FinishImageExporter.App.Services;
using FinishImageExporter.Core.Export;
using FinishImageExporter.Core.RemoteControl;

namespace FinishImageExporter.App.ViewModels;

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
        _preferences = preferences;
        _store = store;
        _dialogs = dialogs;
        _connect = connect ?? (async (host, port, cancellationToken) =>
            await LynxRemoteClient.ConnectAsync(host, port, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), cancellationToken));
        PortText = preferences.LynxPort.ToString(CultureInfo.InvariantCulture);
        MarginText = preferences.Margin.ToString(CultureInfo.InvariantCulture);
        LineColourText = preferences.LineColour;
        L.PropertyChanged += (_, _) => OnPropertyChanged(nameof(TemporaryFolderHelp));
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

    public string TemporaryFolder
    {
        get => _preferences.TemporaryFolder;
        set => Set(value.Trim(), _preferences.TemporaryFolder, v => _preferences.TemporaryFolder = v);
    }

    public string TemporaryFolderForLynx
    {
        get => _preferences.TemporaryFolderForLynx;
        set => Set(value.Trim(), _preferences.TemporaryFolderForLynx, v => _preferences.TemporaryFolderForLynx = v);
    }

    public string LynxHost
    {
        get => _preferences.LynxHost;
        set => Set(value.Trim(), _preferences.LynxHost, v => _preferences.LynxHost = v);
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

    /// <summary>The line colour as typed. A valid colour (<c>#RRGGBB</c>) is saved at once; an invalid one shows <see cref="LineColourError"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LineColourPreview))]
    public partial string LineColourText { get; set; }

    [ObservableProperty]
    public partial string? LineColourError { get; private set; }

    partial void OnLineColourTextChanged(string value)
    {
        if (Core.Render.RenderOptions.ParseColour(value) is { } colour)
        {
            LineColourError = null;
            Set($"#{colour.Red:X2}{colour.Green:X2}{colour.Blue:X2}", _preferences.LineColour, v => _preferences.LineColour = v, property: null);
        }
        else
        {
            LineColourError = L["LineColourInvalid"];
        }
    }

    /// <summary>The saved line colour, for the swatch beside the box.</summary>
    public string LineColourPreview => _preferences.LineColour;

    /// <summary>The colours offered as swatches.</summary>
    public IReadOnlyList<string> LineColourPresets { get; } = ["#FFE000", "#FF2020", "#00E5FF", "#FF00FF", "#40FF40", "#FFFFFF"];

    [RelayCommand]
    private void ChooseLineColour(string colour) => LineColourText = colour;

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

    public bool CropToFinish
    {
        get => _preferences.CropToFinish;
        set
        {
            Set(value, _preferences.CropToFinish, v => _preferences.CropToFinish = v);
            OnPropertyChanged(nameof(FullImage));
        }
    }

    public bool FullImage
    {
        get => !CropToFinish;
        set => CropToFinish = !value;
    }

    /// <summary>The temporary folder the export uses: the setting, or the default.</summary>
    public string EffectiveTemporaryFolder => _preferences.TemporaryFolder.Length > 0 ? _preferences.TemporaryFolder : TemporaryFolders.Default;

    public string TemporaryFolderHelp => L.Format("SettingsTemporaryHelp", TemporaryFolders.Default);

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

    [RelayCommand]
    private async Task BrowseTemporaryFolder()
    {
        if (await _dialogs.PickFolderAsync(L["SettingsTemporaryFolder"].Replace("_", "", StringComparison.Ordinal), EffectiveTemporaryFolder) is { } folder)
        {
            TemporaryFolder = folder;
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
            await using var remote = await _connect(LynxHost, _preferences.LynxPort, CancellationToken.None);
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

        if (property is nameof(TemporaryFolder))
        {
            OnPropertyChanged(nameof(EffectiveTemporaryFolder));
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}

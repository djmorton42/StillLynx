namespace FinishImageExporter.App.Services;

/// <summary>The operator's settings, kept between runs of the app.</summary>
public sealed class UserPreferences
{
    /// <summary>The UI language: "en" or "fr".</summary>
    public string Language { get; set; } = "en";

    /// <summary>The folder with the <c>.lif</c> files.</summary>
    public string ResultsFolder { get; set; } = "";

    /// <summary>The folder with the <c>.evn</c> and <c>.iNN</c> files. Often the same as the results folder.</summary>
    public string EventsFolder { get; set; } = "";

    /// <summary>The host of the render FinishLynx.</summary>
    public string LynxHost { get; set; } = "127.0.0.1";

    /// <summary>The remote-control port of the render FinishLynx.</summary>
    public int LynxPort { get; set; } = 7001;

    /// <summary>True: each export writes remote-control.log to its temporary folder.</summary>
    public bool WriteLog { get; set; } = true;

    /// <summary>Where the finished images go.</summary>
    public string OutputFolder { get; set; } = "";

    /// <summary>Where events are copied for FinishLynx. Empty: the default in the local application data folder.</summary>
    public string TemporaryFolder { get; set; } = "";

    /// <summary>The temporary folder as the render FinishLynx sees it. Empty: the same path. Only when the app runs on another computer.</summary>
    public string TemporaryFolderForLynx { get; set; } = "";

    /// <summary>True: the render FinishLynx is on another computer, so the temporary folder is a shared folder and <see cref="TemporaryFolderForLynx"/> is its path there.</summary>
    public bool LynxOnOtherComputer { get; set; }

    /// <summary>True: crop around the finish. False: the full image.</summary>
    public bool CropToFinish { get; set; } = true;

    /// <summary>Pixels kept on each side of the finish lines when cropping.</summary>
    public int Margin { get; set; } = 300;

    /// <summary>The colour of the finish lines, as <c>#RRGGBB</c>.</summary>
    public string LineColour { get; set; } = Core.Render.RenderOptions.DefaultLineColour;

    /// <summary>The colour of the split lines, as <c>#RRGGBB</c>.</summary>
    public string SplitColour { get; set; } = Core.Render.RenderOptions.DefaultSplitColour;

    /// <summary>True: a line at each result's last split too.</summary>
    public bool ShowSplits { get; set; } = true;

    /// <summary>The template of the finish labels.</summary>
    public string FinishLabel { get; set; } = Core.Render.LabelTemplate.DefaultFinish;

    /// <summary>The template of the split labels.</summary>
    public string SplitLabel { get; set; } = Core.Render.LabelTemplate.DefaultSplit;

    /// <summary>True: a dark outline on each side of the finish lines.</summary>
    public bool LineOutline { get; set; } = true;
}

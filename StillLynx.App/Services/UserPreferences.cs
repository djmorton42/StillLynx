namespace StillLynx.App.Services;

/// <summary>The operator's settings, kept between runs of the app.</summary>
public sealed class UserPreferences
{
    /// <summary>The UI language: "en" or "fr".</summary>
    public string Language { get; set; } = "en";

    /// <summary>The folder with the <c>.lif</c> files.</summary>
    public string ResultsFolder { get; set; } = "";

    /// <summary>The folder with the <c>.evn</c> and <c>.iNN</c> files. Often the same as the results folder.</summary>
    public string EventsFolder { get; set; } = "";

    /// <summary>FinishLynx runs on this computer. Reason: one computer keeps the paths and folders simple.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string LynxHost => "127.0.0.1";

    /// <summary>The remote-control port of the render FinishLynx.</summary>
    public int LynxPort { get; set; } = 7001;

    /// <summary>True: each export writes a log of its remote-control commands to the log folder.</summary>
    public bool WriteLog { get; set; } = true;

    /// <summary>Where the finished images go.</summary>
    public string OutputFolder { get; set; } = "";

    /// <summary>True: crop around the finish. False: the full image.</summary>
    public bool CropToFinish { get; set; } = true;

    /// <summary>Pixels kept on each side of the finish lines when cropping.</summary>
    public int Margin { get; set; } = 300;

    /// <summary>True: when cropping, long stretches between finish lines are cut out.</summary>
    public bool CutGaps { get; set; }

    /// <summary>Pixels kept on each side of a cut.</summary>
    public int GapMargin { get; set; } = 150;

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

    /// <summary>The legend text of the finish lines. Null: "Finish" in the language of the app. Empty: no legend entry.</summary>
    public string? FinishLegend { get; set; }

    /// <summary>The legend text of the split lines. Null: "Last split" in the language of the app. Empty: no legend entry.</summary>
    public string? SplitLegend { get; set; }

    /// <summary>True: a dark outline on each side of the finish lines.</summary>
    public bool LineOutline { get; set; } = true;

    /// <summary>True: a dark outline on each side of the split lines.</summary>
    public bool SplitOutline { get; set; } = true;

    /// <summary>True: the finish lines are dashed. False: solid.</summary>
    public bool FinishDashed { get; set; }

    /// <summary>True: the split lines are dashed. False: solid.</summary>
    public bool SplitDashed { get; set; }
}

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FinishImageExporter.Core.Lynx;

namespace FinishImageExporter.Core.Render;

/// <summary>
/// The text of a line's label, from a template such as <c>{skater}  {time}</c>. A field is a name in braces, any case.
/// A name that is not a field stays as typed, so a mistake shows on the image instead of vanishing.
/// </summary>
public static partial class LabelTemplate
{
    public const string DefaultFinish = "{skater}  {time}";
    public const string DefaultSplit = "{skater}  {split}";

    /// <summary>The fields, in the order the editor offers them.</summary>
    public static IReadOnlyList<string> Fields { get; } = ["skater", "lane", "place", "id", "last", "first", "affiliation", "time", "delta", "split", "lap"];

    /// <summary>The label of <paramref name="result"/>. <paramref name="split"/> gives <c>{split}</c> and <c>{lap}</c>; without it they are empty.</summary>
    public static string Format(string template, LifResult result, LifSplit? split = null)
    {
        var text = FieldPattern().Replace(template, match => Value(match.Groups[1].Value.ToLowerInvariant(), result, split) ?? match.Value);
        // Two spaces between fields are kept (they are the default gap); an empty field does not leave a run of spaces or an end space.
        return MultipleSpaces().Replace(text, "  ").Trim();
    }

    private static string? Value(string field, LifResult result, LifSplit? split) => field switch
    {
        "skater" => result.Lane is { } lane ? "L" + lane.ToString(CultureInfo.InvariantCulture) : "#" + result.Id,
        "lane" => result.Lane?.ToString(CultureInfo.InvariantCulture) ?? "",
        "place" => result.Place,
        "id" => result.Id,
        "last" => result.LastName,
        "first" => result.FirstName,
        "affiliation" => result.Affiliation,
        "time" => result.Time,
        "delta" => result.Delta,
        "split" => split?.Time ?? "",
        "lap" => split?.Lap ?? "",
        _ => null,
    };

    [GeneratedRegex(@"\{([A-Za-z]+)\}")]
    private static partial Regex FieldPattern();

    [GeneratedRegex(" {3,}")]
    private static partial Regex MultipleSpaces();
}

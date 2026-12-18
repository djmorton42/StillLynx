using System.Text;

namespace FinishImageExporter.Core.RemoteControl;

/// <summary>A reply of FinishLynx: <c>Reply=Ok;Name=Value;…</c>.</summary>
/// <param name="Status"><c>Ok</c>, <c>Error</c> or <c>Unknown</c>.</param>
/// <param name="Values">The other <c>Name=Value</c> pairs, in the order of the reply.</param>
public sealed record LynxReply(string Status, IReadOnlyDictionary<string, string> Values)
{
    public bool IsOk => Status == "Ok";

    /// <summary>The value of <paramref name="name"/>, or null if the reply does not have it.</summary>
    public string? this[string name] => Values.TryGetValue(name, out var value) ? value : null;

    /// <summary>Reads a reply line. The line starts with <c>Reply=</c>.</summary>
    public static LynxReply Parse(string line)
    {
        var pairs = Pairs(line);
        var status = pairs.FirstOrDefault(pair => pair.Name == "Reply").Value ?? "";
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in pairs.Where(pair => pair.Name != "Reply"))
        {
            values[name] = value;
        }

        return new LynxReply(status, values);
    }

    /// <summary>The <c>Name=Value;</c> pairs of a packet. A value can be in double quotes, and then hold <c>;</c> and <c>=</c>.</summary>
    internal static List<(string Name, string Value)> Pairs(string packet)
    {
        var pairs = new List<(string, string)>();
        var name = new StringBuilder();
        var value = new StringBuilder();
        var inValue = false;
        var quoted = false;
        foreach (var c in packet)
        {
            if (quoted)
            {
                if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    value.Append(c);
                }
            }
            else if (c == '"' && inValue)
            {
                quoted = true;
            }
            else if (c == '=' && !inValue)
            {
                inValue = true;
            }
            else if (c == ';')
            {
                if (name.Length > 0)
                {
                    pairs.Add((name.ToString().Trim(), value.ToString()));
                }

                name.Clear();
                value.Clear();
                inValue = false;
            }
            else
            {
                (inValue ? value : name).Append(c);
            }
        }

        if (name.Length > 0 && name.ToString().Trim().Length > 0)
        {
            pairs.Add((name.ToString().Trim(), value.ToString()));
        }

        return pairs;
    }
}

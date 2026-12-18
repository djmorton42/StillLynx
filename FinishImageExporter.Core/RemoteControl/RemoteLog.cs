using System.Globalization;
using System.Text;

namespace FinishImageExporter.Core.RemoteControl;

/// <summary>
/// A log of a remote-control connection: each command sent and each piece of data received, as it came, with the time.
/// The export writes it to its folder (<c>remote-control.log</c>). Reason: FinishLynx gives no error details, and the raw replies show what it did.
/// </summary>
public sealed class RemoteLog
{
    private readonly Lock _lock = new();
    private readonly StringBuilder _text = new();

    /// <summary>Data sent to FinishLynx, with its line end.</summary>
    public void Sent(string data) => Add(">", data);

    /// <summary>Data as it came from FinishLynx: one read, which can be part of a line or several lines.</summary>
    public void Received(string data) => Add("<", data);

    public void Note(string text) => Add("#", text);

    public override string ToString()
    {
        lock (_lock)
        {
            return _text.ToString();
        }
    }

    /// <summary>Writes the log. A log that cannot be written is lost. Reason: it is for diagnosis and must not stop the export.</summary>
    public void TryWriteTo(string path)
    {
        try
        {
            File.WriteAllText(path, ToString());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Nothing to do.
        }
    }

    private void Add(string direction, string data)
    {
        // Line ends and other control characters are shown, so a reply split over reads or lines can be seen.
        var visible = new StringBuilder();
        foreach (var c in data)
        {
            visible.Append(c switch
            {
                '\r' => "\\r",
                '\n' => "\\n",
                < ' ' => $"\\x{(int)c:X2}",
                _ => c.ToString(),
            });
        }

        lock (_lock)
        {
            _text.Append(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)).Append(' ').Append(direction).Append(' ').Append(visible).Append('\n');
        }
    }
}

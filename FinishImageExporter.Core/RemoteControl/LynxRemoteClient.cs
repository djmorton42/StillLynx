using System.Net.Sockets;
using System.Text;

namespace FinishImageExporter.Core.RemoteControl;

/// <summary>
/// A TCP connection to the remote control of FinishLynx. One connection per export, closed at the end.
/// FinishLynx echoes every character it receives, then sends one reply line when the action is done.
/// </summary>
public sealed class LynxRemoteClient : ILynxRemote
{
    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly TimeSpan _commandTimeout;
    private readonly StringBuilder _received = new();
    private readonly byte[] _buffer = new byte[4096];

    // One command at a time. Reason: the protocol has no request IDs.
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);

    /// <summary>True after a timeout or a broken connection: the replies can no longer be matched to their commands.</summary>
    private bool _broken;

    /// <summary>
    /// True once FinishLynx needed a line feed to run a command. Until then a command ends with CR alone.
    /// Reason: FinishLynx ran a command at its CR, then read the LF as an empty packet, which repeats the last command: each command ran twice.
    /// </summary>
    private bool _needsLineFeed;

    /// <summary>How long to wait for the echo of a command that ends with CR alone before sending the LF.</summary>
    internal static TimeSpan EchoWait { get; set; } = TimeSpan.FromSeconds(1);

    private readonly RemoteLog? _log;

    private LynxRemoteClient(TcpClient tcp, TimeSpan commandTimeout, RemoteLog? log)
    {
        _log = log;
        _tcp = tcp;
        _stream = tcp.GetStream();
        _commandTimeout = commandTimeout;
    }

    /// <summary>Connects to FinishLynx.</summary>
    /// <exception cref="TimeoutException">No connection within <paramref name="connectTimeout"/>.</exception>
    /// <exception cref="SocketException">The connection was refused, or the host is not known.</exception>
    /// <param name="log">Gets every command and every piece of data received, or null.</param>
    public static async Task<LynxRemoteClient> ConnectAsync(string host, int port, TimeSpan connectTimeout, TimeSpan commandTimeout,
        CancellationToken cancellationToken = default, RemoteLog? log = null)
    {
        log?.Note($"Connecting to {host}:{port}");
        var tcp = new TcpClient { NoDelay = true };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(connectTimeout);
        try
        {
            await tcp.ConnectAsync(host, port, timeout.Token).ConfigureAwait(false);
            log?.Note("Connected");
            return new LynxRemoteClient(tcp, commandTimeout, log);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            tcp.Dispose();
            throw new TimeoutException($"No connection to {host}:{port} within {connectTimeout.TotalSeconds:0} s.");
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    public async Task<LynxReply> SendAsync(string command, CancellationToken cancellationToken = default)
    {
        await _oneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_broken)
            {
                throw new IOException("The connection to FinishLynx is no longer usable.");
            }

            // Lines that came before this command (a banner, a late echo, a second reply) do not belong to its reply.
            DropCompleteLines();
            _log?.Sent(command + (_needsLineFeed ? "\r\n" : "\r"));

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_commandTimeout);
            try
            {
                await _stream.WriteAsync(Encoding.ASCII.GetBytes(command + (_needsLineFeed ? "\r\n" : "\r")), timeout.Token).ConfigureAwait(false);
                var line = await ReadReplyLineAsync(command, timeout.Token).ConfigureAwait(false);
                _log?.Note("Reply: " + line);
                var reply = LynxReply.Parse(line);
                return reply.IsOk ? reply : throw new LynxRemoteException(command, reply.Status);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _broken = true;
                _log?.Note("No reply in time");
                throw new TimeoutException($"FinishLynx did not reply to {command} within {_commandTimeout.TotalSeconds:0} s.");
            }
            catch (Exception e) when (e is IOException or SocketException)
            {
                _broken = true;
                throw e as IOException ?? new IOException(e.Message, e);
            }
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    /// <summary>
    /// Reads lines until the reply to <paramref name="command"/>: the first <c>Reply=</c> after the echo of the command.
    /// A reply before the echo is left over from an earlier command and is skipped.
    /// Reason: FinishLynx can send a reply late, and the protocol has no request IDs; the echo marks where this command's output starts.
    /// </summary>
    /// <returns>The reply, from <c>Reply=</c> to the end of its line.</returns>
    private async Task<string> ReadReplyLineAsync(string command, CancellationToken cancellationToken)
    {
        var echoed = false;
        DateTime? lineFeedDue = _needsLineFeed ? null : DateTime.UtcNow + EchoWait;
        while (true)
        {
            echoed |= _received.ToString().Contains(command, StringComparison.Ordinal);
            while (TakeLine() is { } line)
            {
                // The echo can be on its own line or, if FinishLynx does not echo the line end, in front of the reply.
                var text = line;
                var echo = line.IndexOf(command, StringComparison.Ordinal);
                if (echo >= 0)
                {
                    echoed = true;
                    text = line[(echo + command.Length)..];
                }

                var start = text.IndexOf("Reply=", StringComparison.Ordinal);
                if (start < 0)
                {
                    continue;
                }

                if (echoed)
                {
                    return text[start..];
                }

                _log?.Note("Skipped, before the echo of this command: " + line);
            }

            int count;
            if (!echoed && lineFeedDue is { } due)
            {
                // No echo yet of a command that ended with CR alone: wait until the LF is due, then send it.
                var wait = due - DateTime.UtcNow;
                using var echoTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                echoTimeout.CancelAfter(wait > TimeSpan.Zero ? wait : TimeSpan.Zero);
                try
                {
                    count = await _stream.ReadAsync(_buffer, echoTimeout.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    _log?.Note($"No echo {EchoWait.TotalSeconds:0.#} s after CR: sending LF, and CR LF from now on");
                    _needsLineFeed = true;
                    lineFeedDue = null;
                    _log?.Sent("\n");
                    await _stream.WriteAsync("\n"u8.ToArray(), cancellationToken).ConfigureAwait(false);
                    continue;
                }
            }
            else
            {
                count = await _stream.ReadAsync(_buffer, cancellationToken).ConfigureAwait(false);
            }

            if (count == 0)
            {
                throw new IOException("FinishLynx closed the connection.");
            }

            // Latin-1: every byte is one character, so a byte that is not ASCII cannot break the line split.
            var data = Encoding.Latin1.GetString(_buffer, 0, count);
            _log?.Received(data);
            _received.Append(data);
        }
    }

    /// <summary>The next complete line without its line end, or null if no complete line has come.</summary>
    private string? TakeLine()
    {
        var text = _received.ToString();
        var end = text.IndexOf('\n');
        if (end < 0)
        {
            return null;
        }

        _received.Remove(0, end + 1);
        return text[..end].TrimEnd('\r');
    }

    private void DropCompleteLines()
    {
        while (TakeLine() is { } line)
        {
            _log?.Note("Dropped before the next command: " + line);
        }
    }

    public ValueTask DisposeAsync()
    {
        _stream.Dispose();
        _tcp.Dispose();
        _oneAtATime.Dispose();
        return ValueTask.CompletedTask;
    }
}

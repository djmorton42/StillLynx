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

    private LynxRemoteClient(TcpClient tcp, TimeSpan commandTimeout)
    {
        _tcp = tcp;
        _stream = tcp.GetStream();
        _commandTimeout = commandTimeout;
    }

    /// <summary>Connects to FinishLynx.</summary>
    /// <exception cref="TimeoutException">No connection within <paramref name="connectTimeout"/>.</exception>
    /// <exception cref="SocketException">The connection was refused, or the host is not known.</exception>
    public static async Task<LynxRemoteClient> ConnectAsync(string host, int port, TimeSpan connectTimeout, TimeSpan commandTimeout, CancellationToken cancellationToken = default)
    {
        var tcp = new TcpClient { NoDelay = true };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(connectTimeout);
        try
        {
            await tcp.ConnectAsync(host, port, timeout.Token).ConfigureAwait(false);
            return new LynxRemoteClient(tcp, commandTimeout);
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

            // Lines that came before this command (a banner, a late echo) do not belong to its reply.
            DropCompleteLines();

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_commandTimeout);
            try
            {
                await _stream.WriteAsync(Encoding.ASCII.GetBytes(command + "\r\n"), timeout.Token).ConfigureAwait(false);
                var reply = LynxReply.Parse(await ReadReplyLineAsync(command, timeout.Token).ConfigureAwait(false));
                return reply.IsOk ? reply : throw new LynxRemoteException(command, reply.Status);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _broken = true;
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

    /// <summary>Reads lines until one has the reply. The echo of the command is skipped.</summary>
    /// <returns>The reply, from <c>Reply=</c> to the end of its line.</returns>
    private async Task<string> ReadReplyLineAsync(string command, CancellationToken cancellationToken)
    {
        while (true)
        {
            while (TakeLine() is { } line)
            {
                // The echo can be on its own line or, if FinishLynx does not echo the line end, in front of the reply.
                var text = line.StartsWith(command, StringComparison.Ordinal) ? line[command.Length..] : line;
                var start = text.IndexOf("Reply=", StringComparison.Ordinal);
                if (start >= 0)
                {
                    return text[start..];
                }
            }

            var count = await _stream.ReadAsync(_buffer, cancellationToken).ConfigureAwait(false);
            if (count == 0)
            {
                throw new IOException("FinishLynx closed the connection.");
            }

            // Latin-1: every byte is one character, so a byte that is not ASCII cannot break the line split.
            _received.Append(Encoding.Latin1.GetString(_buffer, 0, count));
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
        while (TakeLine() is not null)
        {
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

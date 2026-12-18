namespace FinishImageExporter.Core.RemoteControl;

/// <summary>A connection to a FinishLynx with remote control on. One command at a time.</summary>
public interface ILynxRemote : IAsyncDisposable
{
    /// <summary>Sends a command (<c>Command=…;Name=Value;…</c>, without the line end) and waits for the reply.</summary>
    /// <returns>The reply. It is always <c>Ok</c>.</returns>
    /// <exception cref="LynxRemoteException">FinishLynx replied <c>Error</c> or <c>Unknown</c>.</exception>
    /// <exception cref="TimeoutException">No reply came in time.</exception>
    /// <exception cref="IOException">The connection was closed or broke.</exception>
    Task<LynxReply> SendAsync(string command, CancellationToken cancellationToken = default);
}

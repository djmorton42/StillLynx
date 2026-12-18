namespace FinishImageExporter.Core.RemoteControl;

/// <summary>FinishLynx replied <c>Error</c> or <c>Unknown</c> to a command. FinishLynx gives no details.</summary>
public sealed class LynxRemoteException(string command, string status)
    : Exception($"FinishLynx replied {status} to {command}")
{
    /// <summary>The command that was sent, without the line end.</summary>
    public string Command { get; } = command;

    /// <summary><c>Error</c> or <c>Unknown</c>, or the text of a reply that was not understood.</summary>
    public string Status { get; } = status;
}

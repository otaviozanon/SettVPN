namespace SettVpn.Application.Status;

public enum StatusLevel
{
    Info,
    Ok,
    Warn,
    Error,
}

public sealed record StatusMessage(string Message, StatusLevel Level, DateTimeOffset Timestamp);

/// <summary>
/// Typed replacement for Write-Status. The UI subscribes; logging is composed by the app.
/// </summary>
public sealed class StatusReporter
{
    public event Action<StatusMessage>? Published;

    public void Report(string message, StatusLevel level = StatusLevel.Info)
    {
        Published?.Invoke(new StatusMessage(message, level, DateTimeOffset.Now));
    }
}

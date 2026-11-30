namespace SettVpn.Domain.Configuration;

public sealed record AppSettings
{
    public bool StartMinimized { get; init; }

    public bool StartWithWindows { get; init; }

    public string Language { get; init; } = "en";
}

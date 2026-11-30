namespace SettVpn.Application.Servers;

public sealed record ScanOptions
{
    public int MaxToTest { get; init; } = 40;

    public TimeSpan StabilityWindow { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Stop starting new tests once this many stable servers are found. 0 = test all.</summary>
    public int MinStable { get; init; } = 10;

    /// <summary>0 = PowerShell default: min(12, max(4, ProcessorCount)).</summary>
    public int Concurrency { get; init; }

    public int PortBase { get; init; } = 20000;

    public int ResolveConcurrency() =>
        Concurrency > 0 ? Concurrency : Math.Min(12, Math.Max(4, Environment.ProcessorCount));
}

public sealed record ScanProgress(int Total, int Tested, int Stable, int Percent, double EtaSeconds);

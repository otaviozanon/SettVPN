using System.Text.Json.Nodes;

namespace SettVpn.Xray;

public sealed record XrayOptions
{
    public bool Tun { get; init; }

    public int SocksPort { get; init; } = 10808;

    public int HttpPort { get; init; } = 10809;

    /// <summary>0 disables the stats API inbound, same as Generate-V2RayConfig.</summary>
    public int ApiPort { get; init; }

    public string LogPath { get; init; } = string.Empty;

    public IReadOnlyList<string> SplitDirectLines { get; init; } = [];
}

public sealed record XrayBuildResult(bool Success, JsonObject? Config, string? SkipReason)
{
    public static XrayBuildResult Rejected(string reason) => new(false, null, reason);

    public static XrayBuildResult Built(JsonObject config) => new(true, config, null);
}

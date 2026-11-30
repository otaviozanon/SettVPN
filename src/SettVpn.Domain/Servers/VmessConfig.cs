namespace SettVpn.Domain.Servers;

public sealed record VmessConfig : ServerConfig
{
    public required string Uuid { get; init; }

    public int AlterId { get; init; }

    public string Network { get; init; } = "tcp";

    public string Type { get; init; } = "none";

    public string Security { get; init; } = "auto";

    public string Tls { get; init; } = string.Empty;

    public string Sni { get; init; } = string.Empty;

    public string WebSocketHost { get; init; } = string.Empty;

    public string WebSocketPath { get; init; } = "/";

    public string Alpn { get; init; } = string.Empty;

    public string Fingerprint { get; init; } = string.Empty;

    public override string Protocol => "vmess";

    protected override string KeyUuid => Uuid;

    protected override string KeyNetwork => Network;

    protected override string KeyWebSocketPath => WebSocketPath;

    protected override string KeyWebSocketHost => WebSocketHost;

    protected override string KeyTls => Tls;

    protected override string KeySni => Sni;
}

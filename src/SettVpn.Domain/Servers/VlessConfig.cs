namespace SettVpn.Domain.Servers;

public sealed record VlessConfig : ServerConfig
{
    public required string Uuid { get; init; }

    public override string Parameters { get; init; } = string.Empty;

    public override string Protocol => "vless";

    protected override string KeyUuid => Uuid;
}

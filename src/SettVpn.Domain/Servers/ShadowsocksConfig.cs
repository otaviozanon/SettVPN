namespace SettVpn.Domain.Servers;

public sealed record ShadowsocksConfig : ServerConfig
{
    public required string Method { get; init; }

    public required string Password { get; init; }

    public override string Parameters { get; init; } = string.Empty;

    public override string Protocol => "shadowsocks";

    protected override string KeyPassword => Password;

    protected override string KeyMethod => Method;
}

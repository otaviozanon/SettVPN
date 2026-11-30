namespace SettVpn.Domain.Servers;

public sealed record TrojanConfig : ServerConfig
{
    public required string Password { get; init; }

    public override string Parameters { get; init; } = string.Empty;

    public override string Protocol => "trojan";

    protected override string KeyPassword => Password;
}

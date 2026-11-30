using System.Globalization;

namespace SettVpn.Domain.Servers;

/// <summary>
/// Parsed server link. Mirrors the hashtable fields used by the PowerShell
/// implementation so deduplication keys stay byte-for-byte compatible.
/// </summary>
public abstract record ServerConfig
{
    public required string Host { get; init; }

    public required int Port { get; init; }

    public required string Name { get; init; }

    public required string RawUri { get; init; }

    public abstract string Protocol { get; }

    /// <summary>Query string of the share link (vless/trojan/ss). Empty for vmess.</summary>
    public virtual string Parameters { get; init; } = string.Empty;

    protected virtual string KeyUuid => string.Empty;

    protected virtual string KeyPassword => string.Empty;

    protected virtual string KeyMethod => string.Empty;

    protected virtual string KeyNetwork => string.Empty;

    protected virtual string KeyParameters => Parameters;

    protected virtual string KeyWebSocketPath => string.Empty;

    protected virtual string KeyWebSocketHost => string.Empty;

    protected virtual string KeyTls => string.Empty;

    protected virtual string KeySni => string.Empty;

    /// <summary>
    /// Same field order as Get-ConfigKey: Protocol|Host|Port|UUID|Password|Method|
    /// Network|Params|WsPath|WsHost|TLS|SNI.
    /// </summary>
    public string ConfigKey => string.Join(
        '|',
        Protocol,
        Host,
        Port.ToString(CultureInfo.InvariantCulture),
        KeyUuid,
        KeyPassword,
        KeyMethod,
        KeyNetwork,
        KeyParameters,
        KeyWebSocketPath,
        KeyWebSocketHost,
        KeyTls,
        KeySni);
}

using SettVpn.Infrastructure.Networking;

namespace SettVpn.Infrastructure.Networking;

/// <summary>Adapter over the static DnsResolver for the country resolver contract.</summary>
public sealed class DnsHostResolver : SettVpn.Application.Servers.IHostAddressResolver
{
    public Task<IReadOnlyDictionary<string, string>> ResolveAsync(
        IReadOnlyList<string> hosts,
        CancellationToken cancellationToken) => DnsResolver.ResolveAsync(hosts, cancellationToken);
}

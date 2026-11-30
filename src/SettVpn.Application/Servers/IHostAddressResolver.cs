namespace SettVpn.Application.Servers;

public interface IHostAddressResolver
{
    Task<IReadOnlyDictionary<string, string>> ResolveAsync(
        IReadOnlyList<string> hosts,
        CancellationToken cancellationToken);
}

public interface IIpCountryClient
{
    Task<IReadOnlyDictionary<string, string>> GetCountryCodesAsync(
        IReadOnlyList<string> ipAddresses,
        CancellationToken cancellationToken);
}

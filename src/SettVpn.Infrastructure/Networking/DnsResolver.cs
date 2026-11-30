using System.Collections.Concurrent;
using System.Net;

namespace SettVpn.Infrastructure.Networking;

/// <summary>Port of Resolve-DnsParallel: resolve all hosts concurrently, first address wins.</summary>
public static class DnsResolver
{
    public static async Task<IReadOnlyDictionary<string, string>> ResolveAsync(
        IEnumerable<string> hosts,
        CancellationToken cancellationToken = default)
    {
        var pending = hosts
            .Where(host => !string.IsNullOrWhiteSpace(host))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var result = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var tasks = pending.Select(async host =>
        {
            try
            {
                var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
                if (addresses.Length > 0)
                {
                    result[host] = addresses[0].ToString();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // Unresolvable host: simply omits the entry, same as the PS app.
            }
        });

        await Task.WhenAll(tasks).ConfigureAwait(false);
        return result;
    }
}

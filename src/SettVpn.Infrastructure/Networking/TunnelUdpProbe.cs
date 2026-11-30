namespace SettVpn.Infrastructure.Networking;

/// <summary>Port of Test-V2RayUdp (SOCKS5 UDP ASSOCIATE + DNS query).</summary>
public sealed class TunnelUdpProbe
{
    public async Task<bool> IsAliveAsync(
        int socksPort,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await Socks5Client.UdpDnsQueryAsync(socksPort, timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return false;
        }
    }
}

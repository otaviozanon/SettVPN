using System.Net;
using System.Net.Sockets;

namespace SettVpn.Infrastructure.Networking;

/// <summary>Port of Test-LocalPort.</summary>
public static class PortProbe
{
    public static async Task<bool> IsOpenAsync(
        int port,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        if (port <= 0)
        {
            return false;
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port, timeoutSource.Token).ConfigureAwait(false);
            return true;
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

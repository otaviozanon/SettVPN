using System.Diagnostics;
using System.Net.Sockets;
using SettVpn.Application.Servers;

namespace SettVpn.Infrastructure.Networking;

/// <summary>Port of Get-ServerPingMs (TCP half): connect latency, 9999 = unreachable.</summary>
public sealed class TcpPinger : ITcpPinger
{
    public async Task<int> PingAsync(
        string host,
        int port,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, timeoutSource.Token).ConfigureAwait(false);
            stopwatch.Stop();
            return (int)stopwatch.ElapsedMilliseconds;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return 9999;
        }
    }
}

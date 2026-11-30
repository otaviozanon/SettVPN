namespace SettVpn.Infrastructure.Networking;

/// <summary>Port of Measure-TunnelHttpMs: HTTP 204 through the xray SOCKS port.</summary>
public sealed class TunnelLatencyProbe
{
    public async Task<int> MeasureAsync(
        int socksPort,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            using var client = await Socks5Client.ConnectTcpAsync(
                socksPort,
                "cp.cloudflare.com",
                80,
                timeout,
                cancellationToken).ConfigureAwait(false);

            var stream = client.GetStream();
            var request = System.Text.Encoding.ASCII.GetBytes(
                "GET /generate_204 HTTP/1.1\r\nHost: cp.cloudflare.com\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(request, cancellationToken).ConfigureAwait(false);

            var buffer = new byte[64];
            var read = await NetworkStreamIo.ReadAtMostAsync(stream, buffer, timeout, cancellationToken)
                .ConfigureAwait(false);

            if (read <= 0)
            {
                return 9999;
            }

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

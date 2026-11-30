namespace SettVpn.Infrastructure.Networking;

/// <summary>Port of Test-V2RayTunnel: SOCKS5 CONNECT + TLS ClientHello, multiple targets/attempts.</summary>
public sealed class TunnelProbe
{
    private static readonly (string Host, int Port)[] Targets =
    [
        ("example.com", 443),
        ("1.1.1.1", 443),
        ("8.8.8.8", 443),
    ];

    public async Task<bool> IsAliveAsync(
        int socksPort,
        int attempts = 2,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var perTarget = timeout ?? TimeSpan.FromMilliseconds(2500);

        for (var attempt = 0; attempt < attempts; attempt++)
        {
            foreach (var target in Targets)
            {
                if (await TryTargetAsync(socksPort, target.Host, target.Port, perTarget, cancellationToken)
                        .ConfigureAwait(false))
                {
                    return true;
                }
            }

            if (attempt < attempts - 1)
            {
                await Task.Delay(600, cancellationToken).ConfigureAwait(false);
            }
        }

        return false;
    }

    private static async Task<bool> TryTargetAsync(
        int socksPort,
        string host,
        int port,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);

            using var client = await Socks5Client.ConnectTcpAsync(
                socksPort,
                host,
                port,
                timeout,
                timeoutSource.Token).ConfigureAwait(false);

            var stream = client.GetStream();
            await stream.WriteAsync(TlsClientHello.Create(), timeoutSource.Token).ConfigureAwait(false);

            var header = new byte[5];
            var read = await NetworkStreamIo.ReadAtMostAsync(stream, header, timeout, timeoutSource.Token)
                .ConfigureAwait(false);

            return read >= 5
                && header[1] == 0x03
                && header[0] is 0x14 or 0x15 or 0x16 or 0x17;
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

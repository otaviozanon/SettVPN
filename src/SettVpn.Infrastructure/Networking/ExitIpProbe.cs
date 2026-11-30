using System.Net;
using System.Text.Json;

namespace SettVpn.Infrastructure.Networking;

/// <summary>Port of Get-ExitIp: ipinfo.io first, api.ipify.org as fallback, both through the HTTP proxy.</summary>
public sealed class ExitIpProbe
{
    public async Task<string> GetAsync(
        int httpPort,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        var proxy = new WebProxy($"http://127.0.0.1:{httpPort}");
        using var handler = new HttpClientHandler { Proxy = proxy, UseProxy = true };
        using var http = new HttpClient(handler) { Timeout = timeout };

        try
        {
            var json = await http.GetStringAsync("https://ipinfo.io/json", cancellationToken).ConfigureAwait(false);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            if (root.TryGetProperty("ip", out var ipNode)
                && ipNode.GetString() is { Length: > 0 } ip)
            {
                var country = root.TryGetProperty("country", out var countryNode)
                    ? countryNode.GetString()
                    : null;

                return string.IsNullOrEmpty(country) ? ip : $"{ip} ({country})";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Fall through to the second provider.
        }

        try
        {
            return (await http.GetStringAsync("https://api.ipify.org", cancellationToken).ConfigureAwait(false)).Trim();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }
}

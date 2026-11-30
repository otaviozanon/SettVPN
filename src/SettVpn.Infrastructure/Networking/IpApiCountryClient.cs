using System.Text;
using System.Text.Json;
using SettVpn.Application.Servers;

namespace SettVpn.Infrastructure.Networking;

/// <summary>ip-api.com batch country lookup (up to 100 IPs per call), same endpoint as the PS app.</summary>
public sealed class IpApiCountryClient : IIpCountryClient
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(6);
    private readonly HttpClient _http;

    public IpApiCountryClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<IReadOnlyDictionary<string, string>> GetCountryCodesAsync(
        IReadOnlyList<string> ipAddresses,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var offset = 0; offset < ipAddresses.Count; offset += 100)
        {
            var chunk = ipAddresses.Skip(offset).Take(100).ToArray();
            var body = JsonSerializer.Serialize(chunk);

            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(Timeout);

            try
            {
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                using var response = await _http.PostAsync(
                    "http://ip-api.com/batch?fields=status,query,countryCode",
                    content,
                    timeoutSource.Token).ConfigureAwait(false);

                var json = await response.Content.ReadAsStringAsync(timeoutSource.Token).ConfigureAwait(false);
                using var document = JsonDocument.Parse(json);

                foreach (var item in document.RootElement.EnumerateArray())
                {
                    if (!item.TryGetProperty("status", out var status)
                        || status.GetString() != "success"
                        || !item.TryGetProperty("query", out var query)
                        || !item.TryGetProperty("countryCode", out var country)
                        || query.GetString() is not { Length: > 0 } ip
                        || country.GetString() is not { Length: > 0 } code)
                    {
                        continue;
                    }

                    result[ip] = code;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // Batch failure is non-fatal: servers keep an empty country.
            }
        }

        return result;
    }
}

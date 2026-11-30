using System.Globalization;
using SettVpn.Application.Sources;
using SettVpn.Application.Status;

namespace SettVpn.Infrastructure.Http;

/// <summary>
/// Port of Get-CachedContent: 10 minute freshness, stale cache fallback when the
/// download fails, 15 second timeout (Invoke-WebRequest -TimeoutSec 15).
/// </summary>
public sealed class HttpContentCache : IServerSourceFetcher
{
    private static readonly TimeSpan FreshFor = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(15);

    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private readonly StatusReporter _status;

    public HttpContentCache(HttpClient http, TimeProvider time, StatusReporter status)
    {
        _http = http;
        _time = time;
        _status = status;
    }

    public async Task<string?> FetchAsync(ServerSource source, CancellationToken cancellationToken)
    {
        var cached = TryReadCache(source.CachePath);
        if (cached is not null)
        {
            var age = _time.GetUtcNow() - File.GetLastWriteTimeUtc(source.CachePath);
            if (age < FreshFor)
            {
                _status.Report(string.Format(
                    CultureInfo.InvariantCulture,
                    "Using cached {0} (updated {1:0.0} min ago)",
                    source.Label,
                    Math.Round(age.TotalMinutes, 1)));
                return cached;
            }
        }

        _status.Report($"Downloading {source.Label}...");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DownloadTimeout);

        try
        {
            var content = await _http.GetStringAsync(source.Url, timeout.Token).ConfigureAwait(false);
            WriteCache(source.CachePath, content);
            _status.Report($"Downloaded and cached {source.Label}", StatusLevel.Ok);
            return content;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            if (cached is not null)
            {
                var age = _time.GetUtcNow() - File.GetLastWriteTimeUtc(source.CachePath);
                _status.Report(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Using cached {0} (updated {1:0.0} hours ago)",
                        source.Label,
                        Math.Round(age.TotalHours, 1)),
                    StatusLevel.Warn);
                return cached;
            }

            _status.Report($"Failed to download {source.Label}: {ex.Message}", StatusLevel.Warn);
            return null;
        }
    }

    private static string? TryReadCache(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void WriteCache(string path, string content)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, content);
    }
}

using System.Net.Http;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace SettVpn.Infrastructure.Updates;

public sealed record UpdateInfo(string Version, string DownloadUrl, long Size, string Sha256);

/// <summary>Port of Invoke-CheckForUpdates: latest GitHub release with a SettVPN.exe asset.</summary>
public sealed class UpdateService
{
    private const string LatestReleaseUrl = "https://api.github.com/repos/otaviozanon/SettVPN/releases/latest";

    private static readonly Regex Sha256Pattern = new(@"^[0-9a-f]{64}\z", RegexOptions.CultureInvariant);

    private readonly HttpClient _http;

    public UpdateService(HttpClient http)
    {
        _http = http;
    }

    public async Task<UpdateInfo?> CheckAsync(string currentVersion, CancellationToken cancellationToken = default)
    {
        if (!Version.TryParse(currentVersion, out var current))
        {
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
        request.Headers.UserAgent.ParseAdd($"SETTVPN/{currentVersion}");
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return ParseRelease(json, currentVersion);
    }

    public static UpdateInfo? ParseRelease(string json, string currentVersion)
    {
        if (!Version.TryParse(currentVersion, out var current))
        {
            return null;
        }

        var release = JsonNode.Parse(json);
        var tag = release?["tag_name"]?.GetValue<string>()?.TrimStart('v') ?? string.Empty;
        if (!Version.TryParse(tag, out var latest) || latest <= current)
        {
            return null;
        }

        var asset = release?["assets"]?.AsArray()
            .FirstOrDefault(node => node?["name"]?.GetValue<string>() == "SettVPN.exe");
        var url = asset?["browser_download_url"]?.GetValue<string>();
        if (string.IsNullOrEmpty(url))
        {
            return null;
        }

        var size = asset?["size"]?.GetValue<long>() ?? 0;
        var digest = asset?["digest"]?.GetValue<string>() ?? string.Empty;
        var candidate = digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
            ? digest["sha256:".Length..].ToLowerInvariant()
            : string.Empty;
        var sha256 = Sha256Pattern.IsMatch(candidate) ? candidate : string.Empty;

        return new UpdateInfo(tag, url, size, sha256);
    }
}

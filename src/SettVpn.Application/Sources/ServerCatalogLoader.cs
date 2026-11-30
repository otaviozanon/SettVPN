using System.Text;
using System.Text.RegularExpressions;
using SettVpn.Application.Servers;
using SettVpn.Application.Status;
using SettVpn.Domain.Servers;
using SettVpn.Protocols.Links;
using SettVpn.Protocols.Policy;

namespace SettVpn.Application.Sources;

/// <summary>
/// Port of Get-AllConfigs: fetch every source, parse links, drop unsupported
/// transports, dedupe mirrors and cap the list fairly.
/// </summary>
public sealed class ServerCatalogLoader
{
    public const int MaxConfigs = 400;

    private static readonly Regex ReadmeLink = new(
        @"<code>((?:vless|vmess|trojan|ss)://[^<]+)</code>",
        RegexOptions.CultureInvariant);

    private static readonly Regex LinkLine = new(
        @"^(vless|vmess|trojan|ss)://",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex LineBreak = new(
        @"[\r\n]+",
        RegexOptions.CultureInvariant);

    private readonly IServerSourceFetcher _fetcher;
    private readonly StatusReporter _status;

    public ServerCatalogLoader(IServerSourceFetcher fetcher, StatusReporter status)
    {
        _fetcher = fetcher;
        _status = status;
    }

    public async Task<IReadOnlyList<ServerConfig>> LoadAsync(
        IReadOnlyList<ServerSource> sources,
        CancellationToken cancellationToken = default)
    {
        var configs = new List<ServerConfig>();

        foreach (var source in sources)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var content = await _fetcher.FetchAsync(source, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrEmpty(content))
            {
                continue;
            }

            var found = source.Kind == ServerSourceKind.ReadmeTable
                ? AddFromReadme(content, configs)
                : AddFromList(content, configs);

            _status.Report($"{source.Label}: {found} found");
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unique = new List<ServerConfig>(configs.Count);
        foreach (var config in configs)
        {
            if (seen.Add(config.ConfigKey))
            {
                unique.Add(config);
            }
        }

        var duplicates = configs.Count - unique.Count;
        if (duplicates > 0)
        {
            _status.Report($"Removed {duplicates} duplicate configs (mirrors)");
        }

        var result = Sampling.Fair(unique, MaxConfigs);
        _status.Report($"Found {result.Count} configs (after filtering)");
        return result;
    }

    private static int AddFromReadme(string content, List<ServerConfig> configs)
    {
        var matches = ReadmeLink.Matches(content);
        foreach (Match match in matches)
        {
            AddIfSupported(match.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal), configs);
        }

        return matches.Count;
    }

    private static int AddFromList(string content, List<ServerConfig> configs)
    {
        var raw = DecodeSubscription(content);
        var found = 0;

        foreach (var line in LineBreak.Split(raw))
        {
            var link = line.Trim();
            if (!LinkLine.IsMatch(link))
            {
                continue;
            }

            found++;
            AddIfSupported(link, configs);
        }

        return found;
    }

    private static string DecodeSubscription(string content)
    {
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(content.Trim()));
        }
        catch (FormatException)
        {
            return content;
        }
    }

    private static void AddIfSupported(string uri, List<ServerConfig> configs)
    {
        var parsed = ServerLinkParser.Parse(uri);
        if (parsed is not null && TransportSupportPolicy.IsSupported(parsed))
        {
            configs.Add(parsed);
        }
    }
}

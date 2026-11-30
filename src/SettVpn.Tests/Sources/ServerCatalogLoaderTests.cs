using System.Text;
using SettVpn.Application.Sources;
using SettVpn.Application.Status;
using SettVpn.Domain.Servers;

namespace SettVpn.Tests.Sources;

public sealed class ServerCatalogLoaderTests
{
    private const string Uuid = "123e4567-e89b-12d3-a456-426614174000";

    [Fact]
    public async Task Parses_readme_table_and_reports_raw_match_count()
    {
        const string readme = """
            <table>
            <tr><td><code>vless://123e4567-e89b-12d3-a456-426614174000@1.2.3.4:443?security=tls#A</code></td></tr>
            <tr><td><code>vless://not-a-uuid@1.2.3.4:443#B</code></td></tr>
            <tr><td><code>trojan://pw@5.6.7.8:443#C&amp;D</code></td></tr>
            <tr><td><code>ss://aes-256-gcm:pw@9.9.9.9:8388#E</code></td></tr>
            </table>
            """;

        var (configs, messages) = await LoadAsync(new Source(ServerSourceKind.ReadmeTable, "README", readme));

        Assert.Equal(3, configs.Count);
        Assert.Contains("README: 4 found", messages);
        Assert.Contains(configs, config => config.Name == "C&D");
        Assert.Contains(configs, config => config.Protocol == "shadowsocks");
    }

    [Fact]
    public async Task Parses_plain_link_list()
    {
        const string list = $"""
            # comment
            garbage
            vless://{Uuid}@1.2.3.4:443?security=tls#A
            vless://{Uuid}@1.2.3.5:443?type=grpc#Unsupported
            trojan://pw@5.6.7.8:443#T
            """;

        var (configs, messages) = await LoadAsync(new Source(ServerSourceKind.LinkList, "list", list));

        Assert.Equal(2, configs.Count);
        Assert.Contains("list: 3 found", messages);
        Assert.DoesNotContain(configs, config => config.Name == "Unsupported");
    }

    [Fact]
    public async Task Decodes_base64_subscription_body()
    {
        var links = string.Join("\n",
            $"vless://{Uuid}@1.2.3.4:443#A",
            $"vless://{Uuid}@1.2.3.5:443#B");
        var subscription = Convert.ToBase64String(Encoding.UTF8.GetBytes(links));

        var (configs, _) = await LoadAsync(new Source(ServerSourceKind.LinkList, "sub", subscription));

        Assert.Equal(2, configs.Count);
    }

    [Fact]
    public async Task Dedupes_mirrors_case_insensitively_and_keeps_first()
    {
        var list = string.Join("\n",
            $"vless://{Uuid}@EXAMPLE.com:443#first",
            $"vless://{Uuid}@example.com:443#second");

        var (configs, messages) = await LoadAsync(new Source(ServerSourceKind.LinkList, "list", list));

        Assert.Single(configs);
        Assert.Equal("first", configs[0].Name);
        Assert.Contains("Removed 1 duplicate configs (mirrors)", messages);
    }

    [Fact]
    public async Task Caps_the_catalog_at_400_without_dropping_the_tail()
    {
        var lines = Enumerable.Range(0, 450)
            .Select(i => $"vless://{Guid.NewGuid()}@10.0.0.{i % 250}:443#n{i}");
        var list = string.Join("\n", lines);

        var (configs, messages) = await LoadAsync(new Source(ServerSourceKind.LinkList, "big", list));

        Assert.Equal(ServerCatalogLoader.MaxConfigs, configs.Count);
        Assert.Equal("n0", configs[0].Name);
        Assert.Contains("Found 400 configs (after filtering)", messages);
    }

    [Fact]
    public async Task Skips_empty_sources_without_reporting()
    {
        var (configs, messages) = await LoadAsync(new Source(ServerSourceKind.LinkList, "empty", null));

        Assert.Empty(configs);
        Assert.DoesNotContain(messages, message => message.StartsWith("empty", StringComparison.Ordinal));
        Assert.Contains("Found 0 configs (after filtering)", messages);
    }

    private static async Task<(IReadOnlyList<ServerConfig> Configs, List<string> Messages)> LoadAsync(Source source)
    {
        var status = new StatusReporter();
        var messages = new List<string>();
        status.Published += message => messages.Add(message.Message);

        var loader = new ServerCatalogLoader(new FakeFetcher(source), status);
        var configs = await loader.LoadAsync([source.ToServerSource()]);
        return (configs, messages);
    }

    private sealed record Source(ServerSourceKind Kind, string Label, string? Content)
    {
        public ServerSource ToServerSource() => new($"https://example.test/{Label}", "unused", Label, Kind);
    }

    private sealed class FakeFetcher(Source source) : IServerSourceFetcher
    {
        public Task<string?> FetchAsync(ServerSource request, CancellationToken cancellationToken) =>
            Task.FromResult(source.Content);
    }
}

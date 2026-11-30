using System.Text.Json.Nodes;
using SettVpn.Domain.Servers;
using SettVpn.Infrastructure.Xray;
using SettVpn.Xray;

namespace SettVpn.Tests.Xray;

public sealed class XrayConfigWriterTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-xray-{Guid.NewGuid():N}");

    [Fact]
    public void Writes_compact_json_and_creates_directory()
    {
        var config = new VlessConfig
        {
            Uuid = "123e4567-e89b-12d3-a456-426614174000",
            Host = "1.2.3.4",
            Port = 443,
            Name = "test",
            RawUri = "vless://x",
        };

        var result = XrayConfigBuilder.Build(config, new XrayOptions { LogPath = "xray.log" });
        Assert.True(result.Success);

        var path = Path.Combine(_directory, "nested", "config.json");
        XrayConfigWriter.Write(path, result.Config!);

        var text = File.ReadAllText(path);
        Assert.DoesNotContain("\n", text);

        var parsed = JsonNode.Parse(text)!;
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(result.Config!.ToJsonString())!, parsed));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

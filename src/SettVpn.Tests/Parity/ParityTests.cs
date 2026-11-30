using System.Text.Json.Nodes;
using SettVpn.Domain.Servers;
using SettVpn.Protocols.Links;
using SettVpn.Protocols.Parameters;
using SettVpn.Protocols.Text;
using SettVpn.Xray;

namespace SettVpn.Tests.Parity;

/// <summary>
/// Runs the C# port against fixtures produced from the PowerShell implementation.
/// Fixtures: Legacy/parity/Generate-Expected.ps1.
/// </summary>
public sealed class ParityTests
{
    private static readonly JsonObject Fixture = LoadFixture();

    [Fact]
    public void Parse_cases_match_powershell()
    {
        foreach (var testCase in Fixture["parse"]!.AsArray())
        {
            var uri = testCase!["uri"]!.GetValue<string>();
            var expected = testCase["expected"];

            var actual = ServerLinkParser.Parse(uri);
            if (expected is null)
            {
                Assert.Null(actual);
                continue;
            }

            Assert.NotNull(actual);
            AssertJsonEqual(expected, ToParityJson(actual!));
        }
    }

    [Fact]
    public void Stream_settings_match_powershell()
    {
        foreach (var testCase in Fixture["stream"]!.AsArray())
        {
            var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in testCase!["params"]!.AsObject())
            {
                parameters[property.Key] = property.Value!.GetValue<string>();
            }

            var actual = StreamSettingsBuilder.Build(parameters);
            AssertJsonEqual(testCase["expected"]!, actual);
        }
    }

    [Fact]
    public void Split_rules_match_powershell()
    {
        foreach (var testCase in Fixture["split"]!.AsArray())
        {
            var lines = testCase!["lines"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
            var noLocal = testCase["noLocal"]!.GetValue<bool>();

            var actual = SplitRoutingRules.Build(lines, includeLocalRanges: !noLocal);
            AssertJsonEqual(testCase["expected"]!, actual);
        }
    }

    [Fact]
    public void Generated_configs_match_powershell()
    {
        foreach (var testCase in Fixture["generate"]!.AsArray())
        {
            var config = ServerConfigFromJson.From(testCase!["config"]!.AsObject());
            var options = ReadOptions(testCase["options"]!.AsObject());

            var result = XrayConfigBuilder.Build(config, options);
            var expected = testCase["expected"]!.AsObject();
            var expectedOk = expected["ok"]!.GetValue<bool>();

            Assert.Equal(expectedOk, result.Success);
            if (!expectedOk)
            {
                Assert.Null(result.Config);
                continue;
            }

            Assert.NotNull(result.Config);
            AssertJsonEqual(expected["config"]!, result.Config!);
        }
    }

    private static XrayOptions ReadOptions(JsonObject options)
    {
        var splitLines = options["splitLines"]!.AsArray()
            .Select(node => node!.GetValue<string>())
            .ToArray();

        return new XrayOptions
        {
            Tun = options["tun"]!.GetValue<bool>(),
            SocksPort = options["socksPort"]!.GetValue<int>(),
            HttpPort = options["httpPort"]!.GetValue<int>(),
            ApiPort = options["apiPort"]!.GetValue<int>(),
            LogPath = "xray.log",
            SplitDirectLines = splitLines,
        };
    }

    private static JsonObject ToParityJson(ServerConfig config) => config switch
    {
        VlessConfig vless => new JsonObject
        {
            ["Protocol"] = vless.Protocol,
            ["UUID"] = vless.Uuid,
            ["Host"] = vless.Host,
            ["Port"] = vless.Port,
            ["Params"] = vless.Parameters,
            ["Name"] = vless.Name,
            ["Raw"] = vless.RawUri,
        },
        TrojanConfig trojan => new JsonObject
        {
            ["Protocol"] = trojan.Protocol,
            ["Password"] = trojan.Password,
            ["Host"] = trojan.Host,
            ["Port"] = trojan.Port,
            ["Params"] = trojan.Parameters,
            ["Name"] = trojan.Name,
            ["Raw"] = trojan.RawUri,
        },
        ShadowsocksConfig shadowsocks => new JsonObject
        {
            ["Protocol"] = shadowsocks.Protocol,
            ["Method"] = shadowsocks.Method,
            ["Password"] = shadowsocks.Password,
            ["Host"] = shadowsocks.Host,
            ["Port"] = shadowsocks.Port,
            ["Params"] = shadowsocks.Parameters,
            ["Name"] = shadowsocks.Name,
            ["Raw"] = shadowsocks.RawUri,
        },
        VmessConfig vmess => new JsonObject
        {
            ["Protocol"] = vmess.Protocol,
            ["Host"] = vmess.Host,
            ["Port"] = vmess.Port,
            ["UUID"] = vmess.Uuid,
            ["AlterID"] = vmess.AlterId,
            ["Network"] = vmess.Network,
            ["Type"] = vmess.Type,
            ["Security"] = vmess.Security,
            ["TLS"] = vmess.Tls,
            ["SNI"] = vmess.Sni,
            ["WsHost"] = vmess.WebSocketHost,
            ["WsPath"] = vmess.WebSocketPath,
            ["Alpn"] = vmess.Alpn,
            ["Fingerprint"] = vmess.Fingerprint,
            ["Name"] = vmess.Name,
            ["Raw"] = vmess.RawUri,
        },
        _ => throw new InvalidOperationException($"Unexpected config type: {config.GetType().Name}"),
    };

    private static void AssertJsonEqual(JsonNode expected, JsonNode actual)
    {
        var normalizedExpected = JsonNode.Parse(expected.ToJsonString())!;
        var normalizedActual = JsonNode.Parse(actual.ToJsonString())!;
        Assert.True(
            JsonNode.DeepEquals(normalizedExpected, normalizedActual),
            $"Expected: {normalizedExpected.ToJsonString()}\nActual:   {normalizedActual.ToJsonString()}");
    }

    private static JsonObject LoadFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "parity-expected.json");
        return (JsonObject)JsonNode.Parse(File.ReadAllText(path))!;
    }
}

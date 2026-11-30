using SettVpn.Infrastructure.Updates;

namespace SettVpn.Tests.Updates;

public sealed class UpdateServiceTests
{
    private const string Release = """
        {
          "tag_name": "v2.1.0",
          "assets": [
            {
              "name": "SettVPN.exe",
              "browser_download_url": "https://example.test/SettVPN.exe",
              "size": 40123456,
              "digest": "sha256:ABCDEF0123"
            }
          ]
        }
        """;

    [Fact]
    public void NewerReleaseExposesVersionAssetAndDigest()
    {
        var info = UpdateService.ParseRelease(Release, "2.0.0");

        Assert.NotNull(info);
        Assert.Equal("2.1.0", info!.Version);
        Assert.Equal("https://example.test/SettVPN.exe", info.DownloadUrl);
        Assert.Equal(40123456, info.Size);
        Assert.Equal("abcdef0123", info.Sha256);
    }

    [Theory]
    [InlineData("2.1.0")]
    [InlineData("2.2.0")]
    [InlineData("dev")]
    public void SameOlderOrInvalidCurrentVersionIsNotAnUpdate(string current)
    {
        Assert.Null(UpdateService.ParseRelease(Release, current));
    }

    [Fact]
    public void ReleaseWithoutExeAssetIsIgnored()
    {
        const string json = """{ "tag_name": "v9.9.9", "assets": [ { "name": "other.zip" } ] }""";

        Assert.Null(UpdateService.ParseRelease(json, "2.0.0"));
    }
}

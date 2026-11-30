using System.Net;
using SettVpn.Application.Sources;
using SettVpn.Application.Status;
using SettVpn.Infrastructure.Http;

namespace SettVpn.Tests.Http;

public sealed class HttpContentCacheTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-cache-{Guid.NewGuid():N}");

    [Fact]
    public async Task Uses_fresh_cache_without_network()
    {
        var path = CachePath();
        Directory.CreateDirectory(_directory);
        File.WriteAllText(path, "cached");
        File.SetLastWriteTimeUtc(path, Now.AddMinutes(-1).UtcDateTime);

        var handler = new StubHandler(_ => Response(HttpStatusCode.InternalServerError, "should not be called"));
        var content = await FetchAsync(path, handler);

        Assert.Equal("cached", content);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Downloads_and_writes_cache_when_missing()
    {
        var path = CachePath();
        var handler = new StubHandler(_ => Response(HttpStatusCode.OK, "fresh"));

        var content = await FetchAsync(path, handler);

        Assert.Equal("fresh", content);
        Assert.Equal(1, handler.Calls);
        Assert.Equal("fresh", File.ReadAllText(path));
    }

    [Fact]
    public async Task Falls_back_to_stale_cache_when_download_fails()
    {
        var path = CachePath();
        Directory.CreateDirectory(_directory);
        File.WriteAllText(path, "old");
        File.SetLastWriteTimeUtc(path, Now.AddHours(-1).UtcDateTime);

        var handler = new StubHandler(_ => Response(HttpStatusCode.InternalServerError, "down"));
        var content = await FetchAsync(path, handler);

        Assert.Equal("old", content);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Refreshes_stale_cache_on_success()
    {
        var path = CachePath();
        Directory.CreateDirectory(_directory);
        File.WriteAllText(path, "old");
        File.SetLastWriteTimeUtc(path, Now.AddHours(-1).UtcDateTime);

        var handler = new StubHandler(_ => Response(HttpStatusCode.OK, "new"));
        var content = await FetchAsync(path, handler);

        Assert.Equal("new", content);
        Assert.Equal("new", File.ReadAllText(path));
    }

    [Fact]
    public async Task Returns_null_when_download_fails_without_cache()
    {
        var handler = new StubHandler(_ => Response(HttpStatusCode.InternalServerError, "down"));

        Assert.Null(await FetchAsync(CachePath(), handler));
    }

    private async Task<string?> FetchAsync(string cachePath, StubHandler handler)
    {
        using var http = new HttpClient(handler);
        var cache = new HttpContentCache(http, new FixedTimeProvider(Now), new StatusReporter());
        var source = new ServerSource("https://example.test/list", cachePath, "test", ServerSourceKind.LinkList);
        return await cache.FetchAsync(source, CancellationToken.None);
    }

    private string CachePath() => Path.Combine(_directory, "cache.txt");

    private static HttpResponseMessage Response(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body),
    };

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(responder(request));
        }
    }
}

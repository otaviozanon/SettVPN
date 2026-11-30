using System.Net;
using System.Text;
using SettVpn.Infrastructure.Networking;

namespace SettVpn.Tests.Networking;

public sealed class IpApiCountryClientTests
{
    [Fact]
    public async Task Parses_successful_entries()
    {
        const string json = """
            [
              {"status":"success","query":"1.2.3.4","countryCode":"US"},
              {"status":"fail","query":"5.6.7.8","countryCode":""}
            ]
            """;

        using var http = new HttpClient(new StubHandler(json));
        var result = await new IpApiCountryClient(http).GetCountryCodesAsync(["1.2.3.4", "5.6.7.8"], CancellationToken.None);

        Assert.Single(result);
        Assert.Equal("US", result["1.2.3.4"]);
    }

    [Fact]
    public async Task Swallows_provider_failures()
    {
        using var http = new HttpClient(new StubHandler("oops", HttpStatusCode.InternalServerError));
        var result = await new IpApiCountryClient(http).GetCountryCodesAsync(["1.2.3.4"], CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task Chunks_requests_by_100()
    {
        var handler = new CountingHandler("[]");
        using var http = new HttpClient(handler);
        var ips = Enumerable.Range(0, 201).Select(i => $"10.0.{i / 250}.{i % 250}").ToArray();

        await new IpApiCountryClient(http).GetCountryCodesAsync(ips, CancellationToken.None);

        Assert.Equal(3, handler.Calls);
    }

    private sealed class StubHandler(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }

    private sealed class CountingHandler(string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}

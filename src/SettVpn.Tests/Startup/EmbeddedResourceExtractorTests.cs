using SettVpn.Infrastructure.Startup;

namespace SettVpn.Tests.Startup;

public sealed class EmbeddedResourceExtractorTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-extract-{Guid.NewGuid():N}");

    [Fact]
    public void Extracts_resource_and_creates_directories()
    {
        var destination = Path.Combine(_directory, "nested", "sample.txt");

        Assert.True(EmbeddedResourceExtractor.Extract(Assembly(), "embedded-sample.txt", destination));
        Assert.Contains("payload-v1", File.ReadAllText(destination));
    }

    [Fact]
    public void Rewrites_tampered_file()
    {
        var destination = Path.Combine(_directory, "sample.txt");
        Assert.True(EmbeddedResourceExtractor.Extract(Assembly(), "embedded-sample.txt", destination));

        File.WriteAllText(destination, "tampered");

        Assert.True(EmbeddedResourceExtractor.Extract(Assembly(), "embedded-sample.txt", destination));
        Assert.Contains("payload-v1", File.ReadAllText(destination));
    }

    [Fact]
    public void Returns_false_for_missing_resource()
    {
        var destination = Path.Combine(_directory, "missing.bin");

        Assert.False(EmbeddedResourceExtractor.Extract(Assembly(), "does-not-exist.bin", destination));
        Assert.False(File.Exists(destination));
    }

    [Fact]
    public void Returns_false_when_destination_is_a_directory()
    {
        var destination = Path.Combine(_directory, "sample.txt");
        Directory.CreateDirectory(destination);

        Assert.False(EmbeddedResourceExtractor.Extract(Assembly(), "embedded-sample.txt", destination));
    }

    private static System.Reflection.Assembly Assembly() => typeof(EmbeddedResourceExtractorTests).Assembly;

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

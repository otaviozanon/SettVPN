using SettVpn.Domain.Configuration;
using SettVpn.Infrastructure.Settings;

namespace SettVpn.Tests.Settings;

public sealed class AppSettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-settings-{Guid.NewGuid():N}");
    private readonly string _path;

    public AppSettingsStoreTests()
    {
        _path = Path.Combine(_directory, "settings.json");
    }

    [Fact]
    public void Returns_defaults_when_file_is_missing()
    {
        var settings = new AppSettingsStore(_path).Load();

        Assert.False(settings.StartMinimized);
        Assert.False(settings.StartWithWindows);
        Assert.Equal("en", settings.Language);
    }

    [Fact]
    public void Round_trips_settings()
    {
        var store = new AppSettingsStore(_path);
        var saved = new AppSettings
        {
            StartMinimized = true,
            StartWithWindows = true,
            Language = "pt",
        };

        Assert.True(store.Save(saved));

        var loaded = store.Load();
        Assert.True(loaded.StartMinimized);
        Assert.True(loaded.StartWithWindows);
        Assert.Equal("pt", loaded.Language);
    }

    [Fact]
    public void Save_overwrites_existing_file_without_leaving_temp()
    {
        var store = new AppSettingsStore(_path);
        Assert.True(store.Save(new AppSettings { Language = "en" }));
        Assert.True(store.Save(new AppSettings { Language = "pt" }));

        Assert.Equal("pt", store.Load().Language);
        Assert.False(File.Exists(_path + ".tmp"));
    }

    [Fact]
    public void Reads_keys_case_insensitively()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_path, """{"startminimized":true,"startwithwindows":false,"language":"pt"}""");

        var loaded = new AppSettingsStore(_path).Load();

        Assert.True(loaded.StartMinimized);
        Assert.Equal("pt", loaded.Language);
    }

    [Fact]
    public void Falls_back_to_defaults_on_corrupt_json()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_path, "{ not json");

        var loaded = new AppSettingsStore(_path).Load();

        Assert.False(loaded.StartMinimized);
        Assert.Equal("en", loaded.Language);
    }

    [Fact]
    public void Ignores_unknown_language()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_path, """{"Language":"de"}""");

        Assert.Equal("en", new AppSettingsStore(_path).Load().Language);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

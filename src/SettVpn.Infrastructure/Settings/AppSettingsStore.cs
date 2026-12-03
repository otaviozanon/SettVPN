using System.Text.Json;
using SettVpn.Domain.Configuration;

namespace SettVpn.Infrastructure.Settings;

/// <summary>
/// Port of Get-AppSettings/Save-AppSettings. Same file (%APPDATA%\SettVPN\settings.json)
/// so existing preferences survive the migration.
/// </summary>
public sealed class AppSettingsStore
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
    };

    private readonly string _path;

    public AppSettingsStore(string path)
    {
        _path = path;
    }

    public AppSettings Load()
    {
        var settings = new AppSettings();

        try
        {
            if (!File.Exists(_path))
            {
                return settings;
            }

            var raw = File.ReadAllText(_path);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return settings;
            }

            var dto = JsonSerializer.Deserialize<SettingsDto>(raw, ReadOptions);
            if (dto is null)
            {
                return settings;
            }

            return new AppSettings
            {
                StartMinimized = dto.StartMinimized ?? settings.StartMinimized,
                StartWithWindows = dto.StartWithWindows ?? settings.StartWithWindows,
                Language = dto.Language is "en" or "pt" ? dto.Language : settings.Language,
            };
        }
        catch (Exception)
        {
            return settings;
        }
    }

    public bool Save(AppSettings settings)
    {
        try
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var dto = new SettingsDto
            {
                StartMinimized = settings.StartMinimized,
                StartWithWindows = settings.StartWithWindows,
                Language = settings.Language,
            };

            var temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(dto, WriteOptions));
            File.Move(temp, _path, overwrite: true);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private sealed class SettingsDto
    {
        public bool? StartMinimized { get; set; }

        public bool? StartWithWindows { get; set; }

        public string? Language { get; set; }
    }
}

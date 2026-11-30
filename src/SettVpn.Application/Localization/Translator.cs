using System.Text.Json;

namespace SettVpn.Application.Localization;

/// <summary>
/// Port of T/Get-UiStringsPt. Key is the English text; the Portuguese resource
/// maps it to the localized text, and the reverse map supports live language switch.
/// </summary>
public sealed class Translator
{
    private static readonly IReadOnlyDictionary<string, string> Portuguese = LoadPortuguese();
    private static readonly IReadOnlyDictionary<string, string> English = BuildReverse(Portuguese);

    private string _language = "en";

    public Translator(string language = "en")
    {
        Language = language;
    }

    public string Language
    {
        get => _language;
        set => _language = string.Equals(value, "pt", StringComparison.OrdinalIgnoreCase) ? "pt" : "en";
    }

    public string Translate(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        var map = _language == "pt" ? Portuguese : English;
        return map.TryGetValue(text, out var translated) ? translated : text;
    }

    private static IReadOnlyDictionary<string, string> LoadPortuguese()
    {
        var empty = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var assembly = typeof(Translator).Assembly;
        var resource = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith("strings.pt.json", StringComparison.OrdinalIgnoreCase));

        if (resource is null)
        {
            return empty;
        }

        using var stream = assembly.GetManifestResourceStream(resource);
        if (stream is null)
        {
            return empty;
        }

        var map = JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
        return map is null
            ? empty
            : new Dictionary<string, string>(map, StringComparer.OrdinalIgnoreCase);
    }

    private static IReadOnlyDictionary<string, string> BuildReverse(IReadOnlyDictionary<string, string> portuguese)
    {
        var reverse = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in portuguese)
        {
            // Format strings keep their placeholders; PS intentionally skips keys with ':'.
            if (pair.Key.Contains(':', StringComparison.Ordinal) || string.IsNullOrEmpty(pair.Value))
            {
                continue;
            }

            reverse.TryAdd(pair.Value, pair.Key);
        }

        return reverse;
    }
}

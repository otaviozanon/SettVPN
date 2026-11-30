using System.Globalization;
using System.Text.RegularExpressions;

namespace SettVpn.Application.Localization;

/// <summary>
/// Port of Get-CountryNamePt/Get-CountryCodeFromName. English names come from
/// RegionInfo; Portuguese has an explicit table so the UI does not depend on
/// Windows display-language packs.
/// </summary>
public static class CountryNames
{
    private static readonly Regex CodeToken = new(
        @"(?<![A-Za-z])([A-Z]{2})(?![A-Za-z])",
        RegexOptions.CultureInvariant);

    private static readonly IReadOnlyDictionary<string, string> PortugueseNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["US"] = "Estados Unidos",
            ["BR"] = "Brasil",
            ["FR"] = "Franca",
            ["RU"] = "Russia",
            ["DE"] = "Alemanha",
            ["NL"] = "Holanda",
            ["GB"] = "Reino Unido",
            ["CA"] = "Canada",
            ["JP"] = "Japao",
            ["SG"] = "Singapura",
            ["HK"] = "Hong Kong",
            ["KR"] = "Coreia do Sul",
            ["TR"] = "Turquia",
            ["UA"] = "Ucrania",
            ["PL"] = "Polonia",
            ["SE"] = "Suecia",
            ["IN"] = "India",
            ["IT"] = "Italia",
            ["ES"] = "Espanha",
            ["CH"] = "Suica",
            ["AR"] = "Argentina",
            ["CO"] = "Colombia",
            ["MX"] = "Mexico",
            ["CL"] = "Chile",
            ["PT"] = "Portugal",
            ["AT"] = "Austria",
            ["BE"] = "Belgica",
            ["BG"] = "Bulgaria",
            ["CZ"] = "Republica Tcheca",
            ["DK"] = "Dinamarca",
            ["FI"] = "Finlandia",
            ["GR"] = "Grecia",
            ["HU"] = "Hungria",
            ["IE"] = "Irlanda",
            ["IL"] = "Israel",
            ["NO"] = "Noruega",
            ["RO"] = "Romenia",
            ["ZA"] = "Africa do Sul",
            ["AU"] = "Australia",
            ["NZ"] = "Nova Zelandia",
            ["TW"] = "Taiwan",
            ["VN"] = "Vietna",
            ["TH"] = "Tailandia",
            ["MY"] = "Malasia",
            ["ID"] = "Indonesia",
            ["PH"] = "Filipinas",
            ["AE"] = "Emirados Arabes",
            ["SA"] = "Arabia Saudita",
            ["EG"] = "Egito",
            ["NG"] = "Nigeria",
            ["KE"] = "Quenia",
            ["PK"] = "Paquistao",
            ["BD"] = "Bangladesh",
            ["IR"] = "Ira",
            ["IQ"] = "Iraque",
            ["KZ"] = "Cazaquistao",
            ["GE"] = "Georgia",
            ["AM"] = "Armenia",
            ["AZ"] = "Azerbaijao",
            ["BY"] = "Bielorrussia",
            ["MD"] = "Moldavia",
            ["RS"] = "Servia",
            ["HR"] = "Croacia",
            ["SI"] = "Eslovenia",
            ["SK"] = "Eslovaquia",
            ["LT"] = "Lituania",
            ["LV"] = "Letonia",
            ["EE"] = "Estonia",
            ["CN"] = "China",
            ["LU"] = "Luxemburgo",
            ["IS"] = "Islandia",
            ["CY"] = "Chipre",
            ["MT"] = "Malta",
            ["MC"] = "Monaco",
            ["LI"] = "Liechtenstein",
            ["AD"] = "Andorra",
            ["DO"] = "Republica Dominicana",
            ["UY"] = "Uruguai",
            ["PY"] = "Paraguai",
            ["PE"] = "Peru",
            ["VE"] = "Venezuela",
            ["EC"] = "Equador",
            ["BO"] = "Bolivia",
            ["GT"] = "Guatemala",
            ["CR"] = "Costa Rica",
            ["PA"] = "Panama",
            ["CU"] = "Cuba",
            ["PR"] = "Porto Rico",
            ["AL"] = "Albania",
            ["BA"] = "Bosnia",
            ["MK"] = "Macedonia do Norte",
            ["ME"] = "Montenegro",
            ["XK"] = "Kosovo",
        };

    private static readonly IReadOnlyDictionary<string, string> EnglishFallback =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["XK"] = "Kosovo",
        };

    public static string GetName(string? code, string language)
    {
        if (string.IsNullOrEmpty(code))
        {
            return string.Empty;
        }

        if (!string.Equals(language, "pt", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var region = new RegionInfo(code);
                if (!string.IsNullOrEmpty(region.EnglishName))
                {
                    return region.EnglishName;
                }
            }
            catch (ArgumentException)
            {
                // Unknown code: fall back to the explicit table below.
            }

            if (EnglishFallback.TryGetValue(code, out var english))
            {
                return english;
            }
        }

        return PortugueseNames.TryGetValue(code, out var portuguese) ? portuguese : code;
    }

    public static string GetCodeFromName(string? name, string language)
    {
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        foreach (Match match in CodeToken.Matches(name))
        {
            var code = match.Groups[1].Value;
            var localized = GetName(code, language);
            if (localized.Length > 0 && !string.Equals(localized, code, StringComparison.OrdinalIgnoreCase))
            {
                return code;
            }
        }

        return string.Empty;
    }
}

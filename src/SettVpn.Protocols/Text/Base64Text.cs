using System.Text;

namespace SettVpn.Protocols.Text;

public static class Base64Text
{
    /// <summary>
    /// Port of ConvertFrom-Base64Text: accepts standard and URL-safe alphabets,
    /// tolerates missing padding, returns null when the input is not base64.
    /// </summary>
    public static string? Decode(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var normalized = text.Trim().Replace('-', '+').Replace('_', '/');
        while (normalized.Length % 4 != 0)
        {
            normalized += "=";
        }

        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

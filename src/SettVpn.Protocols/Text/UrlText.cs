namespace SettVpn.Protocols.Text;

public static class UrlText
{
    /// <summary>
    /// Port of Unescape-Safe: never throws, returns the original text when the
    /// percent-encoding is malformed.
    /// </summary>
    public static string Unescape(string? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        try
        {
            return Uri.UnescapeDataString(value);
        }
        catch (Exception)
        {
            return value;
        }
    }
}

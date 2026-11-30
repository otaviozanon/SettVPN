using System.Globalization;

namespace SettVpn.Domain.Formatting;

public static class ByteSize
{
    private static readonly string[] Units = ["KB", "MB", "GB", "TB"];

    /// <summary>
    /// Same thresholds as Format-Bytes. Formatted with the invariant culture so the
    /// value reads the same on every Windows locale.
    /// </summary>
    public static string Format(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        double value = bytes;
        foreach (var unit in Units)
        {
            value /= 1024;
            if (value < 1024)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:0.0} {1}", value, unit);
            }
        }

        return string.Format(CultureInfo.InvariantCulture, "{0:0.0} PB", value);
    }
}

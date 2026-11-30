using System.Globalization;
using System.Text.RegularExpressions;

namespace SettVpn.Infrastructure.Xray;

/// <summary>
/// Port of Get-XrayLogTail/Get-FailReason. Extracts short, useful reasons from the
/// last xray log lines instead of surfacing the raw log.
/// </summary>
public static class XrayLogReader
{
    private static readonly Regex Reason = new(
        @"\b\d{3}\s+(?:Conflict|Not Found|Bad Request|Bad Gateway|Moved Permanently|Moved Temporarily|Forbidden|Unauthorized|Service Unavailable|Internal Server Error|Gateway Timeout|Too Many Requests)|bad handshake|unexpected EOF|connection refused|i/o timeout|forcibly closed|wintun|tun2socks",
        RegexOptions.CultureInvariant);

    private static readonly Regex GenericError = new(
        @"\[(Error|Warning)\]",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex Prefix = new(
        @"^.*?\]\s*",
        RegexOptions.CultureInvariant);

    public static string ReadTail(string? logPath, int lines = 40)
    {
        if (string.IsNullOrEmpty(logPath) || !File.Exists(logPath) || lines <= 0)
        {
            return string.Empty;
        }

        try
        {
            var tail = File.ReadLines(logPath).TakeLast(lines).ToArray();
            var reasons = new List<string>();

            foreach (var line in tail)
            {
                foreach (Match match in Reason.Matches(line))
                {
                    var reason = match.Value.Trim();
                    if (reason.Length > 0 && !reasons.Contains(reason, StringComparer.OrdinalIgnoreCase))
                    {
                        reasons.Add(reason);
                    }
                }
            }

            if (reasons.Count > 0)
            {
                return Truncate(string.Join(" | ", reasons), 160);
            }

            var generic = tail.LastOrDefault(line => GenericError.IsMatch(line));
            if (generic is not null)
            {
                return Truncate(Prefix.Replace(generic, string.Empty), 120);
            }

            return string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    /// <summary>Port of Get-FailReason: " | reason" when there is a reason, otherwise empty.</summary>
    public static string FailReasonSuffix(string? logPath)
    {
        var tail = ReadTail(logPath);
        return tail.Length > 0 ? $" | {tail}" : string.Empty;
    }

    private static string Truncate(string value, int max)
    {
        return value.Length <= max
            ? value
            : string.Concat(value.AsSpan(0, max), "...");
    }
}

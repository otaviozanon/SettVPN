namespace SettVpn.Application.Servers;

/// <summary>Port of Get-ScanEtaSeconds/Get-ScanRemainingSeconds.</summary>
public static class ScanEta
{
    public static double Estimate(double elapsedSeconds, int total, int tested)
    {
        if (total <= 0 || tested <= 0)
        {
            return 0;
        }

        var average = elapsedSeconds / tested;
        return Math.Max(0, total - tested) * average;
    }

    public static int RemainingSeconds(DateTimeOffset deadline, DateTimeOffset now)
    {
        return (int)Math.Max(0, Math.Ceiling((deadline - now).TotalSeconds));
    }
}

namespace SettVpn.Infrastructure.Configuration;

/// <summary>
/// Runtime locations. Settings stay in %APPDATA% (same file as the PowerShell app);
/// mutable state/binaries move to %LOCALAPPDATA% to avoid the %TEMP% AV heuristic.
/// </summary>
public static class AppPaths
{
    private const string FolderName = "SettVPN";

    public static string DataDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        FolderName);

    public static string SettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        FolderName,
        "settings.json");

    public static string SourceCacheDirectory => Path.Combine(DataDirectory, "sources");

    public static string AppLog => Path.Combine(DataDirectory, "settvpn.log");

    public static string XrayExecutable => Path.Combine(DataDirectory, "v2ray.exe");

    public static string WintunLibrary => Path.Combine(DataDirectory, "wintun.dll");

    public static string GeoIpFile => Path.Combine(DataDirectory, "geoip.bin");

    public static string SplitDirectFile => Path.Combine(DataDirectory, "split-direct.txt");

    /// <summary>Admin-only folder (inherits the Program Files ACL) for binaries run by the elevated TUN supervisor.</summary>
    public static string ProtectedBinDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        FolderName,
        "tun-bin");

    public static string ProtectedXrayExecutable => Path.Combine(ProtectedBinDirectory, "v2ray.exe");
}

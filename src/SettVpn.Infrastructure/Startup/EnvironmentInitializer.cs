using System.Reflection;
using SettVpn.Infrastructure.Configuration;

namespace SettVpn.Infrastructure.Startup;

/// <summary>
/// Port of Initialize-Environment/Extract-V2Ray: materialize the binaries embedded in
/// the exe before starting the tunnel. The app decides when to call it (connect/TUN),
/// so the diagnostic console can run without them.
/// </summary>
public static class EnvironmentInitializer
{
    public static bool Initialize(Assembly? assembly = null)
    {
        var source = assembly ?? Assembly.GetEntryAssembly() ?? typeof(EnvironmentInitializer).Assembly;

        Directory.CreateDirectory(AppPaths.DataDirectory);

        return EmbeddedResourceExtractor.Extract(source, "v2ray.exe", AppPaths.XrayExecutable)
            && EmbeddedResourceExtractor.Extract(source, "wintun.dll", AppPaths.WintunLibrary)
            && EmbeddedResourceExtractor.Extract(source, "geoip.bin", AppPaths.GeoIpFile);
    }

    /// <summary>
    /// Elevated TUN path: materialize xray/wintun in the admin-only folder so a user-level
    /// process cannot swap them between extraction and launch. Returns the xray path or null.
    /// </summary>
    public static string? InitializeProtected(Assembly? assembly = null)
    {
        var source = assembly ?? Assembly.GetEntryAssembly() ?? typeof(EnvironmentInitializer).Assembly;

        Directory.CreateDirectory(AppPaths.ProtectedBinDirectory);

        return EmbeddedResourceExtractor.Extract(source, "v2ray.exe", AppPaths.ProtectedXrayExecutable)
            && EmbeddedResourceExtractor.Extract(source, "wintun.dll", Path.Combine(AppPaths.ProtectedBinDirectory, "wintun.dll"))
                ? AppPaths.ProtectedXrayExecutable
                : null;
    }
}

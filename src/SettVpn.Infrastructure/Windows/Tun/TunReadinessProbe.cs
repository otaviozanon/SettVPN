using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace SettVpn.Infrastructure.Windows.Tun;

public sealed record WintunAdapter(string Description, IReadOnlyList<string> IPv4Addresses);

/// <summary>
/// Port of Test-V2RayTun: a Wintun adapter must be up AND carry the IPv4 default route.
/// Without the route check the app would report TUN connected while traffic leaks.
/// </summary>
public sealed class TunReadinessProbe
{
    private readonly Func<IReadOnlyList<WintunAdapter>> _adapters;
    private readonly Func<string> _routeTable;

    public TunReadinessProbe(
        Func<IReadOnlyList<WintunAdapter>>? adapters = null,
        Func<string>? routeTable = null)
    {
        _adapters = adapters ?? DetectAdapters;
        _routeTable = routeTable ?? ReadRouteTable;
    }

    public bool IsReady()
    {
        try
        {
            var routes = _routeTable();

            foreach (var adapter in _adapters())
            {
                if (adapter.IPv4Addresses.Count == 0)
                {
                    continue;
                }

                foreach (var line in routes.Split('\n'))
                {
                    var columns = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    if (columns.Length >= 4
                        && columns[0] == "0.0.0.0"
                        && columns[1] == "0.0.0.0"
                        && adapter.IPv4Addresses.Contains(columns[3], StringComparer.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static bool IsTunAdapter(string description) =>
        description.Contains("Wintun", StringComparison.OrdinalIgnoreCase)
        || description.Contains("Xray", StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<WintunAdapter> DetectAdapters()
    {
            return NetworkInterface.GetAllNetworkInterfaces()
            .Where(network => network.OperationalStatus == OperationalStatus.Up
                && IsTunAdapter(network.Description))
            .Select(network => new WintunAdapter(
                network.Description,
                network.GetIPProperties().UnicastAddresses
                    .Where(address => address.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(address => address.Address.ToString())
                    .ToArray()))
            .ToArray();
    }

    private static string ReadRouteTable()
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "route.exe",
            Arguments = "print -4",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };

        using var process = Process.Start(startInfo);
        return process?.StandardOutput.ReadToEnd() ?? string.Empty;
    }
}

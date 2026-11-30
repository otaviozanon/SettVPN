using System.Net;
using System.Net.Sockets;

namespace SettVpn.Infrastructure.Networking;

/// <summary>Port of Get-FreePort. Falls back to the requested start if all 200 are busy.</summary>
public static class PortAllocator
{
    public static int FindFree(int start = 10808, IReadOnlyCollection<int>? exclude = null, int attempts = 200)
    {
        for (var port = start; port < start + attempts; port++)
        {
            if (exclude is not null && exclude.Contains(port))
            {
                continue;
            }

            TcpListener? listener = null;
            try
            {
                listener = new TcpListener(IPAddress.Loopback, port);
                listener.Start();
                return port;
            }
            catch (Exception)
            {
                // Port busy or invalid: try the next one.
            }
            finally
            {
                try
                {
                    listener?.Stop();
                }
                catch (Exception)
                {
                    // Nothing to recover from.
                }
            }
        }

        return start;
    }
}

using System.Security.Principal;

namespace SettVpn.Infrastructure.Windows.Security;

/// <summary>Port of Test-IsAdmin.</summary>
public static class AdminCheck
{
    public static bool IsAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}

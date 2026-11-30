using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SettVpn.Ui;

/// <summary>Port of Set-DarkTitleBar: dark caption on the native Windows title bar.</summary>
public static class DarkTitleBar
{
    public static void Apply(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            var on = 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (19 on older builds).
            DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));
            DwmSetWindowAttribute(hwnd, 19, ref on, sizeof(int));

            // Caption colors in COLORREF 0x00BBGGRR.
            var caption = 0x00171414;
            var text = 0x00EFEDED;
            var border = 0x00302A2A;
            DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
            DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));
            DwmSetWindowAttribute(hwnd, 34, ref border, sizeof(int));
        }
        catch (Exception)
        {
            // Older Windows builds ignore the attribute; the window still works.
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}

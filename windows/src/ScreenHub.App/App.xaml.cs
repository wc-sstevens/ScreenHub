using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ScreenHub.App;

public partial class App : Application
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private const int DwmUseImmersiveDarkMode = 20;

    /// <summary>Dark title bar on Windows 10 1809 and later. Older builds ignore the attribute.</summary>
    public static void UseDarkTitleBar(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            var enabled = 1;
            _ = DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref enabled, sizeof(int));
        };
    }
}

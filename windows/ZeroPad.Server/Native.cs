using System.Runtime.InteropServices;

namespace ZeroPad.Server;

internal static class Native
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Dark title bar on Windows 10 20H1+ and Windows 11. Older systems just keep the light one.</summary>
    public static void UseDarkTitleBar(IntPtr handle)
    {
        try
        {
            var on = 1;
            // 20 is the documented attribute; 19 was used before Windows 10 build 18985.
            if (DwmSetWindowAttribute(handle, 20, ref on, sizeof(int)) != 0)
                DwmSetWindowAttribute(handle, 19, ref on, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }
}

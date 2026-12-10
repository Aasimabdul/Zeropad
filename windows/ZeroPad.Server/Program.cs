namespace ZeroPad.Server;

internal static class Program
{
    [STAThread]
    public static void Main()
    {
        // The listeners use fixed ports, so a second copy could only fail. Bring the first one forward instead.
        using var single = new Mutex(true, @"Local\ZeroPad.Companion.SingleInstance", out var first);
        if (!first)
        {
            MessageBox.Show("ZeroPad is already running. Look for its icon in the notification area.",
                "ZeroPad", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

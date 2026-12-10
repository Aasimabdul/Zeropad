namespace ZeroPad.Server;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(args.Any(a => string.Equals(a, "--background", StringComparison.OrdinalIgnoreCase))));
    }
}

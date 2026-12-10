using System.Reflection;
using System.Runtime.InteropServices;
using ZeroPad.Server;

namespace ZeroPad.Linux;

internal static class Program
{
    private const string Help = """
        zeropad - use your Android phone as a game controller on this Linux PC

        Usage: zeropad [options]

          --plain         no full-screen view, just log lines (use this for systemd)
          --no-virtual    accept input but do not create a virtual controller
          --new-pin       make a new pairing PIN, print it and exit
          --pin           print the current pairing PIN and exit
          --version       print the version and exit
          --help          show this text

        Keys in the full-screen view:  n new PIN   s start/stop   q quit
        The PIN is stored in ~/.local/share/ZeroPad/pairing.pin. Use private networks only.
        """;

    public static int Main(string[] args)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0";
        var plain = false;
        var useVirtual = true;
        foreach (var arg in args)
        {
            switch (arg)
            {
                case "--help" or "-h": Console.WriteLine(Help); return 0;
                case "--version": Console.WriteLine("zeropad " + version); return 0;
                case "--pin": Console.WriteLine(PairingKey.LoadOrCreatePin()); return 0;
                case "--new-pin": Console.WriteLine(PairingKey.CreateNewPin()); return 0;
                case "--plain": plain = true; break;
                case "--no-virtual": useVirtual = false; break;
                default:
                    Console.Error.WriteLine("Unknown option: " + arg + "\nTry: zeropad --help");
                    return 2;
            }
        }

        if (!OperatingSystem.IsLinux())
        {
            Console.Error.WriteLine("This receiver is for Linux. On Windows use ZeroPad.exe.");
            return 1;
        }

        using var stop = new CancellationTokenSource();
        using var sigint = PosixSignalRegistration.Create(PosixSignal.SIGINT, c => { c.Cancel = true; stop.Cancel(); });
        using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, c => { c.Cancel = true; stop.Cancel(); });

        using var receiver = new Receiver();
        var started = receiver.Start(useVirtual);

        var interactive = !plain && !Console.IsOutputRedirected && !Console.IsInputRedirected;
        if (interactive)
        {
            new Screen(version).Run(receiver, stop.Token);
            return 0;
        }

        // Plain mode: print how to connect, then log until told to stop.
        var addresses = Receiver.LocalAddresses();
        Console.WriteLine($"ZeroPad receiver {version}");
        Console.WriteLine("PIN:     " + receiver.Pin);
        Console.WriteLine("Address: " + (addresses.Count > 0 ? string.Join(", ", addresses) : "no network found"));
        Console.WriteLine();
        if (!started) { foreach (var line in receiver.DrainLog()) Console.WriteLine(line); return 1; }

        while (!stop.IsCancellationRequested)
        {
            foreach (var line in receiver.DrainLog()) Console.WriteLine(line);
            stop.Token.WaitHandle.WaitOne(500);
        }
        return 0;
    }
}

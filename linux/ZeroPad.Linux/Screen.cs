using System.Text;

namespace ZeroPad.Linux;

/// <summary>The terminal window: one screen, redrawn twice a second. Keys: n = new PIN, q = quit.</summary>
internal sealed class Screen
{
    private const string Esc = "\u001b[";
    private readonly bool _colour = Environment.GetEnvironmentVariable("NO_COLOR") is null;
    private readonly List<string> _log = new();
    private readonly string _version;

    public Screen(string version) => _version = version;

    public void Run(Receiver receiver, CancellationToken stop)
    {
        var out_ = Console.Out;
        out_.Write(Esc + "?1049h" + Esc + "?25l"); // alternate screen, hide cursor
        try
        {
            var addresses = Receiver.LocalAddresses();
            var nextAddressCheck = DateTime.UtcNow.AddSeconds(3);
            while (!stop.IsCancellationRequested)
            {
                foreach (var line in receiver.DrainLog()) { _log.Add(line); if (_log.Count > 200) _log.RemoveAt(0); }
                receiver.Sample();
                if (DateTime.UtcNow >= nextAddressCheck) { addresses = Receiver.LocalAddresses(); nextAddressCheck = DateTime.UtcNow.AddSeconds(3); }
                out_.Write(Render(receiver, addresses));
                out_.Flush();

                var until = DateTime.UtcNow.AddMilliseconds(500);
                while (DateTime.UtcNow < until && !stop.IsCancellationRequested)
                {
                    if (Console.KeyAvailable)
                    {
                        var key = Console.ReadKey(true);
                        if (key.Key == ConsoleKey.Q || (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control))) return;
                        if (key.Key == ConsoleKey.N) { receiver.NewPin(); break; }
                        if (key.Key == ConsoleKey.S) { if (receiver.Listening) receiver.Stop(); else receiver.Start(true); break; }
                    }
                    Thread.Sleep(30);
                }
            }
        }
        finally
        {
            out_.Write(Esc + "?25h" + Esc + "?1049l");
            out_.Flush();
        }
    }

    private string Render(Receiver r, List<string> addresses)
    {
        var width = Math.Clamp(SafeWidth(), 40, 100);
        var height = Math.Max(14, SafeHeight());
        var sb = new StringBuilder();
        sb.Append(Esc + "H"); // home; each line clears its own tail, so no flicker from a full clear

        void Line(string text = "") { sb.Append(text).Append(Esc + "K\n"); }

        Line();
        Line("  " + Bold("ZeroPad") + Dim("  PC receiver " + _version + " (Linux)"));
        Line();
        var pin = r.Pin.Length == 6 ? r.Pin[..3] + " " + r.Pin[3..] : "------";
        Line("  " + Dim("Pairing PIN ".PadRight(14)) + Accent(Bold(pin)));
        Line("  " + Dim("PC address ".PadRight(14)) + (addresses.Count > 0 ? addresses[0] : "no network found") +
             (addresses.Count > 1 ? Dim("   also " + string.Join(", ", addresses.Skip(1).Take(2))) : ""));
        Line();
        Row(Line, "Server", r.Listening ? State.Good : State.Idle,
            r.Listening ? $"Listening  ·  Wi-Fi UDP {r.WifiPort}  ·  USB TCP {r.UsbPort}" : (r.StartError ?? "Stopped"));
        Row(Line, "Virtual pad", r.PadReady ? State.Good : State.Caution, Trim(r.PadNote == "" ? "Not started" : r.PadNote, width - 22));
        Row(Line, "Phone", r.PhoneActive ? State.Good : State.Idle,
            r.PhoneActive ? $"Connected  ·  {r.UpdatesPerSecond} updates per second" : (r.Listening ? "Waiting for a phone" : "Not listening"));
        Line();
        Line("  " + Dim("Activity"));

        var room = height - 13;
        foreach (var line in _log.Skip(Math.Max(0, _log.Count - room)))
            Line("  " + Trim(line, width - 4));
        for (var i = Math.Min(room, _log.Count); i < room; i++) Line();

        sb.Append(Esc + $"{height};1H" + Esc + "2K");
        sb.Append("  " + Dim("n new PIN   s start/stop   q quit   ·   private networks only"));
        return sb.ToString();
    }

    private enum State { Idle, Good, Caution }

    private void Row(Action<string> line, string caption, State state, string value)
    {
        var dot = state switch { State.Good => Rgb(103, 178, 111, "●"), State.Caution => Rgb(217, 164, 65, "●"), _ => Dim("●") };
        line("  " + dot + " " + Dim(caption.PadRight(14)) + value);
    }

    private static string Trim(string text, int max) => text.Length <= max ? text : text[..Math.Max(0, max - 1)] + "…";
    private string Bold(string s) => _colour ? Esc + "1m" + s + Esc + "22m" : s;
    private string Dim(string s) => _colour ? Rgb(154, 151, 143, s) : s;
    private string Accent(string s) => _colour ? Rgb(239, 125, 70, s) : s;
    private string Rgb(int r, int g, int b, string s) => _colour ? $"{Esc}38;2;{r};{g};{b}m{s}{Esc}39m" : s;

    private static int SafeWidth() { try { return Console.WindowWidth; } catch { return 80; } }
    private static int SafeHeight() { try { return Console.WindowHeight; } catch { return 24; } }
}

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using ZeroPad.Server;

namespace ZeroPad.Linux;

/// <summary>Owns the listeners, the virtual pad and the status numbers. The terminal screen and the plain log mode both sit on top of it.</summary>
internal sealed class Receiver : IDisposable
{
    private readonly ConcurrentQueue<string> _lines = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private ZeroPadServer? _server;
    private ControllerHost? _host;
    private long _lastAccepted;
    private long _lastSampleMs;

    public string Pin { get; private set; } = "";
    public bool Listening { get; private set; }
    public bool PadReady { get; private set; }
    public string PadNote { get; private set; } = "";
    public bool PhoneActive { get; private set; }
    public long UpdatesPerSecond { get; private set; }
    public long Accepted { get; private set; }
    public int WifiPort => _server?.WifiPort ?? ZeroPadServer.DefaultWifiPort;
    public int UsbPort => _server?.UsbPort ?? ZeroPadServer.DefaultUsbPort;
    public string? StartError { get; private set; }

    public bool Start(bool useVirtualPad)
    {
        Stop();
        StartError = null;
        IPadSink? pad = null;
        try
        {
            Pin = PairingKey.LoadOrCreatePin();
            if (useVirtualPad)
            {
                pad = UInputPad.TryCreate(out var reason);
                PadReady = pad is not null;
                PadNote = PadReady ? "Xbox 360 pad created through /dev/uinput" : reason;
                if (!PadReady) Log("Virtual controller unavailable: " + reason);
            }
            else
            {
                PadNote = "Disabled (--no-virtual)";
            }

            _host = new ControllerHost(PairingKey.LoadOrCreate(), pad, log: Log);
            _server = new ZeroPadServer(_host, log: Log);
            _server.Start();
            Listening = true;
            _lastAccepted = 0;
            Log($"Listening on UDP {_server.WifiPort} and USB (TCP {_server.UsbPort}).");
            return true;
        }
        catch (SocketException ex)
        {
            Cleanup(pad);
            StartError = $"Could not open the network ports ({ex.SocketErrorCode}). Is another copy of ZeroPad running?";
        }
        catch (Exception ex)
        {
            Cleanup(pad);
            StartError = "Could not start: " + ex.Message;
        }
        Log(StartError!);
        return false;
    }

    private void Cleanup(IPadSink? pad)
    {
        if (_host is not null) _host.Shutdown(); else pad?.Dispose();
        _host = null;
        _server = null;
        Listening = false;
        PadReady = false;
    }

    public void Stop()
    {
        if (_server is null) return;
        _server.Dispose(); // shuts down the host and the virtual pad as well
        _server = null;
        _host = null;
        Listening = false;
        PadReady = false;
        PhoneActive = false;
        UpdatesPerSecond = 0;
        Log("Server stopped.");
    }

    public void NewPin()
    {
        var wasListening = Listening;
        var useVirtual = PadReady || PadNote.StartsWith("No permission", StringComparison.Ordinal) || wasListening;
        Stop();
        Pin = PairingKey.CreateNewPin();
        Log("Pairing PIN changed.");
        if (wasListening) Start(useVirtual);
    }

    /// <summary>Call about twice a second: refreshes the live numbers.</summary>
    public void Sample()
    {
        var status = _host?.Status;
        if (status is null) { PhoneActive = false; return; }
        PhoneActive = status.Value.PhoneActive;
        Accepted = status.Value.Accepted;
        var now = _clock.ElapsedMilliseconds;
        if (now - _lastSampleMs >= 1000)
        {
            UpdatesPerSecond = (Accepted - _lastAccepted) * 1000 / Math.Max(1, now - _lastSampleMs);
            _lastAccepted = Accepted;
            _lastSampleMs = now;
        }
    }

    public IEnumerable<string> DrainLog()
    {
        while (_lines.TryDequeue(out var line)) yield return line;
    }

    private void Log(string text) => _lines.Enqueue(DateTime.Now.ToString("HH:mm:ss") + "  " + text);

    public static List<string> LocalAddresses()
    {
        var all = new List<string>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up ||
                nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            foreach (var ua in nic.GetIPProperties().UnicastAddresses)
            {
                var text = ua.Address.ToString();
                if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address) &&
                    !text.StartsWith("169.254.", StringComparison.Ordinal))
                    all.Add(text);
            }
        }
        // Private LAN addresses first: that is what the phone needs.
        return all.OrderBy(a => IsPrivate(a) ? 0 : 1).ToList();
    }

    private static bool IsPrivate(string a)
    {
        if (a.StartsWith("192.168.", StringComparison.Ordinal) || a.StartsWith("10.", StringComparison.Ordinal)) return true;
        var p = a.Split('.');
        return p.Length > 1 && p[0] == "172" && int.TryParse(p[1], out var second) && second is >= 16 and <= 31;
    }

    public void Dispose() => Stop();
}

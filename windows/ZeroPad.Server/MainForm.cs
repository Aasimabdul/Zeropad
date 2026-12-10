using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using ZeroPad.Server.Controls;

namespace ZeroPad.Server;

internal sealed class MainForm : Form
{
    private readonly PinBox _pin = new();
    private readonly Label _address = new();
    private readonly Label _otherAddresses = new();
    private readonly StatusRow _serverRow = new() { Caption = "Server" };
    private readonly StatusRow _driverRow = new() { Caption = "Virtual controller" };
    private readonly StatusRow _phoneRow = new() { Caption = "Phone" };
    private readonly StatusRow _inputRow = new() { Caption = "Input" };
    private readonly LogView _log = new();
    private readonly FlatButton _toggle = new() { Kind = ButtonKind.Primary };
    private readonly NotifyIcon _tray = new();
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 500 };
    private readonly ConcurrentQueue<(string Text, LogLevel Level)> _pending = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private ZeroPadServer? _server;
    private ControllerHost? _host;
    private bool _running;
    private bool _driverReady;
    private bool _quitting;
    private bool _trayHintShown;
    private string _primaryAddress = "";
    private long _lastAccepted;
    private long _lastSampleMs;
    private long _rate;
    private long _lastAddressCheckMs = -10_000;

    public MainForm()
    {
        Text = "ZeroPad";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(860, 500);
        MinimumSize = new Size(760, 460);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body(9.5f);
        DoubleBuffered = true;

        BuildLayout();
        BuildTray();

        _tick.Tick += (_, _) => OnTick();
        Shown += (_, _) => { StartServer(); _tick.Start(); };
        FormClosing += OnFormClosing;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.UseDarkTitleBar(Handle);
    }

    // ---------- layout ----------

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Background,
            Margin = Padding.Empty, Padding = Padding.Empty,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);
        root.Controls.Add(BuildPairingColumn(), 0, 0);
        root.Controls.Add(BuildStatusColumn(), 1, 0);
    }

    private Control BuildPairingColumn()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(32, 30, 28, 26) };
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Surface, Margin = Padding.Empty,
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.Controls.Add(stack);

        var name = new Label
        {
            Text = "ZeroPad", Font = Theme.Semibold(17f), ForeColor = Theme.Text, AutoSize = true,
            Margin = new Padding(0, 0, 0, 2),
        };
        var version = new Label
        {
            Text = "PC receiver  " + (typeof(MainForm).Assembly.GetName().Version?.ToString(3) ?? ""),
            ForeColor = Theme.TextFaint, AutoSize = true, Margin = new Padding(0, 0, 0, 34),
        };

        var pinCaption = Caption("Pairing PIN");
        _pin.Dock = DockStyle.Top;
        _pin.Margin = new Padding(0, 0, 0, 10);
        _pin.CopyRequested += (_, _) => CopyText(_pin.Pin, "PIN");

        var pinActions = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 30), BackColor = Theme.Surface, WrapContents = false };
        var copyPin = Link("Copy PIN", () => CopyText(_pin.Pin, "PIN"));
        var newPin = Link("New PIN", NewPin);
        pinActions.Controls.Add(copyPin);
        pinActions.Controls.Add(newPin);

        var addressCaption = Caption("PC address");
        _address.Font = Theme.Mono(15f, FontStyle.Bold);
        _address.ForeColor = Theme.Text;
        _address.AutoSize = true;
        _address.Margin = new Padding(0, 0, 0, 4);
        _otherAddresses.ForeColor = Theme.TextFaint;
        _otherAddresses.AutoSize = true;
        _otherAddresses.MaximumSize = new Size(270, 0);
        _otherAddresses.Margin = new Padding(0, 0, 0, 6);
        var addressActions = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Surface, WrapContents = false, Margin = Padding.Empty };
        addressActions.Controls.Add(Link("Copy address", () => CopyText(_primaryAddress, "address")));

        var note = new Label
        {
            Text = "Type the address and PIN into the ZeroPad app on your phone. Both devices must be on the same private network.",
            ForeColor = Theme.TextFaint, AutoSize = true, MaximumSize = new Size(270, 0), Margin = new Padding(0, 16, 0, 0),
        };

        foreach (var control in new Control[] { name, version, pinCaption, _pin, pinActions, addressCaption, _address, _otherAddresses, addressActions })
        {
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.Controls.Add(control);
        }
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stack.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Margin = Padding.Empty });
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.Controls.Add(note);
        return panel;
    }

    private Control BuildStatusColumn()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(32, 30, 32, 26) };
        var stack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Background, Margin = Padding.Empty };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.Controls.Add(stack);

        var statusCaption = Caption("Status");
        statusCaption.Margin = new Padding(0, 0, 0, 8);

        var rows = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Height = 4 * 28, Margin = new Padding(0, 0, 0, 26) };
        // Docked to the top in reverse order so they read top to bottom.
        foreach (var row in new[] { _inputRow, _phoneRow, _driverRow, _serverRow })
            rows.Controls.Add(row);

        var activityCaption = Caption("Activity");
        activityCaption.Margin = new Padding(0, 0, 0, 8);

        var logFrame = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(14, 12, 10, 12), Margin = new Padding(0, 0, 0, 18) };
        _log.Dock = DockStyle.Fill;
        logFrame.Controls.Add(_log);

        var actions = new FlowLayoutPanel
        {
            AutoSize = true, BackColor = Theme.Background, WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty,
        };
        _toggle.Text = "Stop server";
        _toggle.Click += (_, _) => { if (_running) StopServer(); else StartServer(); };
        var hide = new FlatButton { Text = "Hide to tray", Kind = ButtonKind.Secondary };
        hide.Click += (_, _) => Hide();
        actions.Controls.Add(_toggle);
        actions.Controls.Add(hide);

        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.Controls.Add(statusCaption);
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 4 * 28 + 26));
        stack.Controls.Add(rows);
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.Controls.Add(activityCaption);
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stack.Controls.Add(logFrame);
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.Controls.Add(actions);
        return panel;
    }

    private static Label Caption(string text) => new()
    {
        Text = text, ForeColor = Theme.TextDim, Font = Theme.Semibold(9f), AutoSize = true, Margin = new Padding(0, 0, 0, 4),
    };

    private static FlatButton Link(string text, Action onClick)
    {
        var button = new FlatButton { Text = text, Kind = ButtonKind.Link, Margin = new Padding(0, 0, 18, 0) };
        button.Click += (_, _) => onClick();
        return button;
    }

    private void BuildTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Show ZeroPad", null, (_, _) => ShowWindow());
        menu.Items.Add("Copy PIN", null, (_, _) => CopyText(_pin.Pin, "PIN"));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => { _quitting = true; Close(); });
        _tray.Icon = Icon;
        _tray.Text = "ZeroPad";
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowWindow();
        _tray.Visible = true;
    }

    private void ShowWindow()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_quitting && e.CloseReason == CloseReason.UserClosing)
        {
            // Closing the window keeps the receiver running; Quit in the tray menu really exits.
            e.Cancel = true;
            Hide();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                _tray.ShowBalloonTip(3000, "ZeroPad is still running", "Use the tray icon to open it again or quit.", ToolTipIcon.Info);
            }
            return;
        }
        _tick.Stop();
        StopServer();
        _tray.Visible = false;
        _tray.Dispose();
    }

    // ---------- server ----------

    private void StartServer()
    {
        if (_running) return;
        IPadSink? pad = null;
        ControllerHost? host = null;
        try
        {
            _pin.Pin = PairingKey.LoadOrCreatePin();
            RefreshAddresses(force: true);

            try
            {
                pad = new VirtualController();
                _driverReady = true;
            }
            catch (Exception ex)
            {
                _driverReady = false;
                Log("Virtual controller unavailable (" + ex.GetType().Name + "). Install ViGEmBus so games can see a pad.", LogLevel.Warning);
            }

            host = new ControllerHost(PairingKey.LoadOrCreate(), pad, log: Enqueue);
            var server = new ZeroPadServer(host, log: Enqueue);
            server.Start();
            _host = host;
            _server = server;
            _running = true;
            _lastAccepted = 0;
            Log("Listening on UDP " + server.WifiPort + " and USB (TCP " + server.UsbPort + ").", LogLevel.Info);
        }
        catch (SocketException ex)
        {
            if (host is null) pad?.Dispose(); else host.Shutdown();
            Log("Could not open the network ports (" + ex.SocketErrorCode + "). Is another copy of ZeroPad or a game server using UDP 26760?", LogLevel.Warning);
        }
        catch (Exception ex)
        {
            if (host is null) pad?.Dispose(); else host.Shutdown();
            Log("Could not start: " + ex.Message, LogLevel.Warning);
        }
        UpdateRows();
    }

    private void StopServer()
    {
        if (_server is null) { _running = false; return; }
        _server.Dispose(); // also shuts the host and the virtual pad down
        _server = null;
        _host = null;
        _running = false;
        _driverReady = false;
        if (!IsDisposed) { Log("Server stopped.", LogLevel.Info); UpdateRows(); }
    }

    private void NewPin()
    {
        var answer = MessageBox.Show(this,
            "Make a new PIN? Phones paired with the current one will need the new PIN before they can connect again.",
            "New PIN", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
        if (answer != DialogResult.OK) return;
        var wasRunning = _running;
        StopServer();
        PairingKey.CreateNewPin();
        Log("Pairing PIN changed.", LogLevel.Info);
        if (wasRunning) StartServer(); else _pin.Pin = PairingKey.LoadOrCreatePin();
    }

    // ---------- status ----------

    private void OnTick()
    {
        while (_pending.TryDequeue(out var item)) _log.Add(item.Text, item.Level);
        if (_clock.ElapsedMilliseconds - _lastAddressCheckMs > 3000) RefreshAddresses(force: false);
        UpdateRows();
    }

    private void UpdateRows()
    {
        _toggle.Text = _running ? "Stop server" : "Start server";
        _toggle.Kind = _running ? ButtonKind.Secondary : ButtonKind.Primary;
        _toggle.Invalidate();

        if (_running)
        {
            _serverRow.State = RowState.Good;
            _serverRow.Value = "Listening  ·  Wi-Fi UDP 26760  ·  USB TCP 26761";
        }
        else
        {
            _serverRow.State = RowState.Idle;
            _serverRow.Value = "Stopped";
        }

        if (!_running) { _driverRow.State = RowState.Idle; _driverRow.Value = "Not running"; }
        else if (_driverReady) { _driverRow.State = RowState.Good; _driverRow.Value = "Xbox 360 pad ready"; }
        else { _driverRow.State = RowState.Caution; _driverRow.Value = "ViGEmBus driver not found"; }

        var status = _host?.Status;
        if (!_running || status is null)
        {
            _phoneRow.State = RowState.Idle; _phoneRow.Value = "Not listening";
            _inputRow.State = RowState.Idle; _inputRow.Value = "None";
            _tray.Text = "ZeroPad: stopped";
            return;
        }

        var now = _clock.ElapsedMilliseconds;
        if (now - _lastSampleMs >= 1000)
        {
            _rate = (status.Value.Accepted - _lastAccepted) * 1000 / Math.Max(1, now - _lastSampleMs);
            _lastAccepted = status.Value.Accepted;
            _lastSampleMs = now;
        }

        if (status.Value.PhoneActive)
        {
            _phoneRow.State = RowState.Good; _phoneRow.Value = "Connected";
            _inputRow.State = RowState.Good; _inputRow.Value = _rate + " updates per second";
            _tray.Text = "ZeroPad: phone connected";
        }
        else
        {
            _phoneRow.State = RowState.Idle;
            _phoneRow.Value = status.Value.Accepted == 0 ? "Waiting for the first connection" : "Waiting for a phone";
            _inputRow.State = RowState.Idle; _inputRow.Value = "None";
            _tray.Text = "ZeroPad: waiting for a phone";
        }
    }

    private void RefreshAddresses(bool force)
    {
        _lastAddressCheckMs = _clock.ElapsedMilliseconds;
        var all = LocalAddresses();
        var primary = all.FirstOrDefault(IsPrivate) ?? all.FirstOrDefault() ?? "";
        var others = all.Where(a => a != primary).Take(3).ToList();

        if (primary != _primaryAddress || force)
        {
            if (_primaryAddress != "" && primary != _primaryAddress) Log("Network address changed to " + (primary == "" ? "none" : primary) + ".", LogLevel.Info);
            _primaryAddress = primary;
        }
        _address.Text = primary == "" ? "No network" : primary;
        _otherAddresses.Text = others.Count == 0 ? " " : "Also: " + string.Join(", ", others);
    }

    private static bool IsPrivate(string a) =>
        a.StartsWith("192.168.", StringComparison.Ordinal) || a.StartsWith("10.", StringComparison.Ordinal) || IsPrivate172(a);

    private static bool IsPrivate172(string a)
    {
        if (!a.StartsWith("172.", StringComparison.Ordinal)) return false;
        var parts = a.Split('.');
        return parts.Length > 1 && int.TryParse(parts[1], out var second) && second is >= 16 and <= 31;
    }

    private static List<string> LocalAddresses()
    {
        var list = new List<string>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            foreach (var ua in nic.GetIPProperties().UnicastAddresses)
            {
                var text = ua.Address.ToString();
                if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address) && !text.StartsWith("169.254.", StringComparison.Ordinal))
                    list.Add(text);
            }
        }
        return list;
    }

    // ---------- helpers ----------

    private void Enqueue(string line) => _pending.Enqueue((line, Classify(line)));

    private static LogLevel Classify(string line) =>
        line.Contains("Rejected", StringComparison.Ordinal) || line.Contains("failed", StringComparison.OrdinalIgnoreCase) || line.Contains("error", StringComparison.OrdinalIgnoreCase)
            ? LogLevel.Warning : LogLevel.Info;

    private void Log(string text, LogLevel level) => _log.Add(text, level);

    private void CopyText(string value, string what)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        try { Clipboard.SetText(value); Log("Copied the " + what + ".", LogLevel.Info); }
        catch (System.Runtime.InteropServices.ExternalException) { Log("The clipboard is busy; try again.", LogLevel.Warning); }
    }
}

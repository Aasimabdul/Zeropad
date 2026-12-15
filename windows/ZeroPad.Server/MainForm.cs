using System.Drawing;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Win32;
using QRCoder;

namespace ZeroPad.Server;

internal sealed class MainForm : Form
{
    private static readonly Color Back = Color.FromArgb(10, 14, 23);
    private static readonly Color Panel = Color.FromArgb(19, 26, 40);
    private static readonly Color Cyan = Color.FromArgb(54, 211, 230);
    private static readonly Color TextColor = Color.FromArgb(235, 242, 250);
    private readonly Label _status = new();
    private readonly Label _driver = new();
    private readonly TextBox _ip = new();
    private readonly TextBox _pin = new();
    private readonly TextBox _log = new();
    private readonly Button _toggle = new();
    private readonly System.Windows.Forms.Timer _timer = new();
    private ZeroPadServer? _server;
    private ControllerHost? _host;
    private IPadSink? _pad;
    private string _pairingPin = "";
    private bool _running;
    private bool _allowExit;
    private readonly bool _startHidden;
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _autoStartItem;

    public MainForm(bool startHidden = false)
    {
        Text = "ZeroPad";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(900, 690);
        Size = new Size(900, 690);
        BackColor = Back;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 10);
        _startHidden = startHidden;
        BuildLayout();
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("Open ZeroPad", null, (_, _) => RestoreFromTray());
        trayMenu.Items.Add("Start / stop server", null, (_, _) => { if (_running) StopServer(); else StartServer(); });
        _autoStartItem = new ToolStripMenuItem("Start with Windows", null, (_, _) => SetAutoStart(!_autoStartItem.Checked)) { CheckOnClick = false, Checked = IsAutoStartEnabled() };
        trayMenu.Items.Add(_autoStartItem);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Exit ZeroPad", null, (_, _) => ConfirmExit());
        _tray = new NotifyIcon { Text = "ZeroPad — gamepad server", Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application, ContextMenuStrip = trayMenu, Visible = true };
        _tray.DoubleClick += (_, _) => RestoreFromTray();
        FormClosing += HandleFormClosing;
        Shown += (_, _) => { StartServer(); if (_startHidden) Hide(); };
        _timer.Interval = 1000;
        _timer.Tick += (_, _) => RefreshAddresses();
        _timer.Start();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 5, BackColor = Back };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 155));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 145));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = Back };
        var title = new Label { Text = "ZeroPad", Font = new Font("Segoe UI Semibold", 26, FontStyle.Bold), ForeColor = Cyan, AutoSize = true, Location = new Point(0, 0) };
        var subtitle = new Label { Text = "YOUR PHONE. YOUR GAMEPAD.", ForeColor = Color.Silver, AutoSize = true, Location = new Point(3, 47), Font = new Font("Segoe UI", 9) };
        header.Controls.Add(title); header.Controls.Add(subtitle); root.Controls.Add(header, 0, 0);

        var pairing = Card(root, 1, "PAIR YOUR PHONE");
        AddField(pairing, "PC address", _ip, 16, 43, 290);
        AddField(pairing, "6-digit pairing PIN", _pin, 330, 43, 220);
        _ip.ReadOnly = true; _pin.ReadOnly = true;
        StyleInput(_ip); StyleInput(_pin);
        var copyIp = MakeButton("Copy IP", 570, 43, 100, 36);
        copyIp.Click += (_, _) => Copy(_ip.Text);
        var pairQr = MakeButton("Pair QR", 680, 43, 100, 36);
        pairQr.Click += (_, _) => ShowPairingQr();
        pairing.Controls.Add(copyIp); pairing.Controls.Add(pairQr);
        var hint = new Label { Text = "Enter these in the ZeroPad Android app. Keep both devices on the same private Wi-Fi.", ForeColor = Color.Silver, AutoSize = true, Location = new Point(16, 100) };
        pairing.Controls.Add(hint);

        var health = Card(root, 2, "CONNECTION & CONTROLLER");
        _status.Text = "Starting local server…";
        _status.Location = new Point(16, 44); _status.AutoSize = true; _status.ForeColor = Cyan;
        _driver.Text = "Checking virtual controller driver…";
        _driver.Location = new Point(16, 78); _driver.AutoSize = true; _driver.ForeColor = TextColor;
        health.Controls.Add(_status); health.Controls.Add(_driver);
        var refresh = MakeButton("Refresh", 680, 42, 100, 36);
        refresh.Click += (_, _) => RefreshAddresses();
        health.Controls.Add(refresh);

        var logCard = Card(root, 3, "ACTIVITY");
        _log.Dock = DockStyle.Fill; _log.Multiline = true; _log.ReadOnly = true; _log.ScrollBars = ScrollBars.Vertical;
        _log.BorderStyle = BorderStyle.None; _log.BackColor = Panel; _log.ForeColor = Color.Gainsboro;
        _log.Font = new Font("Consolas", 9); _log.Margin = new Padding(14);
        logCard.Controls.Add(_log);

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = Back };
        _toggle.Text = "Stop server"; _toggle.Size = new Size(150, 38); _toggle.Location = new Point(0, 5);
        StyleButton(_toggle, true);
        _toggle.Click += (_, _) => { if (_running) StopServer(); else StartServer(); };
        footer.Controls.Add(_toggle);
        var safety = new Label { Text = "Private network only · Do not port-forward UDP 26760", ForeColor = Color.Silver, AutoSize = true, Location = new Point(170, 15) };
        footer.Controls.Add(safety); root.Controls.Add(footer, 0, 4);
    }

    private Panel Card(TableLayoutPanel root, int row, string heading)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = Panel, Padding = new Padding(14), Margin = new Padding(0, 0, 0, 12) };
        var title = new Label { Text = heading, Font = new Font("Segoe UI Semibold", 9, FontStyle.Bold), ForeColor = Cyan, AutoSize = true, Location = new Point(16, 12) };
        card.Controls.Add(title); root.Controls.Add(card, 0, row); return card;
    }

    private void AddField(Control parent, string label, TextBox box, int x, int y, int width)
    {
        parent.Controls.Add(new Label { Text = label, ForeColor = Color.Silver, AutoSize = true, Location = new Point(x, y) });
        box.Location = new Point(x, y + 23); box.Size = new Size(width, 34); parent.Controls.Add(box);
    }

    private Button MakeButton(string text, int x, int y, int width, int height)
    {
        var button = new Button { Text = text, Location = new Point(x, y), Size = new Size(width, height), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
        StyleButton(button, false); return button;
    }

    private static void StyleButton(Button b, bool primary)
    {
        b.BackColor = primary ? Cyan : Color.FromArgb(32, 44, 62);
        b.ForeColor = primary ? Back : TextColor;
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.BorderColor = Cyan;
        b.Font = new Font("Segoe UI Semibold", 9, FontStyle.Bold);
    }

    private static void StyleInput(TextBox box)
    {
        box.BackColor = Color.FromArgb(9, 13, 21); box.ForeColor = TextColor;
        box.BorderStyle = BorderStyle.FixedSingle; box.Font = new Font("Consolas", 12, FontStyle.Bold);
    }

    private void Copy(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        Clipboard.SetText(value);
        Append("Copied value to clipboard.");
    }

    private void ShowPairingQr()
    {
        if (!_running || _pairingPin.Length != 6 || !IPAddress.TryParse(_ip.Text, out _))
        {
            MessageBox.Show(this, "Start the server and connect the PC to a private Wi-Fi network first.", "ZeroPad pairing", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var payload = $"zeropad://pair?host={Uri.EscapeDataString(_ip.Text)}&pin={Uri.EscapeDataString(_pairingPin)}";
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        using var qr = new QRCode(data);
        using var bitmap = qr.GetGraphic(7);
        var image = new Bitmap(bitmap);

        using var dialog = new Form
        {
            Text = "Pair ZeroPad Remote",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(330, 390),
            BackColor = Back,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 10)
        };
        var heading = new Label
        {
            Text = "Scan with ZeroPad Remote",
            ForeColor = Cyan,
            Font = new Font("Segoe UI Semibold", 13, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Top,
            Height = 42
        };
        var picture = new PictureBox
        {
            Image = image,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.White,
            Size = new Size(250, 250),
            Location = new Point(40, 48)
        };
        var hint = new Label
        {
            Text = "Keep both devices on the same private Wi-Fi. Treat this QR like your pairing PIN.",
            ForeColor = Color.Silver,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(18, 310),
            Size = new Size(294, 58)
        };
        dialog.Controls.Add(heading);
        dialog.Controls.Add(picture);
        dialog.Controls.Add(hint);
        dialog.FormClosed += (_, _) => image.Dispose();
        dialog.ShowDialog(this);
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void ConfirmExit()
    {
        var choice = MessageBox.Show(this,
            "Exit ZeroPad and stop the gamepad server? The phone will disconnect.",
            "Exit ZeroPad", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (choice != DialogResult.Yes) return;
        _allowExit = true;
        Close();
    }

    private void HandleFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            _tray.ShowBalloonTip(1800, "ZeroPad is still running", "The gamepad server remains available in the system tray.", ToolTipIcon.Info);
            return;
        }
        StopServer();
        _tray.Visible = false;
        _tray.Dispose();
    }

    private static bool IsAutoStartEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false);
        return string.Equals(key?.GetValue("ZeroPad") as string, $"\"{Application.ExecutablePath}\" --background", StringComparison.OrdinalIgnoreCase);
    }

    private void SetAutoStart(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)
                ?? Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (key is null) throw new InvalidOperationException("Could not access the Windows startup registry key.");
            if (enabled) key.SetValue("ZeroPad", $"\"{Application.ExecutablePath}\" --background");
            else key.DeleteValue("ZeroPad", false);
            _autoStartItem.Checked = enabled;
            Append(enabled ? "Windows auto-start enabled." : "Windows auto-start disabled.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not change the Windows startup setting. " + ex.Message, "ZeroPad", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void StartServer()
    {
        if (_running) return;
        try
        {
            _pairingPin = PairingKey.LoadOrCreatePin();
            _pin.Text = _pairingPin;
            RefreshAddresses();
            try
            {
                _pad = new VirtualController();
                _driver.Text = "Virtual Xbox 360 controller: READY";
                _driver.ForeColor = Cyan;
            }
            catch (Exception ex)
            {
                _pad = null;
                _driver.Text = "Virtual controller unavailable — install ViGEmBus";
                _driver.ForeColor = Color.Orange;
                Append("Driver unavailable: " + ex.GetType().Name + ". Games will not detect a controller until a supported driver is installed.");
            }
            _host = new ControllerHost(PairingKey.LoadOrCreate(), _pad, log: Append);
            _server = new ZeroPadServer(_host, log: Append);
            _server.Start();
            _running = true;
            _status.Text = "Server running · Wi-Fi UDP 26760 · USB TCP 26761";
            _toggle.Text = "Stop server";
            Append("ZeroPad companion started.");
            Append("Only accept connections from devices you trust on your private network.");
        }
        catch (Exception ex)
        {
            Append("Could not start: " + ex.Message);
            _status.Text = "Server failed to start";
            _toggle.Text = "Start server";
        }
    }

    private void StopServer()
    {
        _server?.Dispose(); _server = null;
        if (_host is not null) _host = null;
        _pad = null;
        _running = false;
        if (!IsDisposed) { _status.Text = "Server stopped"; _toggle.Text = "Start server"; }
    }

    private void RefreshAddresses()
    {
        if (IsDisposed) return;
        var addresses = LocalAddresses();
        var current = _ip.Text;
        var preferred = addresses.FirstOrDefault(IsPrivateIpv4);
        _ip.Text = preferred ?? addresses.FirstOrDefault() ?? "(no network found)";
        if (current != _ip.Text && _running) Append("Network address refreshed.");
    }

    private static bool IsPrivateIpv4(string value)
    {
        if (!IPAddress.TryParse(value, out var address) || address.AddressFamily != AddressFamily.InterNetwork)
            return false;

        var bytes = address.GetAddressBytes();
        return bytes[0] == 10
            || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
            || (bytes[0] == 192 && bytes[1] == 168);
    }

    private static List<string> LocalAddresses()
    {
        var list = new List<string>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address) && !ua.Address.ToString().StartsWith("169.254."))
                    list.Add(ua.Address.ToString());
        }
        return list;
    }

    private void Append(string line)
    {
        if (InvokeRequired) { BeginInvoke(new Action(() => Append(line))); return; }
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}{Environment.NewLine}");
    }
}

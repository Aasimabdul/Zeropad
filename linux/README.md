# Linux receiver

A single `zeropad` program. Run it in a terminal for a full-screen view (PIN, address, status, activity), or with `--plain` for log lines under systemd. It creates a virtual **Microsoft X-Box 360 pad** through `/dev/uinput`, with the same button and axis codes as the kernel's `xpad` driver, so Steam, SDL and most games treat it as a normal Xbox controller.

## Install

From the unpacked release archive:

```bash
./install.sh
```

It copies `zeropad` to `~/.local/bin`, installs a user systemd unit (not started), and, after asking, installs a udev rule so your desktop user can open `/dev/uinput`, and loads the `uinput` module at boot. Log out and in once if `zeropad` still reports no permission.

## Use

```bash
zeropad                         # full-screen view; keys: n new PIN, s start/stop, q quit
zeropad --plain                 # log lines only
systemctl --user enable --now zeropad
zeropad --pin                   # print the PIN
zeropad --new-pin               # replace the PIN
```

Type the PC address and PIN into the phone app. The PIN is stored in `~/.local/share/ZeroPad/pairing.pin` (or `$XDG_DATA_HOME/ZeroPad`) with owner-only permissions.

Check the pad with `evtest` or `jstest-gtk`: choose "Microsoft X-Box 360 pad (ZeroPad)".

## Firewall

Wi-Fi uses UDP 26760. With ufw: `sudo ufw allow from 192.168.0.0/16 to any port 26760 proto udp` (adjust to your network). USB mode uses `adb reverse tcp:26761 tcp:26761` and a loopback-only listener, so it needs no firewall rule. Keep to private networks; packets are authenticated but not encrypted.

## Limits

64-bit Linux only (x86-64, arm64). No graphical window yet. Not yet verified with real games or on a wide range of distributions. Without `/dev/uinput` access the receiver still runs and checks input, and the *Virtual pad* line explains what is missing.

## Build

```bash
dotnet test linux/ZeroPad.Linux.sln --configuration Release
dotnet publish linux/ZeroPad.Linux/ZeroPad.Linux.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true
```

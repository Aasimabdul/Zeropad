# ZeroPad receiver

**ZeroPad** turns an Android phone into an Xbox 360 style game controller for a PC. This repository is the **PC side**: the receiver for Windows and Linux. The phone app lives in its own repository, [zeropad-remote](https://github.com/Aasimabdul/zeropad-remote).

> **Status: early release.** The protocol, authentication and controller mapping are covered by automated tests. The Windows window and the Linux virtual pad have **not** yet been tried on real hardware with real games; please report what you see. QR pairing, an installer and hardware certification are not done.

## Download

Get the Windows zip and the Linux archives from [Releases](../../releases).

| | |
|---|---|
| **Windows** | Install the [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases) driver once, run `ZeroPad.exe`, then type the PC address and six-digit PIN it shows into the phone app. Check with `joy.cpl`. |
| **Linux** | Unpack the archive, run `./install.sh` once (sets up the `/dev/uinput` permission), then run `zeropad`. See [linux/README.md](linux/README.md). |

## Layout

- `core/` shared receiver logic: protocol, authentication, controller state, UDP/TCP listeners (`ZeroPad.Core`) and its tests
- `windows/` Windows receiver: desktop window, tray icon, ViGEm virtual Xbox 360 pad
- `linux/` Linux receiver: full-screen terminal view, `uinput` virtual Xbox 360 pad, udev rule, systemd unit
- `protocol/` the wire protocol and `test-vectors.json`, which both repositories test against
- `docs/` architecture, reference research, driver evaluation, hardware test plan

## How the two repositories fit together

The phone app and the receivers only share the wire protocol. `protocol/README.md` in this repository is the source of truth; `zeropad-remote` keeps a copy of it and of `test-vectors.json`. A change to the protocol is made here first, the version number is raised for breaking changes, and the copy in `zeropad-remote` is updated to match. Both sides run their tests against the same vectors.

## Build

Windows needs the .NET 8 SDK:

```powershell
dotnet build windows/ZeroPad.Windows.sln --configuration Release
dotnet test windows/ZeroPad.Windows.sln --configuration Release
dotnet run --project windows/ZeroPad.Server
```

Linux needs the .NET 8 SDK:

```bash
dotnet test linux/ZeroPad.Linux.sln --configuration Release
dotnet run --project linux/ZeroPad.Linux
```

The shared core and its tests build anywhere: `dotnet test core/ZeroPad.Core.sln`.

## Security

Both receivers listen on UDP 26760 (Wi-Fi) and on loopback TCP 26761 (USB through `adb reverse`). A six-digit PIN is expanded with SHA-256 and every packet carries an HMAC-SHA256, with timestamp, session and sequence checks. Packets are authenticated but **not encrypted**. Use a trusted private network and never forward port 26760 to the internet.

## Known limitations

- Hardware behaviour on real Windows 10/11 and Linux desktops is unverified. A green CI build is compile and test evidence only.
- Windows depends on the retired ViGEmBus driver; see [docs/driver-evaluation.md](docs/driver-evaluation.md).
- Linux supports 64-bit systems (x86-64, arm64) and needs access to `/dev/uinput`.
- The Linux receiver has a terminal view, not a graphical window.
- USB mode needs ADB and developer options; it is not native USB HID.

See [docs/test-plan.md](docs/test-plan.md) for the checks needed before claiming hardware support.

## License

GPL-3.0. Third-party dependencies keep their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and [CONTRIBUTING.md](CONTRIBUTING.md).

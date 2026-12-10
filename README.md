# ZeroPad

**ZeroPad** is the Windows server/companion for the [ZeroPad Remote Android gamepad](https://github.com/Aasimabdul/Zeropad-remote). The server is C#/.NET 8 and exposes an authenticated private-LAN protocol that drives an Xbox 360/XInput-compatible virtual controller.

> **Status: v0.2.0 release build in progress.** The Windows companion includes a pairing dashboard, authenticated Wi-Fi/USB transport, a system-tray mode, optional Windows login auto-start, and an x64 installer. Automated protocol tests use a recording pad in place of the real driver. Physical phone/game and hardware certification still require manual verification.

## Download

Download the Windows installer or portable companion from [ZeroPad Releases](../../releases). Install the Android controller separately from [ZeroPad Remote Releases](https://github.com/Aasimabdul/Zeropad-remote/releases). Install the [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases) driver if needed, launch ZeroPad, and enter the displayed PC address and six-digit PIN in ZeroPad Remote.

## Project layout

- `android/` — legacy Kotlin + Jetpack Compose client source; current Android distribution is maintained in [ZeroPad Remote](https://github.com/Aasimabdul/Zeropad-remote)
- `windows/` — .NET 8 Windows companion and optional virtual controller backend
- `windows/ZeroPad.Server.Tests/` — protocol and authentication tests
- `protocol/` — versioned controller state and authenticated message envelope
- `docs/` — architecture, reference research, and driver evaluation
- `.github/workflows/` — Android and Windows CI

## Current prototype features

- Press-and-release D-pad and ABXY/shoulder controls
- Drag-based analog sticks and input diagnostics
- Wi-Fi: authenticated UDP snapshots on port 26760
- USB cable: ADB reverse TCP path on loopback port 26761 (requires USB debugging and platform-tools)
- Six-digit pairing PIN expanded with SHA-256; HMAC-SHA256 authentication, timestamp/session/sequence checks, authenticated acknowledgements
- Windows validation of controller fields and input timeout reset
- Network round-trip-time display (not total touch-to-game latency)
- Optional Xbox 360 virtual-controller adapter through ViGEmClient
- Automated Android compile and Windows build/protocol-test workflows
- System-tray background mode and optional Windows login auto-start
- Inno Setup x64 installer, built and uploaded by the release workflow

## Build

Android requires JDK 17 and Android SDK platform 35. From the repository root:

```bash
gradle -p android assembleDebug
```

Windows requires the .NET 8 SDK:

```powershell
dotnet build windows/ZeroPad.sln --configuration Release
dotnet test windows/ZeroPad.sln --configuration Release
dotnet run --project windows/ZeroPad.Server
```

The Windows companion shows a six-digit pairing PIN in its desktop window. Enter the Windows PC's private-LAN IP and PIN in Android. Keep the PIN private and use a trusted network only. The protocol authenticates packets but does not encrypt them; do not expose UDP port 26760 to the public internet.

For USB, enable USB debugging and run `adb reverse tcp:26761 tcp:26761` on Windows after connecting the phone. Select USB in the Android connection panel.

## Virtual controller driver

The optional backend requires a separate ViGEmBus driver installation. ViGEmBus is retired/archived; ZeroPad does not bundle its installer. Review [driver evaluation](docs/driver-evaluation.md) and [reference research](docs/reference-research.md). If the driver is unavailable, authenticated packets can be diagnosed but games will not see a virtual controller.

## Known limitations

- USB requires ADB and developer options; it is not native USB HID and needs physical-device verification.
- Trigger controls are currently on/off, not analog pressure.
- No end-to-end latency benchmark or 4 GB PC performance results have been measured.
- Wi-Fi/USB/driver behavior has not been certified on physical Windows 10/11 systems.
- A green CI build is compilation/test evidence only; it is not hardware certification.

## Verification

See [the hardware acceptance and latency test plan](docs/test-plan.md) for the required Windows 10/11, USB/Wi-Fi, reconnect, and performance checks. Hardware tests are not claimed as complete.

## License and contribution

The repository uses GPL-3.0. Third-party dependencies retain their own licenses. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and [CONTRIBUTING.md](CONTRIBUTING.md).

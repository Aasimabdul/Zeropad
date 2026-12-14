# ZeroPad

**Turn your Android phone into a wireless PC gamepad.** ZeroPad is the **Windows receiver/server**: it listens for controller input from ZeroPad Remote and can pass that input to supported PC games through an Xbox 360/XInput-compatible virtual controller.

> **Two apps, one setup:** install **ZeroPad on your Windows PC** and **ZeroPad Remote on your Android phone**. They are companion apps—not two versions of the same app.

## Get the right app

| Where | App | Download |
|---|---|---|
| Windows PC | **ZeroPad** — receives phone input and connects it to games | [Download Windows installer or portable ZIP](https://github.com/Aasimabdul/Zeropad/releases/latest) |
| Android phone | **ZeroPad Remote** — on-screen gamepad with sticks and buttons | [Download Android APK](https://github.com/Aasimabdul/Zeropad-remote/releases/latest) |

## Quick start
1. Install and open [ZeroPad on Windows](https://github.com/Aasimabdul/Zeropad/releases/latest).
2. If a game needs a virtual controller and it is not detected, review the separate [ViGEmBus driver notes](docs/driver-evaluation.md). The driver is not bundled.
3. Install and open [ZeroPad Remote on Android](https://github.com/Aasimabdul/Zeropad-remote/releases/latest).
4. Keep both devices on the same trusted private Wi-Fi. Enter the PC address and six-digit PIN shown by ZeroPad into ZeroPad Remote, then open the controller.
5. Use the on-screen sticks, D-pad and buttons to send input to the PC.

**Prefer USB?** Connect the phone with USB, enable Android USB debugging, install Android platform-tools on Windows, run `adb reverse tcp:26761 tcp:26761`, then select USB in ZeroPad Remote.

## What each app does
- **ZeroPad (this repository):** Windows receiver, pairing PIN, authenticated input handling, connection diagnostics, system-tray background mode and optional start-with-Windows.
- **ZeroPad Remote:** Android landscape touch controller with dual analog sticks, D-pad, ABXY, shoulder/trigger buttons, Start and Select. Its source and APK releases live in the [ZeroPad Remote repository](https://github.com/Aasimabdul/Zeropad-remote).

## Features and current limits
- Private-LAN Wi-Fi transport using authenticated UDP snapshots on port 26760.
- USB cable transport using ADB reverse over loopback port 26761; this is not native USB HID.
- Six-digit pairing PIN, SHA-256 key derivation, HMAC-SHA256 authentication, timestamp/session/sequence checks and authenticated acknowledgements.
- Windows validation of controller fields and input-timeout reset.
- Optional Xbox 360 virtual-controller backend through ViGEmClient.
- Automated Android compile, Windows build and protocol tests; release workflow builds a Windows x64 installer and portable ZIP.
- Trigger controls are currently on/off, not analog pressure. The Windows receiver can display a pairing QR code, but Android QR scanning is not confirmed in the current Remote app; use manual IP/PIN entry.

## Downloads and project status
- [Latest ZeroPad Windows release](https://github.com/Aasimabdul/Zeropad/releases/latest)
- [Latest ZeroPad Remote Android release](https://github.com/Aasimabdul/Zeropad-remote/releases/latest)
- [Android companion source](https://github.com/Aasimabdul/Zeropad-remote)

Automated tests are useful build/protocol evidence, but **real-phone, real-game and Windows hardware compatibility testing is not yet certified across devices**. USB requires Developer Options and ADB. Network packets are authenticated but **not encrypted**: use a trusted private network and never expose UDP port 26760 to the public internet. ViGEmBus is retired/archived and is not bundled; see [driver evaluation](docs/driver-evaluation.md).

## Build
Windows requires the .NET 8 SDK:
```powershell
dotnet build windows/ZeroPad.sln --configuration Release
dotnet test windows/ZeroPad.sln --configuration Release
dotnet run --project windows/ZeroPad.Server
```
Android source previously kept in this repository is legacy; the current Android app is maintained in [ZeroPad Remote](https://github.com/Aasimabdul/Zeropad-remote). See [the hardware acceptance and latency test plan](docs/test-plan.md) for manual verification steps.

## License
GPL-3.0. Third-party dependencies retain their own licenses. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and [CONTRIBUTING.md](CONTRIBUTING.md).

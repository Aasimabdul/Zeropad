# ZeroPad architecture

## Components

- **Phone app (separate repository, zeropad-remote):** Kotlin + Jetpack Compose; captures touch input, manages connection settings, and sends normalized controller snapshots.
- **Wi-Fi transport:** authenticated UDP snapshots on port 26760.
- **USB transport:** newline-framed TCP to Windows loopback port 26761 through ADB reverse; requires USB debugging and platform-tools.
- **Protocol:** versioned, bounded controller-state payloads. Both endpoints validate protocol version, sequence, ranges, message size, HMAC, timestamp, and session.
- **Core (`core/`):** .NET library shared by both receivers; manages the pairing PIN, validates messages, detects stale input, resets state on timeout, runs the UDP and loopback TCP listeners, and exposes a status snapshot.
- **Windows receiver (`windows/`):** desktop window and tray icon on top of the core; virtual-device backend is an adapter around ViGEmClient. It requires a separately installed ViGEmBus driver, which is retired; see [driver evaluation](driver-evaluation.md).
- **Linux receiver (`linux/`):** terminal view on top of the core; virtual-device backend is a `/dev/uinput` Xbox 360 pad using the kernel xpad button and axis codes.

## Data flow

Android touch controls -> normalized snapshot -> HMAC-authenticated UDP (Wi-Fi) or line-framed TCP (ADB reverse USB) -> receiver envelope/state validation -> XInput mapping -> virtual-device backend (ViGEm on Windows, uinput on Linux).

## Reliability and security requirements

- Send complete snapshots about 60 times per second while a control changes, and 10 times per second while idle (the PC releases the pad after 1 s of silence).
- Include a random session ID, timestamp, sequence, protocol version, and HMAC.
- Verify HMAC in constant time and reject stale timestamps, sequences, malformed data, and out-of-range controls.
- Clear all held buttons and reset axes/triggers after one second without valid input.
- Only one controller session is active at a time.
- The pairing PIN is stored per user (Local AppData on Windows, `~/.local/share/ZeroPad` on Linux) and typed manually into the phone app. Traffic is authenticated but not encrypted; use a trusted private LAN only.
- Never expose UDP port 26760 through router forwarding or to public networks.
- RTT is measured from authenticated request/ack; it is not the same as end-to-end touch-to-game latency.

## USB limitations

USB mode relies on ADB reverse rather than a native USB HID device. Enable USB debugging, install Android platform-tools on Windows, connect the phone, then run `adb reverse tcp:26761 tcp:26761`. ADB availability, Android device authorization, and real-cable behavior still require testing.

## Current scope

Wi-Fi and ADB-reverse transport paths, HMAC validation, virtual-device adapters for Windows and Linux, a Windows desktop UI with tray icon, a Linux terminal UI, and protocol tests are implemented. QR pairing, analog-pressure triggers, an installer, a Linux graphical window, and hardware certification remain outstanding.

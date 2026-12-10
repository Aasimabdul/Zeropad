# Contributing to ZeroPad

Keep changes focused, lightweight, and testable. Preserve separation between the shared core, the Windows and Linux receivers, and the protocol. The Android app lives in the zeropad-remote repository; protocol changes start here.

Do not commit pairing secrets, private keys, personal network addresses, or sensitive logs. Do not claim support unless implemented and tested on the relevant hardware and OS.

Validation:
- Core and Linux: `dotnet test linux/ZeroPad.Linux.sln` with a supported .NET SDK.
- Windows: `dotnet test windows/ZeroPad.Windows.sln` on Windows.
- Protocol: test malformed messages, out-of-range values, disconnects, and compatibility.
- Hardware claims require actual hardware evidence; CI compilation alone is not hardware validation.

Pull requests should state purpose, implementation details, tests actually run, limitations, and user-visible changes.
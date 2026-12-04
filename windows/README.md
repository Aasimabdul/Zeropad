# Windows companion

ZeroPad is a native Windows desktop GUI (no terminal window required), targeting .NET 8 for Windows. It shows the PC's private-LAN address, a six-digit pairing PIN, server status, controller-driver status, and activity log. Use **Copy IP** and **Copy PIN** to transfer connection details to the Android app.

## Install / run

Download the latest `zeropad-windows-x64` artifact from the [Windows CI workflow](https://github.com/Aasimabdul/Zeropad/actions/workflows/windows.yml). Extract the artifact and run `ZeroPad.exe`. It is a portable self-contained app; no separate .NET runtime is needed. The artifact is a CI build, not a signed installer.

The pairing PIN is stored at `%LOCALAPPDATA%\ZeroPad\pairing.pin`. The Windows and Android versions must both support six-digit PIN pairing. The PIN is converted to the 32-byte protocol secret using SHA-256 on both sides.

## Network safety

Keep ZeroPad on a trusted **Private** network. Do not forward UDP 26760 through your router or expose it to the internet. A six-digit PIN is convenient but has far less entropy than the previous random key, so this mode is intended for a trusted local network only; it is not a replacement for an authenticated internet pairing flow. Packets are authenticated but not encrypted.

Allow UDP port 26760 only on Windows Private networks if the firewall prompts. Wi-Fi uses UDP 26760; USB uses ADB-reverse TCP 26761.

## USB mode

Enable USB debugging on Android, connect the cable, authorize the computer, and run this once in PowerShell or Command Prompt:

```powershell
adb reverse tcp:26761 tcp:26761
```

Select USB in the Android app. The USB path is TCP forwarded by ADB to a loopback-only listener; it is not native USB HID.

## Virtual controller driver

The optional Xbox 360 backend uses the managed `Nefarius.ViGEm.Client` package and requires a separate ViGEmBus driver installation. ZeroPad does not bundle the driver installer. If the driver is unavailable, the app still accepts authenticated input for diagnostics, but games will not see a virtual controller. The GUI reports this state.

## Build and test

```powershell
dotnet build windows/ZeroPad.sln --configuration Release
dotnet test windows/ZeroPad.sln --configuration Release
dotnet publish windows/ZeroPad.Server/ZeroPad.Server.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --output artifacts/ZeroPad-Windows-x64
```

Wi-Fi/USB transport and game detection still need validation on physical devices and supported Windows installations.

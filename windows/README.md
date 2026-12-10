# Windows receiver

A native Windows desktop app (.NET 8, no terminal window). The left panel shows the pairing PIN and the PC address; the right panel shows server, virtual controller, phone and input status, plus an activity log. Click the PIN to copy it. Closing the window keeps the receiver running in the notification area; use **Quit** in the tray menu to exit.

## Run

Download `ZeroPad-<version>-windows-x64.zip` from Releases, unzip, and run `ZeroPad.exe`. It is a portable self-contained build; no separate .NET runtime is needed. It is not code-signed, so SmartScreen may warn. Only one copy can run at a time because the ports are fixed.

The PIN is stored in `%LOCALAPPDATA%\ZeroPad\pairing.pin`. **New PIN** in the window replaces it; phones paired with the old PIN must enter the new one.

## Network safety

Keep ZeroPad on a trusted **Private** network and never forward UDP 26760. Packets are authenticated, not encrypted. Allow UDP 26760 on Private networks only if the firewall asks.

## USB mode

Enable USB debugging on the phone, connect the cable, authorise the computer, then run once:

```powershell
adb reverse tcp:26761 tcp:26761
```

Choose USB in the phone app. This is TCP forwarded by ADB to a loopback-only listener, not native USB HID.

## Virtual controller driver

The Xbox 360 pad comes from the separately installed ViGEmBus driver through `Nefarius.ViGEm.Client`. ZeroPad does not bundle the installer. Without the driver the app still accepts and checks input, and the *Virtual controller* row says so.

## Build

```powershell
dotnet build windows/ZeroPad.Windows.sln --configuration Release
dotnet test windows/ZeroPad.Windows.sln --configuration Release
dotnet publish windows/ZeroPad.Server/ZeroPad.Server.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --output artifacts/ZeroPad-Windows-x64
```

Windows 10/11 behaviour, DPI scaling at 125-200 percent, and game detection still need checking on physical machines.

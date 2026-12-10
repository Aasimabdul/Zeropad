using System.Runtime.InteropServices;
using System.Text;
using ZeroPad.Server;

namespace ZeroPad.Linux;

/// <summary>
/// A virtual Xbox 360 pad made through /dev/uinput. Games, Steam and SDL see it like a real controller.
/// Supports 64-bit Linux (x86-64 and arm64).
/// </summary>
internal sealed class UInputPad : IPadSink
{
    private const string DevicePath = "/dev/uinput";
    private const string DeviceName = "Microsoft X-Box 360 pad (ZeroPad)";

    // ioctl numbers from <linux/uinput.h>, written out so no header is needed.
    private const ulong UiDevCreate = 0x5501;
    private const ulong UiDevDestroy = 0x5502;
    private const ulong UiDevSetup = 0x405c5503;
    private const ulong UiAbsSetup = 0x401c5504;
    private const ulong UiSetEvBit = 0x40045564;
    private const ulong UiSetKeyBit = 0x40045565;
    private const ulong UiSetAbsBit = 0x40045567;

    private const int ORdWr = 2, ONonBlock = 0x800;

    [DllImport("libc", SetLastError = true)] private static extern int open([MarshalAs(UnmanagedType.LPStr)] string path, int flags);
    [DllImport("libc", SetLastError = true)] private static extern int close(int fd);
    [DllImport("libc", SetLastError = true, EntryPoint = "ioctl")] private static extern int ioctl_int(int fd, ulong request, int arg);
    [DllImport("libc", SetLastError = true, EntryPoint = "ioctl")] private static extern int ioctl_buf(int fd, ulong request, byte[] arg);
    [DllImport("libc", SetLastError = true, EntryPoint = "ioctl")] private static extern int ioctl_none(int fd, ulong request);
    [DllImport("libc", SetLastError = true)] private static extern nint write(int fd, byte[] buffer, nuint count);

    private readonly object _gate = new();
    private readonly EvdevMap _map = new();
    private int _fd = -1;

    private UInputPad() { }

    /// <summary>Opens /dev/uinput and creates the pad. Returns null and a human reason when that is not possible.</summary>
    public static UInputPad? TryCreate(out string reason)
    {
        reason = "";
        if (!OperatingSystem.IsLinux()) { reason = "uinput only exists on Linux."; return null; }
        if (RuntimeInformation.ProcessArchitecture is not (Architecture.X64 or Architecture.Arm64))
        { reason = "Virtual controller needs 64-bit Linux (x86-64 or arm64)."; return null; }
        if (!File.Exists(DevicePath))
        { reason = "/dev/uinput is missing. Run: sudo modprobe uinput"; return null; }

        var pad = new UInputPad();
        try
        {
            pad.Create();
            return pad;
        }
        catch (Exception ex)
        {
            pad.Dispose();
            reason = ex is UnauthorizedAccessException
                ? "No permission for /dev/uinput. Install the udev rule from linux/packaging and log in again."
                : ex.Message;
            return null;
        }
    }

    private void Create()
    {
        _fd = open(DevicePath, ORdWr | ONonBlock);
        if (_fd < 0)
        {
            var errno = Marshal.GetLastWin32Error();
            if (errno is 13 or 1) throw new UnauthorizedAccessException();
            throw new IOException("Could not open /dev/uinput (errno " + errno + ").");
        }

        Check(ioctl_int(_fd, UiSetEvBit, EvdevMap.EvKey), "UI_SET_EVBIT key");
        Check(ioctl_int(_fd, UiSetEvBit, EvdevMap.EvAbs), "UI_SET_EVBIT abs");
        foreach (var (code, _) in EvdevMap.Buttons) Check(ioctl_int(_fd, UiSetKeyBit, code), "UI_SET_KEYBIT");
        foreach (var axis in EvdevMap.Axes)
        {
            Check(ioctl_int(_fd, UiSetAbsBit, axis.Code), "UI_SET_ABSBIT");
            Check(ioctl_buf(_fd, UiAbsSetup, AbsSetup(axis.Code, axis.Min, axis.Max, axis.Fuzz, axis.Flat)), "UI_ABS_SETUP");
        }
        Check(ioctl_buf(_fd, UiDevSetup, DeviceSetup()), "UI_DEV_SETUP");
        Check(ioctl_none(_fd, UiDevCreate), "UI_DEV_CREATE");
    }

    // struct uinput_setup: input_id (4 x u16), name[80], ff_effects_max (u32) = 92 bytes.
    private static byte[] DeviceSetup()
    {
        var b = new byte[92];
        BitConverter.GetBytes((ushort)0x03).CopyTo(b, 0);   // BUS_USB
        BitConverter.GetBytes((ushort)0x045e).CopyTo(b, 2); // Microsoft
        BitConverter.GetBytes((ushort)0x028e).CopyTo(b, 4); // Xbox 360 controller
        BitConverter.GetBytes((ushort)0x0110).CopyTo(b, 6);
        var name = Encoding.ASCII.GetBytes(DeviceName);
        Array.Copy(name, 0, b, 8, Math.Min(name.Length, 79));
        return b;
    }

    // struct uinput_abs_setup: u16 code, 2 bytes padding, input_absinfo (6 x s32) = 28 bytes.
    private static byte[] AbsSetup(ushort code, int min, int max, int fuzz, int flat)
    {
        var b = new byte[28];
        BitConverter.GetBytes(code).CopyTo(b, 0);
        BitConverter.GetBytes(min).CopyTo(b, 8);
        BitConverter.GetBytes(max).CopyTo(b, 12);
        BitConverter.GetBytes(fuzz).CopyTo(b, 16);
        BitConverter.GetBytes(flat).CopyTo(b, 20);
        return b;
    }

    private static void Check(int result, string what)
    {
        if (result < 0) throw new IOException(what + " failed (errno " + Marshal.GetLastWin32Error() + ").");
    }

    public void Apply(XInputReport report)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_fd < 0, this);
            var events = _map.Diff(report);
            if (events.Count == 0) return;

            // struct input_event: timeval (two native longs), u16 type, u16 code, s32 value. The kernel stamps the time.
            var size = nint.Size * 2 + 8;
            var buffer = new byte[events.Count * size];
            for (var i = 0; i < events.Count; i++)
            {
                var at = i * size + nint.Size * 2;
                BitConverter.GetBytes(events[i].Type).CopyTo(buffer, at);
                BitConverter.GetBytes(events[i].Code).CopyTo(buffer, at + 2);
                BitConverter.GetBytes(events[i].Value).CopyTo(buffer, at + 4);
            }
            if (write(_fd, buffer, (nuint)buffer.Length) < 0)
                throw new IOException("Writing to uinput failed (errno " + Marshal.GetLastWin32Error() + ").");
        }
    }

    public void Reset() => Apply(default);

    public void Dispose()
    {
        lock (_gate)
        {
            if (_fd < 0) return;
            try { Apply(default); } catch { /* going away anyway */ }
            ioctl_none(_fd, UiDevDestroy);
            close(_fd);
            _fd = -1;
        }
    }
}

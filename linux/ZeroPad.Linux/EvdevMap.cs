using ZeroPad.Server;

namespace ZeroPad.Linux;

/// <summary>One kernel input event: type, code, value.</summary>
internal readonly record struct EvdevEvent(ushort Type, ushort Code, int Value);

/// <summary>
/// Turns Xbox 360 style reports into the evdev events a Linux gamepad driver would emit, using the same
/// button and axis codes as the kernel's xpad driver so games and SDL treat it as a normal Xbox 360 pad.
/// Pure logic with no file access, so it can be tested anywhere.
/// </summary>
internal sealed class EvdevMap
{
    public const ushort EvSyn = 0, EvKey = 1, EvAbs = 3;
    public const ushort AbsX = 0x00, AbsY = 0x01, AbsZ = 0x02, AbsRx = 0x03, AbsRy = 0x04, AbsRz = 0x05, AbsHat0X = 0x10, AbsHat0Y = 0x11;
    public const ushort BtnA = 0x130, BtnB = 0x131, BtnX = 0x133, BtnY = 0x134, BtnTl = 0x136, BtnTr = 0x137;
    public const ushort BtnSelect = 0x13a, BtnStart = 0x13b, BtnMode = 0x13c, BtnThumbL = 0x13d, BtnThumbR = 0x13e;

    public static readonly (ushort Code, ushort Mask)[] Buttons =
    {
        (BtnA, XInputMap.A), (BtnB, XInputMap.B), (BtnX, XInputMap.X), (BtnY, XInputMap.Y),
        (BtnTl, XInputMap.LeftShoulder), (BtnTr, XInputMap.RightShoulder),
        (BtnSelect, XInputMap.Back), (BtnStart, XInputMap.Start),
        (BtnThumbL, XInputMap.LeftThumb), (BtnThumbR, XInputMap.RightThumb),
    };

    /// <summary>Axes the device must declare: code, minimum, maximum, fuzz, flat. Values follow the xpad driver.</summary>
    public static readonly (ushort Code, int Min, int Max, int Fuzz, int Flat)[] Axes =
    {
        (AbsX, -32768, 32767, 16, 128), (AbsY, -32768, 32767, 16, 128),
        (AbsRx, -32768, 32767, 16, 128), (AbsRy, -32768, 32767, 16, 128),
        (AbsZ, 0, 255, 0, 0), (AbsRz, 0, 255, 0, 0),
        (AbsHat0X, -1, 1, 0, 0), (AbsHat0Y, -1, 1, 0, 0),
    };

    private ushort _buttons;
    private readonly Dictionary<ushort, int> _axes = new();

    public EvdevMap()
    {
        foreach (var axis in Axes) _axes[axis.Code] = 0;
    }

    /// <summary>Events needed to move from the last reported state to this one. Empty when nothing changed.</summary>
    public List<EvdevEvent> Diff(XInputReport r)
    {
        var events = new List<EvdevEvent>(12);

        foreach (var (code, mask) in Buttons)
        {
            var was = (_buttons & mask) != 0;
            var now = (r.Buttons & mask) != 0;
            if (was != now) events.Add(new EvdevEvent(EvKey, code, now ? 1 : 0));
        }
        _buttons = r.Buttons;

        // XInput has Y up positive; evdev has Y down positive, so the vertical stick axes flip.
        Axis(events, AbsX, r.LeftX);
        Axis(events, AbsY, -r.LeftY);
        Axis(events, AbsRx, r.RightX);
        Axis(events, AbsRy, -r.RightY);
        Axis(events, AbsZ, r.LeftTrigger);
        Axis(events, AbsRz, r.RightTrigger);
        Axis(events, AbsHat0X, Bit(r.Buttons, XInputMap.DPadRight) - Bit(r.Buttons, XInputMap.DPadLeft));
        Axis(events, AbsHat0Y, Bit(r.Buttons, XInputMap.DPadDown) - Bit(r.Buttons, XInputMap.DPadUp));

        if (events.Count > 0) events.Add(new EvdevEvent(EvSyn, 0, 0));
        return events;
    }

    private void Axis(List<EvdevEvent> events, ushort code, int value)
    {
        if (_axes[code] == value) return;
        _axes[code] = value;
        events.Add(new EvdevEvent(EvAbs, code, value));
    }

    private static int Bit(ushort buttons, ushort mask) => (buttons & mask) != 0 ? 1 : 0;
}

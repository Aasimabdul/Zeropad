using System.Drawing;

namespace ZeroPad.Server;

/// <summary>Colours and fonts in one place so the window reads as a single design.</summary>
internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(22, 22, 24);
    public static readonly Color Surface = Color.FromArgb(30, 30, 33);
    public static readonly Color Raised = Color.FromArgb(42, 42, 47);
    public static readonly Color RaisedHover = Color.FromArgb(52, 52, 58);
    public static readonly Color Line = Color.FromArgb(46, 46, 51);

    public static readonly Color Text = Color.FromArgb(233, 231, 226);
    public static readonly Color TextDim = Color.FromArgb(154, 151, 143);
    public static readonly Color TextFaint = Color.FromArgb(112, 110, 104);

    public static readonly Color Accent = Color.FromArgb(239, 125, 70);
    public static readonly Color AccentHover = Color.FromArgb(244, 144, 96);
    public static readonly Color AccentPressed = Color.FromArgb(214, 108, 56);
    public static readonly Color OnAccent = Color.FromArgb(30, 18, 10);

    public static readonly Color Good = Color.FromArgb(103, 178, 111);
    public static readonly Color Caution = Color.FromArgb(217, 164, 65);
    public static readonly Color Bad = Color.FromArgb(217, 83, 79);

    private static readonly string[] MonoCandidates = { "Cascadia Mono", "Consolas", "Courier New" };

    public static string MonoFamily { get; } = PickInstalled(MonoCandidates);

    public static Font Body(float size = 9.5f, FontStyle style = FontStyle.Regular) => new("Segoe UI", size, style);
    public static Font Semibold(float size = 9.5f) => new("Segoe UI Semibold", size, FontStyle.Regular);
    public static Font Mono(float size = 10f, FontStyle style = FontStyle.Regular) => new(MonoFamily, size, style);

    private static string PickInstalled(string[] names)
    {
        var installed = new HashSet<string>(System.Drawing.FontFamily.Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
            if (installed.Contains(name)) return name;
        return names[^1];
    }
}

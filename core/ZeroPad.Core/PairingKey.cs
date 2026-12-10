using System.Security.Cryptography;
using System.Text;

namespace ZeroPad.Server;

/// <summary>
/// Stores a six-digit local pairing PIN and derives the 32-byte protocol secret from it.
/// PINs are intended only for trusted private LANs; they are not internet-grade credentials.
/// </summary>
public static class PairingKey
{
    /// <summary>
    /// Windows: %LOCALAPPDATA%\ZeroPad. Linux: $XDG_DATA_HOME/ZeroPad or ~/.local/share/ZeroPad.
    /// Built by hand on Linux because .NET returns an empty string for a folder that does not exist yet,
    /// which would silently put the PIN file in whatever directory the program was started from.
    /// </summary>
    public static string DefaultPath()
    {
        string root;
        if (OperatingSystem.IsWindows())
        {
            root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        }
        else
        {
            var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            if (!string.IsNullOrEmpty(xdg) && Path.IsPathRooted(xdg)) root = xdg;
            else
            {
                var home = Environment.GetEnvironmentVariable("HOME");
                if (string.IsNullOrEmpty(home)) home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify);
                root = Path.Combine(home, ".local", "share");
            }
        }
        if (string.IsNullOrEmpty(root)) throw new InvalidOperationException("Could not find a per-user data folder for the pairing PIN.");
        return Path.Combine(root, "ZeroPad", "pairing.pin");
    }

    public static string LoadOrCreatePin(string? path = null)
    {
        path ??= DefaultPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
        {
            var existing = File.ReadAllText(path).Trim();
            if (existing.Length == 6 && existing.All(char.IsAsciiDigit)) return existing;
        }

        return CreateNewPin(path);
    }

    /// <summary>Replaces the saved PIN with a fresh random one. Phones paired with the old PIN stop working.</summary>
    public static string CreateNewPin(string? path = null)
    {
        path ??= DefaultPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var pin = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        File.WriteAllText(path, pin);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return pin;
    }

    public static byte[] LoadOrCreate(string? path = null) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(LoadOrCreatePin(path)));
}

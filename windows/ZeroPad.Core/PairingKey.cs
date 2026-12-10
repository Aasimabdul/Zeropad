using System.Security.Cryptography;
using System.Text;

namespace ZeroPad.Server;

/// <summary>
/// Stores a six-digit local pairing PIN and derives the 32-byte protocol secret from it.
/// PINs are intended only for trusted private LANs; they are not internet-grade credentials.
/// </summary>
public static class PairingKey
{
    public static string DefaultPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZeroPad", "pairing.pin");

    public static string LoadOrCreatePin(string? path = null)
    {
        path ??= DefaultPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
        {
            var existing = File.ReadAllText(path).Trim();
            if (existing.Length == 6 && existing.All(char.IsAsciiDigit)) return existing;
        }

        var pin = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        File.WriteAllText(path, pin);
        return pin;
    }

    public static byte[] LoadOrCreate(string? path = null) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(LoadOrCreatePin(path)));
}

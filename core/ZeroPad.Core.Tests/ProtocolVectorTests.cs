using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace ZeroPad.Server.Tests;

/// <summary>
/// Checks the receiver against protocol/test-vectors.json. The phone app repository carries the same file
/// and checks its own signing against it, so the two sides cannot drift apart unnoticed.
/// </summary>
public sealed class ProtocolVectorTests
{
    private static JsonElement Load()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "protocol", "test-vectors.json");
            if (File.Exists(candidate)) return JsonDocument.Parse(File.ReadAllText(candidate)).RootElement.Clone();
        }
        throw new FileNotFoundException("protocol/test-vectors.json was not found above " + AppContext.BaseDirectory);
    }

    private static byte[] Key(JsonElement doc) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(doc.GetProperty("pin").GetString()!));

    private static DateTimeOffset Now(JsonElement doc) =>
        DateTimeOffset.FromUnixTimeMilliseconds(doc.GetProperty("nowUnixMs").GetInt64());

    [Fact]
    public void PinExpandsToTheDocumentedKey()
    {
        var doc = Load();
        Assert.Equal(doc.GetProperty("keyHex").GetString(), Convert.ToHexString(Key(doc)).ToLowerInvariant());
    }

    [Fact]
    public void AcceptsEveryValidVector()
    {
        var doc = Load();
        foreach (var vector in doc.GetProperty("valid").EnumerateArray())
        {
            var bytes = Encoding.UTF8.GetBytes(vector.GetProperty("envelope").GetRawText());
            var packet = AuthenticatedPacket.Parse(bytes, Key(doc), Now(doc));
            var expected = vector.GetProperty("expectedState");
            Assert.Equal(expected.GetProperty("sequence").GetInt64(), packet.State.Sequence);
            var buttons = expected.GetProperty("buttons").EnumerateArray().Select(b => b.GetString()!).ToHashSet();
            Assert.True(buttons.SetEquals(packet.State.Buttons));
        }
    }

    [Fact]
    public void RejectsEveryInvalidVectorForTheDocumentedReason()
    {
        var doc = Load();
        foreach (var vector in doc.GetProperty("invalid").EnumerateArray())
        {
            var bytes = Encoding.UTF8.GetBytes(vector.GetProperty("envelope").GetRawText());
            var ex = Assert.Throws<FormatException>(() => AuthenticatedPacket.Parse(bytes, Key(doc), Now(doc)));
            Assert.Contains(vector.GetProperty("reason").GetString()!, ex.Message);
        }
    }
}

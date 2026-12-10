using Xunit;

namespace ZeroPad.Server.Tests;

public sealed class PairingKeyTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "zeropad-test-" + Guid.NewGuid().ToString("N"));
    private string PinFile => Path.Combine(_folder, "nested", "pairing.pin");

    public void Dispose()
    {
        try { Directory.Delete(_folder, true); } catch { }
    }

    [Fact]
    public void CreatesAndThenKeepsASixDigitPin()
    {
        var first = PairingKey.LoadOrCreatePin(PinFile);
        Assert.Equal(6, first.Length);
        Assert.All(first, c => Assert.True(char.IsAsciiDigit(c)));
        Assert.Equal(first, PairingKey.LoadOrCreatePin(PinFile));
    }

    [Fact]
    public void NewPinReplacesTheStoredOne()
    {
        PairingKey.LoadOrCreatePin(PinFile);
        var replaced = PairingKey.CreateNewPin(PinFile);
        Assert.Equal(replaced, PairingKey.LoadOrCreatePin(PinFile));
    }

    [Fact]
    public void BrokenPinFileIsReplaced()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PinFile)!);
        File.WriteAllText(PinFile, "12ab");
        var pin = PairingKey.LoadOrCreatePin(PinFile);
        Assert.Equal(6, pin.Length);
    }

    [Fact]
    public void DefaultPathNeverDependsOnTheWorkingDirectory() =>
        Assert.True(Path.IsPathRooted(PairingKey.DefaultPath()));

    [Fact]
    public void HostStatusCountsAcceptedPackets()
    {
        var clock = new FakeClock();
        var host = new ControllerHost(FakePhone.TestKey, new RecordingSink(), clock.Read);
        var phone = new FakePhone { SentAt = () => clock.Now.ToUnixTimeMilliseconds() };
        Assert.False(host.Status.PhoneActive);
        host.Process(phone.Packet(sequence: 1));
        host.Process(phone.Packet(sequence: 2));
        Assert.True(host.Status.PhoneActive);
        Assert.Equal(2, host.Status.Accepted);
    }
}

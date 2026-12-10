using ZeroPad.Server;
using Xunit;

namespace ZeroPad.Linux.Tests;

public class EvdevMapTests
{
    private static ControllerState State(string[] buttons, float lx = 0, float ly = 0, float rx = 0, float ry = 0, float lt = 0, float rt = 0) =>
        new(1, new HashSet<string>(buttons), lx, ly, rx, ry, lt, rt);

    private static bool Has(List<EvdevEvent> events, ushort type, ushort code, int value) =>
        events.Any(e => e.Type == type && e.Code == code && e.Value == value);

    [Fact]
    public void NeutralReportProducesNothing() =>
        Assert.Empty(new EvdevMap().Diff(default));

    [Fact]
    public void ButtonsUseTheXpadCodes()
    {
        var events = new EvdevMap().Diff(XInputMap.From(State(new[] { "A", "LB" })));
        Assert.True(Has(events, EvdevMap.EvKey, EvdevMap.BtnA, 1));
        Assert.True(Has(events, EvdevMap.EvKey, EvdevMap.BtnTl, 1));
    }

    [Fact]
    public void DPadBecomesHatAxes()
    {
        var events = new EvdevMap().Diff(XInputMap.From(State(new[] { "UP", "RIGHT" })));
        Assert.True(Has(events, EvdevMap.EvAbs, EvdevMap.AbsHat0Y, -1));
        Assert.True(Has(events, EvdevMap.EvAbs, EvdevMap.AbsHat0X, 1));
    }

    [Fact]
    public void StickUpIsNegativeBecauseEvdevYPointsDown()
    {
        var events = new EvdevMap().Diff(XInputMap.From(State(Array.Empty<string>(), ly: 1f)));
        Assert.True(Has(events, EvdevMap.EvAbs, EvdevMap.AbsY, -32767));
    }

    [Fact]
    public void TriggersAreZeroTo255()
    {
        var events = new EvdevMap().Diff(XInputMap.From(State(Array.Empty<string>(), lt: 1f)));
        Assert.True(Has(events, EvdevMap.EvAbs, EvdevMap.AbsZ, 255));
    }

    [Fact]
    public void RepeatedStateEmitsNothingAndEndsWithSyn()
    {
        var map = new EvdevMap();
        var report = XInputMap.From(State(new[] { "B" }, lx: 0.5f));
        var first = map.Diff(report);
        Assert.Equal(new EvdevEvent(EvdevMap.EvSyn, 0, 0), first[^1]);
        Assert.Empty(map.Diff(report));
    }

    [Fact]
    public void ResetReleasesEverything()
    {
        var map = new EvdevMap();
        map.Diff(XInputMap.From(State(new[] { "A", "DOWN" }, lx: 1f)));
        var released = map.Diff(default);
        Assert.True(Has(released, EvdevMap.EvKey, EvdevMap.BtnA, 0));
        Assert.True(Has(released, EvdevMap.EvAbs, EvdevMap.AbsHat0Y, 0));
        Assert.True(Has(released, EvdevMap.EvAbs, EvdevMap.AbsX, 0));
    }
}

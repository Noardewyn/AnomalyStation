using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>DV1434: the plumbing machines' input and output sides, read from tg's connection overlays, and whether a duct meets each.</summary>
public class PlumbingMarksTests
{
    private const byte N = 1, S = 2, E = 4, W = 8;
    private const uint Red = 0xFF0000FF, Blue = 0x0000FFFF;

    private sealed class Tables : IAppearanceSource
    {
        private readonly List<AppearanceEntry> _entries = new();
        private readonly List<string> _strings = new();

        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry)
        {
            entry = reference.Index >= 1 && reference.Index <= _entries.Count ? _entries[(int)reference.Index - 1] : null;
            return entry != null;
        }

        public string ResolveString(TableRef reference) => reference.Index >= 1 && reference.Index <= _strings.Count ? _strings[(int)reference.Index - 1] : null;

        public string ResolveResource(TableRef reference) => ResolveString(reference);

        private TableRef Text(string text)
        {
            _strings.Add(text);
            return new TableRef((uint)_strings.Count, true);
        }

        public TableRef Look(string icon, string state, uint rgba = 0xFFFFFFFF, short pixelX = 0, params TableRef[] overlays)
        {
            var e = new AppearanceEntry { Icon = Text(icon), IconState = Text(state), Rgba = rgba, PixelX = pixelX };
            e.Overlays.AddRange(overlays);
            _entries.Add(e);
            return new TableRef((uint)_entries.Count, true);
        }

        public TableRef Stub(string state, uint rgba) => Look(PlumbingMarks.ConnectsIcon, state, rgba);

        public TableRef Duct(string state, short pixelX = 0, uint rgba = PlumbingMarks.OmniRgba) => Look("icons/obj/pipes_n_cables/hydrochem/fluid_ducts.dmi", state, rgba, pixelX);
    }

    [Fact]
    public void TheSidesTurnWithTheMachineAsTgsOnParentDirChange()
    {
        Assert.Equal(S, PlumbingMarks.Turned(S, S));
        Assert.Equal(N, PlumbingMarks.Turned(S, N));
        Assert.Equal(E, PlumbingMarks.Turned(S, E)); // turn(SOUTH, 90)
        Assert.Equal(W, PlumbingMarks.Turned(S, W)); // turn(SOUTH, -90)
        Assert.Equal(N, PlumbingMarks.Turned(E, E)); // turn(EAST, 90)
    }

    [Fact]
    public void TheStubStatesNameTheSideAndTheLayer()
    {
        Assert.True(PlumbingMarks.TryParse("north-4", out byte side, out int layer));
        Assert.Equal((N, 4), (side, layer));
        Assert.False(PlumbingMarks.TryParse("edge-extension", out _, out _));
        Assert.Equal((-10, 0, 10), (PlumbingMarks.OffsetPixels(1), PlumbingMarks.OffsetPixels(4), PlumbingMarks.OffsetPixels(16)));
    }

    [Fact]
    public void ATraysInputIsJoinedOnlyByADuctOnItsLayerThatReachesBack()
    {
        var t = new Tables();
        // a tray facing east: tg's south input turns east
        TableRef tray = t.Look("icons/obj/service/hydroponics/equipment.dmi", "hydrotray3", overlays: t.Stub("south-4", Red));
        var things = new List<PlumbingMarks.Thing>
        {
            new(5, 5, 1, E, tray),
            new(6, 5, 1, S, t.Duct("nduct_w", rgba: 0x00FF00FF)), // the default layer's green duct beside it, drawn toward the tray
        };
        PlumbingMark mark = Assert.Single(PlumbingMarks.Of(t, things));
        Assert.Equal((5, 5, E, 4, true, true), (mark.X, mark.Y, mark.Side, mark.Layer, mark.Input, mark.Joined));
        Assert.Equal(0x00FF00FFu, mark.DuctRgba); // the half duct under the tray takes the duct's colour

        // the same duct on the first layer, or one not drawn toward the tray, leaves the side free
        things[1] = new(6, 5, 1, S, t.Duct("nduct_w", pixelX: -10));
        Assert.False(Assert.Single(PlumbingMarks.Of(t, things)).Joined);
        things[1] = new(6, 5, 1, S, t.Duct("nduct_n_s"));
        Assert.False(Assert.Single(PlumbingMarks.Of(t, things)).Joined);
    }

    [Fact]
    public void ASupplyFacingADemandJoinsWithoutADuct()
    {
        var t = new Tables();
        TableRef tank = t.Look("icons/obj/medical/chemical_tanks.dmi", "water_stationary", overlays: t.Stub("south-4", Blue)); // facing north: supplies north
        TableRef tray = t.Look("icons/obj/service/hydroponics/equipment.dmi", "hydrotray3", overlays: t.Stub("south-4", Red)); // facing south: demands south
        var marks = PlumbingMarks.Of(t, new List<PlumbingMarks.Thing> { new(5, 4, 1, N, tank), new(5, 5, 1, S, tray) });
        Assert.Equal(2, marks.Count);
        // each gets half a duct in tg's omni grey, so the two read as piped together
        Assert.Contains(marks, m => !m.Input && m.Side == N && m.DuctRgba == PlumbingMarks.OmniRgba);
        Assert.Contains(marks, m => m.Input && m.Side == S && m.DuctRgba == PlumbingMarks.OmniRgba);
    }

    [Fact]
    public void ThePlumbingToolsAreKnownByTheirPictures()
    {
        Assert.True(PlumbingMarks.IsTool("icons/obj/tools.dmi", "plumberer2"));
        Assert.True(PlumbingMarks.IsTool("icons/obj/tools.dmi", "plumberer_service"));
        Assert.True(PlumbingMarks.IsTool("icons/obj/pipes_n_cables/hydrochem/fluid_ducts.dmi", "ducts"));
        Assert.True(PlumbingMarks.IsTool("icons/obj/watercloset.dmi", "plunger_layer"));
        Assert.False(PlumbingMarks.IsTool("icons/obj/tools.dmi", "wrench"));
    }
}

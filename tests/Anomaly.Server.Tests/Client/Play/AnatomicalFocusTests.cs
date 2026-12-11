using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md section 20 (package 6a): the anatomical focus's logic, engine-free. The fill colour of each pixel of a zone (and the hovered zone's
/// stronger fill and its cyan outline), the centre of each zone for its tag, the tag's side and spacing, which mob is the whole body, the reach, and the
/// key that holds the focus in each preset.
/// </summary>
public class AnatomicalFocusTests
{
    private const byte SrcR = 100, SrcG = 100, SrcB = 100;
    private static readonly (byte R, byte G, byte B, byte A) Cyan = (0x38, 0xD9, 0xF5, 255);

    // The colour the fill of a channel should land on: source + (colour - source) * opacity, to the nearest whole number.
    private static void AssertBlend(byte source, byte colour, double opacity, byte actual, string what)
    {
        double expected = source + (colour - source) * opacity;
        Assert.True(Math.Abs(actual - expected) <= 0.5 + 1e-6, $"{what}: {actual}, expected {expected:0.###}");
    }

    private static Raster Grey(int width, int height, byte alpha = 255)
    {
        var picture = new Raster(width, height);
        for (int i = 0; i < width * height; i++)
        {
            picture.Pixels[i * 4] = SrcR;
            picture.Pixels[i * 4 + 1] = SrcG;
            picture.Pixels[i * 4 + 2] = SrcB;
            picture.Pixels[i * 4 + 3] = alpha;
        }
        return picture;
    }

    private static AimZone[] Zones(int width, int height) => new AimZone[width * height];

    private static void Paint(AimZone[] zones, int width, int x0, int x1, int y0, int y1, AimZone zone)
    {
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                zones[y * width + x] = zone;
    }

    private static (byte R, byte G, byte B, byte A) At(Raster picture, int x, int y)
    {
        int at = (y * picture.Width + x) * 4;
        return (picture.Pixels[at], picture.Pixels[at + 1], picture.Pixels[at + 2], picture.Pixels[at + 3]);
    }

    private static (byte R, byte G, byte B) Rgb(FocusColour c) => (c.R, c.G, c.B);

    [Fact]
    public void EveryZoneHasItsSection20ColourAndNoneHasNone()
    {
        var expected = new Dictionary<AimZone, (byte R, byte G, byte B)>
        {
            [AimZone.Head] = (0xFF, 0xE1, 0x56),
            [AimZone.Eyes] = (0xC7, 0x7D, 0xFF),
            [AimZone.Mouth] = (0xFF, 0x8F, 0xAB),
            [AimZone.Chest] = (0x38, 0xD9, 0xF5),
            [AimZone.Groin] = (0x8F, 0xD6, 0x94),
            [AimZone.LeftArm] = (0xFF, 0xA6, 0x2B),
            [AimZone.RightArm] = (0xFF, 0xA6, 0x2B),
            [AimZone.LeftLeg] = (0x7A, 0xA2, 0xFF),
            [AimZone.RightLeg] = (0x7A, 0xA2, 0xFF),
        };
        foreach ((AimZone zone, (byte r, byte g, byte b)) in expected)
        {
            Assert.True(AnatomicalFocus.TryColourOf(zone, out FocusColour colour), zone.ToString());
            Assert.Equal((r, g, b), Rgb(colour));
        }
        Assert.False(AnatomicalFocus.TryColourOf(AimZone.None, out _));
        Assert.Equal(((byte)0x38, (byte)0xD9, (byte)0xF5), Rgb(AnatomicalFocus.Outline));
    }

    [Fact]
    public void EachZonesPixelsTakeItsColourAtThirtyEightPercentAndTheRestKeepTheirs()
    {
        Raster picture = Grey(5, 5);
        AimZone[] zones = Zones(5, 5);
        Paint(zones, 5, 1, 3, 1, 3, AimZone.Head); // a 3 by 3 head, its centre is inside
        zones[0] = AimZone.LeftLeg; // one leg pixel in the corner, outside the head
        Raster painted = AnatomicalFocus.Tint(picture, zones, AimZone.None);
        for (int y = 1; y <= 3; y++)
            for (int x = 1; x <= 3; x++)
            {
                (byte r, byte g, byte b, byte a) = At(painted, x, y);
                AssertBlend(SrcR, 0xFF, 0.38, r, $"R at {x},{y}");
                AssertBlend(SrcG, 0xE1, 0.38, g, $"G at {x},{y}");
                AssertBlend(SrcB, 0x56, 0.38, b, $"B at {x},{y}");
                Assert.Equal(255, a);
            }
        // the leg pixel: its own colour at the same share
        (byte lr, byte lg, byte lb, _) = At(painted, 0, 0);
        AssertBlend(SrcR, 0x7A, 0.38, lr, "leg R");
        AssertBlend(SrcG, 0xA2, 0.38, lg, "leg G");
        AssertBlend(SrcB, 0xFF, 0.38, lb, "leg B");
        // a pixel no body part covers is untouched
        Assert.Equal((SrcR, SrcG, SrcB, (byte)255), At(painted, 4, 4));
        // and the source picture is not changed
        Assert.Equal((SrcR, SrcG, SrcB, (byte)255), At(picture, 2, 2));
    }

    [Fact]
    public void TheHoveredZoneIsFilledStrongerAndOutlinedOnItsBorderOnly()
    {
        Raster picture = Grey(5, 5);
        AimZone[] zones = Zones(5, 5);
        Paint(zones, 5, 1, 3, 1, 3, AimZone.Head);
        Paint(zones, 5, 0, 0, 0, 4, AimZone.Chest); // a neighbouring zone along the left edge
        Raster painted = AnatomicalFocus.Tint(picture, zones, AimZone.Head);
        // the centre of the head: no neighbour of another zone, so the 62 % fill
        (byte r, byte g, byte b, _) = At(painted, 2, 2);
        AssertBlend(SrcR, 0xFF, 0.62, r, "centre R");
        AssertBlend(SrcG, 0xE1, 0.62, g, "centre G");
        AssertBlend(SrcB, 0x56, 0.62, b, "centre B");
        // the ring of the head's pixels touches another zone or the outside: outlined in cyan
        foreach ((int x, int y) in new[] { (1, 1), (2, 1), (3, 1), (1, 2), (3, 2), (1, 3), (2, 3), (3, 3) })
            Assert.Equal(Cyan, At(painted, x, y));
        // the other zone is filled at its own 38 %, its border not outlined
        (byte cr, byte cg, byte cb, _) = At(painted, 0, 2);
        AssertBlend(SrcR, 0x38, 0.38, cr, "chest R");
        AssertBlend(SrcG, 0xD9, 0.38, cg, "chest G");
        AssertBlend(SrcB, 0xF5, 0.38, cb, "chest B");
        // an unhovered zone's border is filled, not outlined
        Raster other = AnatomicalFocus.Tint(picture, zones, AimZone.Chest);
        Assert.NotEqual(Cyan, At(other, 1, 1));
        (byte hr, _, _, _) = At(other, 2, 2);
        AssertBlend(SrcR, 0xFF, 0.38, hr, "unhovered head centre");
    }

    [Fact]
    public void AZoneAtTheEdgeOfThePictureIsOutlinedThere()
    {
        Raster picture = Grey(3, 3);
        AimZone[] zones = Zones(3, 3);
        Paint(zones, 3, 0, 2, 0, 2, AimZone.Head);
        Raster painted = AnatomicalFocus.Tint(picture, zones, AimZone.Head);
        // the picture's edge is the outside: every pixel of this whole zone is on the border
        Assert.Equal(Cyan, At(painted, 0, 0));
        Assert.Equal(Cyan, At(painted, 2, 2));
    }

    [Fact]
    public void ClearPixelsAndPicturesOfNoBodyPartKeepTheirBytes()
    {
        // pixel 0: a head, opaque, filled; pixel 1: a head but clear (alpha 0), kept as it is; pixel 2: a head see-through (alpha 128), filled and
        // keeping its alpha; pixel 3: no body part, kept as it is
        Raster picture = Grey(4, 1);
        picture.Pixels[7] = 0;
        picture.Pixels[11] = 128;
        AimZone[] zones = { AimZone.Head, AimZone.Head, AimZone.Head, AimZone.None };
        Raster painted = AnatomicalFocus.Tint(picture, zones, AimZone.None);
        AssertBlend(SrcR, 0xFF, 0.38, painted.Pixels[0], "opaque head R");
        Assert.Equal(new byte[] { SrcR, SrcG, SrcB, 0 }, painted.Pixels[4..8]);
        AssertBlend(SrcR, 0xFF, 0.38, painted.Pixels[8], "see-through head R");
        Assert.Equal(128, painted.Pixels[11]);
        Assert.Equal((SrcR, SrcG, SrcB, (byte)255), At(painted, 3, 0));
    }

    [Fact]
    public void TintRefusesZonesOfAnotherSize()
    {
        Assert.Throws<ArgumentException>(() => AnatomicalFocus.Tint(Grey(2, 2), new AimZone[3], AimZone.None));
    }

    [Fact]
    public void EachZonesTagLineEndsOnTheZonesCentreOrOnItsNearestPixel()
    {
        AimZone[] zones = Zones(4, 4);
        Paint(zones, 4, 0, 2, 0, 2, AimZone.Head); // a 3 by 3 block: its centre is (1.5, 1.5)
        // an L of chest: its centre (1.1, 1.1) lies on no chest pixel, so the tag ends on the nearest one
        zones[3 * 4 + 0] = AimZone.Chest;
        zones[3 * 4 + 1] = AimZone.Chest;
        zones[3 * 4 + 2] = AimZone.Chest;
        zones[2 * 4 + 3] = AimZone.Chest;
        zones[3 * 4 + 3] = AimZone.Chest;
        var anchors = AnatomicalFocus.Anchors(zones, 4, 4);
        Assert.Equal((1.5, 1.5), anchors[AimZone.Head]);
        (double x, double y) = anchors[AimZone.Chest];
        Assert.Equal(AimZone.Chest, zones[(int)y * 4 + (int)x]);
        Assert.False(anchors.ContainsKey(AimZone.Groin), "a zone with no pixel has no tag");
    }

    [Theory]
    [InlineData(AimZone.Head, 16.0, TagSide.Right)]
    [InlineData(AimZone.Eyes, 16.0, TagSide.Right)]
    [InlineData(AimZone.Chest, 16.0, TagSide.Right)]
    [InlineData(AimZone.Mouth, 16.0, TagSide.Left)]
    [InlineData(AimZone.Groin, 16.0, TagSide.Left)]
    [InlineData(AimZone.LeftArm, 6.0, TagSide.Left)]
    [InlineData(AimZone.RightArm, 26.0, TagSide.Right)]
    [InlineData(AimZone.Mouth, 15.5, TagSide.Left)] // within a pixel of the middle: a middle zone
    [InlineData(AimZone.Mouth, 14.9, TagSide.Left)] // beyond it: left of the middle
    [InlineData(AimZone.Head, 17.4, TagSide.Right)]
    public void TagsGoToTheSideOfTheirZoneAndTheMiddleZonesSplitLeftForMouthAndGroin(AimZone zone, double x, TagSide side)
        => Assert.Equal(side, AnatomicalFocus.SideOf(zone, x, 16));

    [Fact]
    public void TagsOfOneSideAreAtLeastThirtyPixelsApartTopToBottomByHeight()
    {
        // a head high up wants the top, the chest and the groin want places that overlap
        var tags = new List<(double Height, double Wanted)> { (10, 100), (30, 100), (20, 104) };
        double[] tops = AnatomicalFocus.Stack(tags);
        Assert.Equal(100, tops[1]); // the highest (30) is first and stays where it wants
        Assert.Equal(130, tops[2]); // the next (20) is pushed to 30 below it
        Assert.Equal(160, tops[0]); // the lowest (10) to 30 below that
        double[] sorted = tops.OrderBy(t => t).ToArray();
        for (int i = 1; i < sorted.Length; i++)
            Assert.True(sorted[i] - sorted[i - 1] >= AnatomicalFocus.TagSpacing);
    }

    [Fact]
    public void TagsThatAlreadyKeepTheirSpacingStayWhereTheyWant()
    {
        // the higher part (height 2) wants the higher place (smaller y), 50 px down from the top, and the lower one 150 px further down: both kept
        double[] tops = AnatomicalFocus.Stack(new List<(double Height, double Wanted)> { (2, 50), (1, 200) });
        Assert.Equal(new double[] { 50, 200 }, tops);
    }

    [Theory]
    [InlineData("/mob/living/carbon/human", true, FocusKind.Zones)]
    [InlineData("/mob/living/carbon/human", false, FocusKind.None)] // a carbon with no zone map yet (xenomorphs)
    [InlineData("/mob/living/carbon/alien/humanoid/hunter", false, FocusKind.None)]
    [InlineData("/mob/living/basic/carp", false, FocusKind.WholeBody)]
    [InlineData("/mob/living/silicon/robot", false, FocusKind.WholeBody)]
    [InlineData("/mob/living/simple_animal/mouse", false, FocusKind.WholeBody)]
    [InlineData("/mob/living/basic/carp", true, FocusKind.Zones)]
    [InlineData("/obj/vehicle/sealed/mecha/ripley", false, FocusKind.None)] // a vehicle is not a living mob
    [InlineData("/obj/item/flashlight", false, FocusKind.None)]
    [InlineData(null, false, FocusKind.None)]
    public void TheWholeBodyIsAliveMobsWithNoZonesAndACarbonWithNoneShowsNothing(string type, bool zoneMap, FocusKind kind)
        => Assert.Equal(kind, AnatomicalFocus.KindOf(type, zoneMap));

    [Fact]
    public void TheTargetIsTheAimedLivingMobWhileTheKeyIsHeldWithinFifteenMetres()
    {
        const long human = 77;
        const string type = "/mob/living/carbon/human";
        Assert.Equal(human, AnatomicalFocus.Target(true, human, type, 3));
        Assert.Equal(human, AnatomicalFocus.Target(true, human, type, AnatomicalFocus.ReachMetres));
        Assert.Equal(0, AnatomicalFocus.Target(true, human, type, AnatomicalFocus.ReachMetres + 0.01));
        Assert.Equal(0, AnatomicalFocus.Target(false, human, type, 3)); // not held
        Assert.Equal(0, AnatomicalFocus.Target(true, 0, type, 3)); // nothing aimed
        Assert.Equal(0, AnatomicalFocus.Target(true, 9, "/obj/item/flashlight", 1)); // a thing is not a mob
        Assert.Equal(0, AnatomicalFocus.Target(true, 9, "/mob/dead/observer", 1)); // only /mob/living
    }

    [Fact]
    public void HoldingTheKeyPaintsTheAimedMobAndLettingGoRemovesIt()
    {
        // each frame: the key held or not, the mob the crosshair picks (0: none), the mob's board. The target and the paint steps are the ones
        // GameScene takes each frame; the boards the paint shows are the observable result.
        const string humanType = "/mob/living/carbon/human";
        var boards = new Dictionary<long, FocusTestBoard> { [77] = new(), [78] = new() };
        var focus = new FocusPaint<FocusTestBoard, string>();
        void Frame(bool held, long aimed)
        {
            long mob = AnatomicalFocus.Target(held, aimed, humanType, 2);
            FocusStep<FocusTestBoard> step = mob == 0 ? focus.Clear() : focus.ShowZones(boards[mob], "picture of " + mob, AimZone.Head);
            if (step.Restore != null)
                step.Restore.Shown = null;
            if (step.Paint != null)
                step.Paint.Shown = focus.Picture;
        }

        Frame(false, 77); // not held: nothing shown
        Assert.Null(boards[77].Shown);
        Frame(true, 77); // held over 77: its board shows the focus
        Assert.Equal("picture of 77", boards[77].Shown);
        Assert.Null(boards[78].Shown);
        Frame(true, 78); // the crosshair moves on to 78 while held: 77 goes back, 78 shows
        Assert.Null(boards[77].Shown);
        Assert.Equal("picture of 78", boards[78].Shown);
        Frame(false, 78); // let go: both are back to their own picture
        Assert.Null(boards[77].Shown);
        Assert.Null(boards[78].Shown);
        Frame(true, 77);
        Frame(true, 0); // held over nothing: the focus is gone
        Assert.Null(boards[77].Shown);
        Assert.Null(focus.Board);
    }

    [Fact]
    public void TheKeyIsVInTheDefaultLayoutAndVClashesWithNothingThere()
    {
        KeyBindings keys = KeyBindings.Defaults();
        Assert.Equal(new[] { "V" }, keys.KeysOf(PlayAction.AnatomicalFocus));
        Assert.Equal(PlayAction.AnatomicalFocus, keys.ActionOf("V"));
        Assert.Equal(new[] { PlayAction.AnatomicalFocus }, Enum.GetValues<PlayAction>().Where(a => keys.KeysOf(a).Contains("V")).ToArray());
        Assert.Equal("Anatomical focus (hold)", KeyBindings.TitleOf(PlayAction.AnatomicalFocus));
        Assert.Equal("anatomical_focus", KeyBindings.IdOf(PlayAction.AnatomicalFocus));
    }

    [Fact]
    public void TheSs14PresetGivesVToTheBackpackSoTheFocusIsUnboundThere()
    {
        KeyBindings keys = KeyBindings.Preset(ControlPreset.Ss14);
        Assert.Empty(keys.KeysOf(PlayAction.AnatomicalFocus));
        Assert.Equal(PlayAction.OpenBackpack, keys.ActionOf("V"));
    }

    [Fact]
    public void TheClassicTgPresetKeepsVForTheFocusAndNothingElseTakesIt()
    {
        KeyBindings keys = KeyBindings.Preset(ControlPreset.ClassicTg);
        Assert.Equal(new[] { "V" }, keys.KeysOf(PlayAction.AnatomicalFocus));
        Assert.Equal(PlayAction.AnatomicalFocus, keys.ActionOf("V"));
        Assert.Equal(new[] { PlayAction.AnatomicalFocus }, Enum.GetValues<PlayAction>().Where(a => keys.KeysOf(a).Contains("V")).ToArray());
    }

    [Fact]
    public void AFileFromBeforeTheFocusGetsVUnlessAnotherActionOfItHoldsV()
    {
        // a version 9 file as the game wrote it, with no line for the focus: V is free there, so the focus takes it
        string before = string.Concat(new PlayOptions().ToText().Split('\n').Where(l => !l.StartsWith("bind.anatomical_focus", StringComparison.Ordinal)).Select(l => l + "\n"))
            .Replace("options_version=" + PlayOptions.FileVersion + "\n", "options_version=9\n");
        Assert.Contains("options_version=9\n", before);
        Assert.Equal(new[] { "V" }, PlayOptions.Parse(before).Bindings.KeysOf(PlayAction.AnatomicalFocus));

        // a version 9 file whose player bound the backpack to V: the focus, with no line of its own, stays unbound rather than sharing V
        var errors = new List<string>();
        PlayOptions backpack = PlayOptions.Parse("options_version=9\nbind.open_backpack=V\n", errors);
        Assert.Empty(errors);
        Assert.Equal(new[] { "V" }, backpack.Bindings.KeysOf(PlayAction.OpenBackpack));
        Assert.Empty(backpack.Bindings.KeysOf(PlayAction.AnatomicalFocus));
        Assert.Equal(PlayOptions.FileVersion, backpack.ReadVersion);

        // a file that names the focus with no key keeps it cleared
        PlayOptions cleared = PlayOptions.Parse("options_version=" + PlayOptions.FileVersion + "\nbind.anatomical_focus=\n", errors);
        Assert.Empty(errors);
        Assert.Empty(cleared.Bindings.KeysOf(PlayAction.AnatomicalFocus));
    }
}

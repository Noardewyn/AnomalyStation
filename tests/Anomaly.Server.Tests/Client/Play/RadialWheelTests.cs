using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md 18, "The wheel": the wheel's geometry and colours (Shared/Play/RadialWheel). Every label box stays clear of the others and of the
/// ring and on the screen (720, 1080, 1440 and 2160 lines) for 1 to 30 entries, at the crosshair and at a pointer near the screen's edges; every theme has readable ink on its accent.
/// </summary>
public class RadialWheelTests
{
    // tg's labels and chords as a full wheel shows them: a mob's clicks and extras, then the fixed entries, longer ones mixed in
    private static readonly (string Label, string Chord)[] Words =
    {
        ("Help up", "LMB"), ("Shove", "RMB"), ("Pull", "Ctrl-LMB"), ("Point at", "Shift-MMB"), ("Grab limb", "Ctrl-RMB"), ("Look closer", "Ctrl-Shift-LMB"),
        ("Alt use", "Alt-LMB"), ("Strip", ""), ("Offer item", ""), ("Turn over", ""), ("Turn around", ""), ("Buckle", ""), ("Climb in", ""), ("Adjust", ""),
        ("Activate", ""), ("Use in hand", ""), ("Toggle internals", ""), ("Remove from belt", "Alt-RMB"), ("Unbuckle", "LMB"), ("Detach", "Ctrl-Alt-RMB"),
        ("Flip", ""), ("Insert into backpack", "LMB"), ("Take off", "Ctrl-Shift-RMB"), ("Things here", ""), ("Sleep", ""), ("Succumb", ""),
        ("Examine", "Shift-LMB"), ("Throw at", ""), ("Swap hand", ""), ("Cancel", ""),
    };

    private static readonly (float W, float H)[] Screens = { (1280f, 720f), (1920f, 1080f), (2560f, 1440f), (3840f, 2160f) };

    private static readonly float[] Sizes = { 0.5f, 1f, 2f }; // the wheels' size option (PlayOptions.RadialScale): its least, its default and its most

    // A pessimistic estimate of the drawn width (the client measures its font): 0.62 of the font size per character.
    private static float[] Widths(int n, WheelSizes s) => Enumerable.Range(0, n).Select(i =>
    {
        (string label, string chord) = Words[i % Words.Length];
        float chordWidth = chord.Length > 0 ? chord.Length * 0.62f * s.ChordFont + s.ChordGap : 0f;
        return label.Length * 0.62f * s.LabelFont + chordWidth + 2f * s.PadX;
    }).ToArray();

    private static float[] Budget(int n, WheelSizes s) => Enumerable.Repeat(s.LabelBudget, n).ToArray();

    // Where a wheel is centred: at the crosshair, and at a pointer in each corner and at the middle of each edge (the inventory's wheel)
    private static IEnumerable<(float X, float Y)> Centres(float w, float h, WheelSizes s)
    {
        yield return (w / 2f, h / 2f);
        foreach ((float px, float py) in new[] { (0f, 0f), (w, 0f), (0f, h), (w, h), (w / 2f, 0f), (w / 2f, h), (0f, h / 2f), (w, h / 2f), (w * 0.3f, h * 0.9f) })
            yield return RadialWheel.CentreNear(px, py, w, h, s);
    }

    // The distance from the wheel's centre to the nearest point of a box.
    private static float Nearest(in WheelLabel l, float cx, float cy)
    {
        float dx = Math.Max(0f, Math.Max(l.Left - cx, cx - l.Right)), dy = Math.Max(0f, Math.Max(l.Top - cy, cy - l.Bottom));
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static void AssertLaidOut(WheelLabel[] labels, int n, float cx, float cy, WheelSizes s, float w, float h, string what)
    {
        Assert.Equal(n, labels.Length);
        for (int i = 0; i < n; i++)
        {
            WheelLabel a = labels[i];
            Assert.True(a.Index == i, $"{what}: box {i} is entry {a.Index}'s");
            Assert.True(a.Left >= 0f && a.Top >= 0f && a.Right <= w && a.Bottom <= h, $"{what}: box {i} ({a.Left:0.0},{a.Top:0.0})-({a.Right:0.0},{a.Bottom:0.0}) leaves the {w}x{h} screen");
            Assert.True(Nearest(a, cx, cy) >= s.Reach, $"{what}: box {i} comes {Nearest(a, cx, cy):0.0} px from the centre, inside the lifted ring's {s.Reach:0.0}");
            for (int j = i + 1; j < n; j++)
            {
                WheelLabel b = labels[j];
                bool overlap = a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;
                Assert.False(overlap, $"{what}: boxes {i} and {j} overlap");
            }
        }
    }

    [Fact]
    public void LabelsNeverOverlapEachOtherOrTheRingAndStayOnTheScreen()
    {
        int checkedLayouts = 0;
        foreach ((float w, float h) in Screens)
            foreach (float ui in Sizes)
            {
                WheelSizes s = WheelSizes.For(w, h, ui);
                foreach ((float cx, float cy) in Centres(w, h, s))
                    for (int n = 1; n <= RadialWheel.MaxEntries; n++)
                        foreach ((string kind, float[] widths) in new[] { ("realistic", Widths(n, s)), ("budget-wide", Budget(n, s)) })
                        {
                            WheelLabel[] labels = RadialWheel.Place(cx, cy, widths, s, w, h);
                            AssertLaidOut(labels, n, cx, cy, s, w, h, $"{w}x{h} at {ui:0.0}x, centre ({cx:0},{cy:0}), {n} entries, {kind}");
                            checkedLayouts++;
                        }
            }
        Assert.Equal(4 * 3 * 10 * 30 * 2, checkedLayouts);
    }

    [Fact]
    public void EightOrFewerStandBesideTheirSectorsAndMoreFormTwoColumnsFirstHalfOnTheRight()
    {
        WheelSizes s = WheelSizes.For(1280f, 720f, 1f);
        const float cx = 640f, cy = 360f;
        WheelLabel[] eight = RadialWheel.Place(cx, cy, Widths(8, s), s, 1280f, 720f);
        Assert.Equal(new[] { 0, 1, 1, 1, 0, -1, -1, -1 }, eight.Select(l => l.Side)); // top and bottom centred, the rest by their sector's side
        Assert.True(eight[0].Bottom < cy - s.Outer && eight[4].Top > cy + s.Outer); // the top one above the ring, the bottom one below
        Assert.Equal(cx, (eight[0].Left + eight[0].Right) / 2f, 0.01f);
        Assert.True(eight[1].Top < eight[2].Top && eight[2].Top < eight[3].Top); // in the sectors' order down the right
        Assert.True(Math.Abs(eight[2].Top + eight[2].Height / 2f - cy) < 0.01f); // the right-hand sector's label level with it

        WheelLabel[] twenty = RadialWheel.Place(cx, cy, Widths(20, s), s, 1280f, 720f);
        Assert.All(twenty.Take(10), l => Assert.True(l.Side == 1 && l.Left > cx));
        Assert.All(twenty.Skip(10), l => Assert.True(l.Side == -1 && l.Right < cx));
        foreach (IEnumerable<WheelLabel> column in new[] { twenty.Take(10), twenty.Skip(10) })
        {
            float[] mids = column.Select(l => l.Top + l.Height / 2f).OrderBy(y => y).ToArray();
            Assert.All(mids.Zip(mids.Skip(1)), p => Assert.True(p.Second - p.First >= s.Pitch - 0.01f)); // pushed apart a pitch
            // kept centred where its sectors are: the push moves the column back by its mean, so its middle is the sectors' middle height
            double sectors = column.Average(l => cy + Math.Sin(RadialWheel.Mid(l.Index, 20)) * s.LabelRadius);
            Assert.Equal(sectors, mids.Average(), 0.5);
        }
        // the right column runs down in the entries' order (clockwise), the left one up
        Assert.True(twenty.Take(10).Zip(twenty.Skip(1).Take(9)).All(p => p.First.Top < p.Second.Top));
        Assert.True(twenty.Skip(10).Zip(twenty.Skip(11)).All(p => p.First.Top > p.Second.Top));
    }

    [Fact]
    public void AColumnNearTheScreensEdgeIsMovedOntoIt()
    {
        WheelSizes s = WheelSizes.For(1280f, 720f, 1f);
        WheelLabel[] labels = RadialWheel.Place(640f, 150f, Widths(30, s), s, 1280f, 720f); // a wheel too high for its columns
        Assert.All(labels, l => Assert.True(l.Top >= s.Edge - 0.01f));
        Assert.Equal(s.Edge, labels.Min(l => l.Top), 0.01f);
        AssertLaidOut(labels, 30, 640f, 150f, s, 1280f, 720f, "a high wheel");
    }

    [Fact]
    public void CentreNearKeepsAPointerInTheMiddleAndMovesOneAtTheEdgeIn()
    {
        WheelSizes s = WheelSizes.For(1280f, 720f, 1f);
        Assert.Equal((640f, 360f), RadialWheel.CentreNear(640f, 360f, 1280f, 720f, s));
        (float x, float y) = RadialWheel.CentreNear(0f, 720f, 1280f, 720f, s);
        Assert.Equal(s.LabelRadius + s.ColumnGap + s.LabelBudget + s.Edge, x, 0.01f); // room for a budget-wide label left of the ring
        Assert.True(y < 720f - s.LabelRadius - s.Row);
        Assert.Equal((320f, 180f), RadialWheel.CentreNear(0f, 0f, 640f, 360f, new WheelSizes(1f))); // a screen too small: its middle
    }

    [Fact]
    public void SizesFollowTheScreensHeightAndTheWheelsOwnSizeOption()
    {
        WheelSizes reference = WheelSizes.For(1280f, 720f, 1f);
        Assert.Equal((70f, 80f, 146f, 10f, 166f, 14f, 11f), (reference.Disc, reference.Inner, reference.Outer, reference.Lift, reference.LabelRadius, reference.LabelFont, reference.ChordFont));
        Assert.Equal(146f * 1.5f, WheelSizes.For(1920f, 1080f, 1f).Outer, 0.01f);
        Assert.Equal(146f * 3f, WheelSizes.For(3840f, 2160f, 1f).Outer, 0.01f);
        Assert.Equal(146f * 1.5f, WheelSizes.For(1280f, 720f, 1.5f).Outer, 0.01f);
        Assert.Equal(146f * 0.5f, WheelSizes.For(1280f, 720f, 0.2f).Outer, 0.01f); // the option is kept from 50 %
        Assert.Equal(146f, WheelSizes.For(1920f, 1080f, 0.5f).Outer * 2f / 1.5f, 0.01f);
        // 200 % is more than a 16:9 screen holds with the widest labels beside the ring: the scale stops where the margins CentreNear keeps fit
        foreach ((float w, float h) in Screens)
        {
            WheelSizes most = WheelSizes.For(w, h, 2f);
            (float mx, float my) = RadialWheel.Margins(most);
            Assert.True(2f * mx <= w + 0.01f && 2f * my <= h + 0.01f, $"{w}x{h}: margins {mx}x{my}");
            Assert.True(most.Scale < 2f * h / 720f && most.Scale > WheelSizes.For(w, h, 1.5f).Scale, $"{w}x{h}: {most.Scale}");
            Assert.Equal(most.Scale, WheelSizes.For(w, h, 9f).Scale); // and is kept from 200 %
        }
    }

    [Fact]
    public void EachSectorsMiddleIsWhereTheAimPicksIt()
    {
        for (int n = 1; n <= RadialWheel.MaxEntries; n++)
            for (int i = 0; i < n; i++)
            {
                double mid = RadialWheel.Mid(i, n);
                Assert.Equal(i, RadialModel.IndexAt(Math.Cos(mid) * 100, Math.Sin(mid) * 100, n, RadialModel.DeadZone));
                (double px, double py) = RadialModel.PositionOf(i, n, 100);
                Assert.Equal(px, Math.Cos(mid) * 100, 6);
                Assert.Equal(py, Math.Sin(mid) * 100, 6);
            }
    }

    public static IEnumerable<object[]> Themes() => Enum.GetValues<UiTheme>().Select(t => new object[] { t });

    // WCAG's contrast ratio of two colours, from their relative luminance
    private static double Contrast(string a, string b)
    {
        static double L(string hex)
        {
            static double Lin(double c) => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            (double r, double g, double bl) = WheelColors.Rgb(hex);
            return 0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(bl);
        }
        double la = L(a), lb = L(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void EveryThemeGivesAPaletteAndReadableInkOnItsAccent(UiTheme theme)
    {
        WheelColors c = WheelColors.Of(theme);
        foreach (string hex in new[] { c.Background, c.Border, c.Control, c.Text, c.Dim, c.Accent, c.Ink, c.Danger })
            Assert.Matches("^#[0-9a-fA-F]{6}$", hex);
        if (InterfaceColors.Of(theme) is InterfaceColors roles)
            Assert.Equal((roles.PanelBackground, roles.Accent, roles.Danger), (c.Background, c.Accent, c.Danger)); // the theme's own roles
        Assert.Equal(WheelColors.Luminance(c.Accent) > 0.55 ? WheelColors.DarkInk : WheelColors.LightInk, c.Ink);
        Assert.True(Contrast(c.Ink, c.Accent) >= 3.0, $"{theme}: ink {c.Ink} on accent {c.Accent} has a contrast of {Contrast(c.Ink, c.Accent):0.00}");
    }

    [Fact]
    public void ClassicUsesTheWheelsOwnColours()
    {
        WheelColors c = WheelColors.Of(UiTheme.Classic);
        Assert.Equal(new WheelColors("#10151c", "#5b6b80", "#1b2430", "#eef2f6", "#9aa7b5", "#f2d94d", WheelColors.DarkInk, "#d9534f"), c);
        Assert.Equal(WheelColors.LightInk, WheelColors.InkOn("#4c7094")); // Retro's dark blue accent: white ink
        Assert.Equal(WheelColors.LightInk, WheelColors.InkOn("#c85970")); // Operative's
        Assert.Equal(WheelColors.DarkInk, WheelColors.InkOn("#d59665")); // Graphite Ember's
    }

    [Fact]
    public void TheChordShownIsTgsClickAndExaminesShiftClick()
    {
        List<RadialEntry> entries = RadialModel.Build(null, pileCount: 2, targetIsEntity: true);
        Assert.Equal(new[] { "Shift-LMB", "", "", "", "" }, entries.Select(e => RadialWheel.ChordOf(e)));
        Assert.Equal("Ctrl-LMB", RadialWheel.ChordOf(new RadialEntry(RadialKind.Hint, "Pull", ClickButton.Left, ClickModifiers.Ctrl)));
    }

    [Fact]
    public void TheAimedSectorLiftsOverAFewFramesAndTheOthersSettle()
    {
        var lift = new float[] { 0f, 1f, 0f };
        int frames = 0;
        while (RadialWheel.Ease(lift, 2, 1.0 / 60.0))
        {
            frames++;
            Assert.InRange(lift[2], 0.01f, 0.999f); // between: still moving
            Assert.True(frames < 20, "the lift never settles");
        }
        Assert.InRange(frames, 3, 12); // a few frames, not at once
        Assert.Equal(new[] { 0f, 0f, 1f }, lift);
        Assert.False(RadialWheel.Ease(lift, 2, 1.0 / 60.0)); // settled: nothing moves
        Assert.True(RadialWheel.Ease(lift, -1, 1.0 / 60.0) && lift[2] < 1f); // aimed nowhere: it starts back down
    }

    [Fact]
    public void ALongTitleWrapsToTwoLinesEndingInAnEllipsis()
    {
        static float Measure(string text) => text.Length * 8f;
        Assert.Equal(new[] { "mechanical", "toolbox" }, RadialWheel.Wrap("mechanical toolbox", 100f, Measure));
        Assert.Equal(new[] { "Pull" }, RadialWheel.Wrap("Pull", 100f, Measure));
        List<string> lines = RadialWheel.Wrap("the very long name of a rather unusual thing", 100f, Measure);
        Assert.Equal(2, lines.Count);
        Assert.EndsWith("…", lines[1]);
        Assert.All(lines, line => Assert.True(Measure(line) <= 100f, line));
        Assert.Empty(RadialWheel.Wrap("", 100f, Measure));
    }
}

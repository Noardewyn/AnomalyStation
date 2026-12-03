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

    // 16:9 at 720 to 2160 lines, the ultrawide 21:9 and 32:9 ones and a portrait one
    private static readonly (float W, float H)[] Screens = { (1280f, 720f), (1920f, 1080f), (2560f, 1440f), (3840f, 2160f), (2560f, 1080f), (3440f, 1440f), (5120f, 1440f), (1080f, 1920f) };

    private static readonly float[] Sizes = { 0.5f, 1f, 1.67f, 2f }; // the wheels' size option (PlayOptions.RadialScale): its least, its default, about the most a 16:9 screen holds, its most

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
        Assert.Equal(8 * 4 * 10 * 30 * 2, checkedLayouts);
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
            Assert.True(most.Scale <= 2f * h / 720f && most.Scale >= WheelSizes.For(w, h, 1.5f).Scale, $"{w}x{h}: {most.Scale}");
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
    public void TheFillIsTheSectorsAlphaScaledByTheOpacityOption()
    {
        // ui-overhaul.md 18: a resting sector and the centre disc share this fill
        Assert.Equal(0.86f, WheelColors.Fill(1f), 5);
        Assert.Equal(0.86f * 0.85f, WheelColors.Fill(new PlayOptions().RadialOpacity), 5); // the default option
        Assert.Equal(0.86f * 0.4f, WheelColors.Fill(0.4f), 5);
        Assert.Equal((0f, 0.86f), (WheelColors.Fill(-1f), WheelColors.Fill(3f))); // kept from 0 to the full fill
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

    [Fact]
    public void AThirtyEntryWheelAtTheLargestSizeKeepsItsPushedApartColumnOnAnUltrawideScreen()
    {
        // the review's probe: on 3440 x 1440 at 200 % the left column's pushed-apart boxes went past the bottom (1459.6); the height margin now
        // follows the push Place does, so the scale stops where every box fits
        WheelSizes s = WheelSizes.For(3440f, 1440f, 2f);
        WheelLabel[] labels = RadialWheel.Place(1720f, 720f, Enumerable.Repeat(216f, 30).ToArray(), s, 3440f, 1440f);
        Assert.All(labels, l => Assert.True(l.Bottom <= 1440f - s.Edge + 0.01f && l.Top >= s.Edge - 0.01f, $"box {l.Index} {l.Top:0.0}-{l.Bottom:0.0}"));
        AssertLaidOut(labels, 30, 1720f, 720f, s, 3440f, 1440f, "3440x1440 at 200 %");
        // the margin holds the farthest box of every count, so a centre CentreNear keeps leaves no box off the screen at 180 % either
        foreach ((float w, float h) in new[] { (2560f, 1080f), (3440f, 1440f), (5120f, 1440f) })
        {
            WheelSizes big = WheelSizes.For(w, h, 1.8f);
            (_, float my) = RadialWheel.Margins(big);
            Assert.True(2f * my <= h + 0.01f, $"{w}x{h}");
            for (int n = 1; n <= RadialWheel.MaxEntries; n++)
                foreach (float py in new[] { 0f, h / 2f, h })
                {
                    (float cx, float cy) = RadialWheel.CentreNear(w / 2f, py, w, h, big);
                    AssertLaidOut(RadialWheel.Place(cx, cy, Budget(n, big), big, w, h), n, cx, cy, big, w, h, $"{w}x{h} at 180 %, {n} entries, centre y {cy:0}");
                }
        }
    }

    public static IEnumerable<object[]> LongLabels()
    {
        foreach ((float w, float h) in new[] { (1280f, 720f), (1920f, 1080f) })
            foreach (float width in new[] { 260f, 400f })
                foreach (int n in new[] { 3, 8, 12, 30 })
                    yield return new object[] { w, h, width, n };
    }

    [Theory]
    [MemberData(nameof(LongLabels))]
    public void AWheelWithLongLabelsOpenedAtAnEdgeSitsFurtherInAndNoBoxCoversTheRing(float w, float h, float width, int n)
    {
        // the inventory wheel and the grid's item wheel open at the pointer: at either edge, top, middle and bottom, its centre moves in as far as its
        // widest label of each side needs, so no box is pushed back over the ring
        WheelSizes s = WheelSizes.For(w, h, 1f);
        float[] widths = Enumerable.Repeat(width, n).ToArray();
        foreach (float px in new[] { 0f, w })
            foreach (float py in new[] { 0f, h / 2f, h })
            {
                (float cx, float cy) = RadialWheel.CentreNear(px, py, w, h, s, widths);
                WheelLabel[] labels = RadialWheel.Place(cx, cy, widths, s, w, h);
                AssertLaidOut(labels, n, cx, cy, s, w, h, $"{w}x{h}, {n} labels of {width} opened at ({px},{py}), centre ({cx:0},{cy:0})");
                Assert.All(labels, l => Assert.Equal(width, l.Width)); // room enough here: no box was narrowed
            }
        // the review's probe: three labels of 260 at the right edge of 1280 x 720 came 134.8 px from the centre, inside the ring's 156
        if (w == 1280f && width == 260f && n == 3)
        {
            (float cx, float cy) = RadialWheel.CentreNear(1280f, 360f, 1280f, 720f, s, widths);
            Assert.True(RadialWheel.Place(cx, cy, widths, s, 1280f, 720f).All(l => Nearest(l, cx, cy) >= s.Reach));
        }
    }

    [Fact]
    public void ALabelTheScreenHasNoRoomForIsWrappedOntoTwoLinesNotMovedOverTheRing()
    {
        // labels of 700 on 1280 x 720: no centre leaves them room on one line, so each box is as wide as its room and two lines tall
        WheelSizes s = WheelSizes.For(1280f, 720f, 1f);
        foreach (int n in new[] { 3, 8, 12, 30 })
        {
            float[] widths = Enumerable.Repeat(700f, n).ToArray();
            foreach (float px in new[] { 0f, 640f, 1280f })
            {
                (float cx, float cy) = RadialWheel.CentreNear(px, 360f, 1280f, 720f, s, widths);
                WheelLabel[] labels = RadialWheel.Place(cx, cy, widths, s, 1280f, 720f);
                AssertLaidOut(labels, n, cx, cy, s, 1280f, 720f, $"{n} labels of 700 opened at {px}");
                Assert.All(labels.Where(l => l.Side != 0), l => Assert.True(l.Wrapped && l.Width < 700f && l.Height == s.RowTwo, $"box {l.Index}: {l}"));
                Assert.All(labels.Where(l => l.Wrapped), l => Assert.True(l.Side > 0 ? l.Right <= 1280f - s.Edge + 0.01f : l.Left >= s.Edge - 0.01f, $"box {l.Index}: {l}"));
            }
        }
        // a label that fits keeps one line and its own width
        WheelLabel[] short3 = RadialWheel.Place(640f, 360f, new[] { 120f, 120f, 120f }, s, 1280f, 720f);
        Assert.All(short3, l => Assert.True(!l.Wrapped && l.Width == 120f && l.Height == s.Row));
    }

    [Fact]
    public void AWrappedLabelUsesTwoLinesBeforeAnyEllipsisAndKeepsItsChord()
    {
        static float Measure(string text) => text.Length * 8f;
        // fits on two lines: no ellipsis, the chord after the second line where it fits
        (List<string> lines, bool alone) = RadialWheel.WrapLabel("Rotate conveyor belt counterclockwise", "Alt-LMB", 200f, Measure, 7 * 8f, 6f);
        Assert.Equal(new[] { "Rotate conveyor belt", "counterclockwise" }, lines);
        Assert.False(alone);
        Assert.DoesNotContain(lines, l => l.Contains('…'));
        // no room for the chord after the second line: the second line is cut beside it
        (lines, alone) = RadialWheel.WrapLabel("Rotate conveyor belt counterclockwise", "Ctrl-Shift-LMB", 200f, Measure, 14 * 8f, 6f);
        Assert.Equal("Rotate conveyor belt", lines[0]);
        Assert.EndsWith("…", lines[1]);
        Assert.True(Measure(lines[1]) + 6f + 14 * 8f <= 200f);
        // a one-line label: the chord alone on the second line
        (lines, alone) = RadialWheel.WrapLabel("Rotate", "Alt-LMB", 200f, Measure, 7 * 8f, 6f);
        Assert.Equal(new[] { "Rotate" }, lines);
        Assert.True(alone);
        // more than two lines hold: cut with an ellipsis, every line within the width
        (lines, _) = RadialWheel.WrapLabel("one two three four five six seven eight nine ten eleven", "", 80f, Measure, 0f, 6f);
        Assert.Equal(2, lines.Count);
        Assert.EndsWith("…", lines[1]);
        Assert.All(lines, l => Assert.True(Measure(l) <= 80f, l));
        // a single word wider than the box is cut too
        (lines, _) = RadialWheel.WrapLabel("Supercalifragilisticexpialidocious", "", 80f, Measure, 0f, 6f);
        Assert.All(lines, l => Assert.True(Measure(l) <= 80f, l));
    }

    private static bool LoneSurrogate(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            if (char.IsHighSurrogate(s[i]) && (i + 1 >= s.Length || !char.IsLowSurrogate(s[i + 1])))
                return true;
            if (char.IsLowSurrogate(s[i]) && (i == 0 || !char.IsHighSurrogate(s[i - 1])))
                return true;
        }
        return false;
    }

    [Fact]
    public void CuttingForTheEllipsisNeverSplitsAnEmoji()
    {
        // the review's probe: the second line used to end with a lone high surrogate before the ellipsis
        string wrench = "\U0001F527";
        string text = string.Concat(Enumerable.Repeat(wrench, 30)) + " " + string.Concat(Enumerable.Repeat(wrench, 30)) + " tail words";
        List<string> lines = RadialWheel.Wrap(text, 100f, t => t.Length * 7f);
        Assert.EndsWith("…", lines[^1]);
        Assert.All(lines, l => Assert.False(LoneSurrogate(l), l));
        // at every width, the cut keeps whole emoji and whole accented letters (a letter and its combining mark)
        string mixed = "Wr" + wrench + "en" + "é" + "ch " + string.Concat(Enumerable.Repeat(wrench + "é", 20));
        for (float max = 1f; max < 400f; max += 3f)
        {
            Assert.All(RadialWheel.Wrap(mixed, max, t => t.Length * 7f), l => Assert.False(LoneSurrogate(l), $"{max}: {l}"));
            string cut = RadialWheel.Ellipsized(mixed, max, t => t.Length * 7f);
            Assert.False(LoneSurrogate(cut), $"{max}: {cut}");
            // the kept text ends where a whole character ends (never between a letter and its accent): a text element boundary of the original
            if (cut != mixed)
                Assert.Contains(cut.Length - 1, System.Globalization.StringInfo.ParseCombiningCharacters(mixed).Append(mixed.Length));
        }
        Assert.Equal("ab", RadialWheel.Ellipsized("ab", 100f, t => t.Length * 7f)); // what fits is kept as it is
    }

    // the review's probes: widths `big` for the first `count` entries, `small` for the rest
    private static float[] Probe(int n, int count, float big, float small) => Enumerable.Range(0, n).Select(i => i < count ? big : small).ToArray();

    private static void AssertOverlapFree(WheelLabel[] labels, string what)
    {
        for (int i = 0; i < labels.Length; i++)
            for (int j = i + 1; j < labels.Length; j++)
            {
                WheelLabel a = labels[i], b = labels[j];
                Assert.False(a.Left < b.Right - 0.01f && b.Left < a.Right - 0.01f && a.Top < b.Bottom - 0.01f && b.Top < a.Bottom - 0.01f, $"{what}: boxes {i} and {j} overlap");
            }
    }

    public static IEnumerable<object[]> ReWrapProbes() => new[]
    {
        new object[] { 1024f, 768f, 1f, 18, 8, 373.3f, 106.7f },
        new object[] { 1280f, 720f, 1f, 21, 9, 500f, 200f },
        new object[] { 1280f, 720f, 2f, 13, 7, 531f, 200f },
        new object[] { 800f, 600f, 1f, 18, 8, 373.3f, 106.7f },
        new object[] { 1920f, 1080f, 1f, 21, 9, 750f, 300f },
    };

    [Theory]
    [MemberData(nameof(ReWrapProbes))]
    public void EveryWrappedBoxIsTwoLinesTallEvenWhenAnotherBoxsWrapNarrowedItsRoom(float w, float h, float size, int n, int count, float big, float small)
    {
        // F4: a box wrapped in the pass after another box's wrap pushed its column kept a one-line height; Place now repeats until nothing changes
        WheelSizes s = WheelSizes.For(w, h, size);
        WheelLabel[] labels = RadialWheel.Place(w / 2f, h / 2f, Probe(n, count, big, small), s, w, h);
        Assert.Contains(labels, l => l.Wrapped);
        Assert.All(labels, l => Assert.Equal(l.Wrapped ? s.RowTwo : s.Row, l.Height));
        AssertOverlapFree(labels, $"{w}x{h} at {size}");
    }

    [Fact]
    public void AWheelWhoseWrappedColumnIsTallerThanTheScreenDrawsSmallerUntilItFits()
    {
        // F5: 30 entries at 200 % on 1280 x 720 with the first nine 372 px wide (the rest 164): the wrapped column ran past the bottom (729.4); Fit
        // steps the size down until every box is on the screen, clear of the ring and of the others
        foreach ((float w, float h, float big) in new[] { (1280f, 720f, 372f), (1920f, 1080f, 558f), (2560f, 1440f, 744f), (3440f, 1440f, 744f) })
        {
            WheelSizes start = WheelSizes.For(w, h, 2f);
            float[] widths = Probe(30, 9, big, 164f * start.Scale / WheelSizes.For(1280f, 720f, 2f).Scale);
            WheelFit fit = RadialWheel.Fit(start, w, h, null, s => widths.Select(x => x * s.Scale / start.Scale).ToArray());
            Assert.True(RadialWheel.Valid(fit.Labels, fit.X, fit.Y, fit.Sizes, w, h), $"{w}x{h}");
            AssertLaidOut(fit.Labels, 30, fit.X, fit.Y, fit.Sizes, w, h, $"{w}x{h} fitted at {fit.Sizes.Scale:0.00} of {start.Scale:0.00}");
            if (w == 1280f) // the probe as reported: at the requested size the layout is not valid, so the fitted one is smaller
            {
                Assert.False(RadialWheel.Valid(RadialWheel.Place(w / 2f, h / 2f, widths, start, w, h), w / 2f, h / 2f, start, w, h));
                Assert.True(fit.Sizes.Scale < start.Scale, $"{fit.Sizes.Scale} not below {start.Scale}");
            }
            Assert.Equal((w / 2f, h / 2f), (fit.X, fit.Y)); // the crosshair's wheel stays at the crosshair
        }
        // a wheel that fits keeps its size
        WheelSizes plain = WheelSizes.For(1920f, 1080f, 1f);
        Assert.Equal(plain, RadialWheel.Fit(plain, 1920f, 1080f, null, s => Budget(8, s)).Sizes);
    }

    [Fact]
    public void OnATooNarrowScreenTheSideNeedingLessGetsItsRoomFirst()
    {
        // F6: twelve entries at 200 % on 1280 x 720, entry 9 (left) 906 px, the rest 245: the right side's labels fit in full and are not wrapped
        WheelSizes s = WheelSizes.For(1280f, 720f, 2f);
        float[] widths = Enumerable.Range(0, 12).Select(i => i == 9 ? 906f : 245f).ToArray();
        (float cx, float cy) = RadialWheel.CentreNear(1280f, 360f, 1280f, 720f, s, widths);
        Assert.Equal(1280f - Math.Max(RadialWheel.Margins(s).X, s.LabelRadius + s.ColumnGap + 245f + s.Edge), cx, 0.01f); // the right side's need in full
        WheelLabel[] labels = RadialWheel.Place(cx, cy, widths, s, 1280f, 720f);
        Assert.All(labels.Where(l => l.Side > 0), l => Assert.False(l.Wrapped, $"right box {l.Index} wrapped"));
        Assert.True(labels[9].Wrapped);
        AssertLaidOut(labels, 12, cx, cy, s, 1280f, 720f, "the 906 px label on the left");
        // both sides wanting more than half: each gets half
        float[] both = Enumerable.Repeat(906f, 12).ToArray();
        Assert.Equal(640f, RadialWheel.CentreNear(0f, 360f, 1280f, 720f, s, both).X, 0.01f);
    }

    [Fact]
    public void AnyLabelWidthsGiveAValidFittedWheel()
    {
        // random label boxes of 0 to 900 px (at the requested size), 1 to 30 entries, on every screen and size, at the crosshair and opened at the
        // corners and the edges: the fitted layout is always valid and every wrapped box is two lines tall
        var random = new Random(18);
        int checkedFits = 0;
        foreach ((float w, float h) in Screens)
            foreach (float size in Sizes)
            {
                WheelSizes start = WheelSizes.For(w, h, size);
                foreach ((float X, float Y)? at in new (float X, float Y)?[] { null, (0f, 0f), (w, h), (0f, h / 2f), (w, h / 2f), (w / 2f, h) })
                    for (int k = 0; k < 12; k++)
                    {
                        int n = random.Next(1, RadialWheel.MaxEntries + 1);
                        float[] widths = Enumerable.Range(0, n).Select(_ => (float)(random.NextDouble() * 900.0)).ToArray();
                        WheelFit fit = RadialWheel.Fit(start, w, h, at, s => widths.Select(x => x * s.Scale / start.Scale).ToArray());
                        string what = $"{w}x{h} at {size}, opened at {at?.ToString() ?? "the crosshair"}, {n} boxes [{string.Join(", ", widths.Select(x => x.ToString("0")))}]";
                        Assert.True(fit.Sizes.Scale <= start.Scale + 0.0001f, what);
                        Assert.True(RadialWheel.Valid(fit.Labels, fit.X, fit.Y, fit.Sizes, w, h), what + $" at {fit.Sizes.Scale:0.00}");
                        AssertLaidOut(fit.Labels, n, fit.X, fit.Y, fit.Sizes, w, h, what);
                        Assert.All(fit.Labels, l => Assert.Equal(l.Wrapped ? fit.Sizes.RowTwo : fit.Sizes.Row, l.Height));
                        checkedFits++;
                    }
            }
        Assert.Equal(8 * 4 * 6 * 12, checkedFits);
    }

    [Fact]
    public void MarginsScaledFromScaleOneMatchTheFullLayoutAtEveryScaleUsed()
    {
        // WheelSizes.For asks at scale 1: the very numbers of the full layout
        var unit = new WheelSizes(1f);
        Assert.Equal(RadialWheel.MarginsAt(unit), RadialWheel.Margins(unit));
        // every scale a wheel is laid out at (CentreNear's margins): each screen at each step of the size option (50 to 200 % by 5) and each step
        // RadialWheel.Fit takes down from it to its floor; scaling one number instead of adding the scaled terms differs by float rounding only
        int checkedScales = 0;
        float worst = 0f;
        foreach ((float w, float h) in Screens.Concat(new[] { (1366f, 768f), (1600f, 900f), (800f, 600f) }))
            for (int percent = 50; percent <= 200; percent += 5)
            {
                WheelSizes start = WheelSizes.For(w, h, percent / 100f);
                float floor = Math.Min(start.Scale, WheelSizes.For(w, h, 0.5f).Scale);
                for (int step = 0; ; step++)
                {
                    var s = new WheelSizes(Math.Max(floor, start.Scale * (1f - RadialWheel.FitStep * step)));
                    (float x, float y) = RadialWheel.Margins(s);
                    (float fullX, float fullY) = RadialWheel.MarginsAt(s);
                    worst = Math.Max(worst, Math.Max(Math.Abs(x - fullX), Math.Abs(y - fullY)));
                    Assert.True(Math.Abs(x - fullX) <= 1e-3f && Math.Abs(y - fullY) <= 1e-3f, $"{w}x{h} at {percent} %, scale {s.Scale}: ({x}, {y}) against ({fullX}, {fullY})");
                    checkedScales++;
                    if (s.Scale <= floor)
                        break;
                }
            }
        Assert.True(checkedScales > 11 * 31, $"{checkedScales} scales");
        Assert.True(worst <= 1e-3f, $"worst {worst} px");
    }
}

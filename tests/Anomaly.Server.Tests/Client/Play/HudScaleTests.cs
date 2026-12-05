using System.Collections.Generic;
using System.IO;
using System.Linq;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// The HUD scale on common screens: the bottom row centred at every scale, the default and the largest scale, the bottom-right group's size beside
/// the bar, and the HUD and the Tab inventory on the screen and clear of each other (ui-overhaul.md sections 6, 10 and 12).
/// </summary>
public class HudScaleTests
{
    private static readonly (int Width, int Height)[] Sizes = { (1280, 720), (1920, 1080), (2560, 1440), (3840, 2160) };

    public static IEnumerable<object[]> Screens()
    {
        foreach ((int w, int h) in Sizes)
            foreach (int percent in new[] { PlayOptions.DefaultUiScale, PlayOptions.MaxUiScale })
                yield return new object[] { w, h, percent };
    }

    private static readonly LiveHudRole[] FirstRow = { LiveHudRole.Pull, LiveHudRole.MoveIntent, LiveHudRole.CombatToggle, LiveHudRole.Resist, LiveHudRole.Rest };

    private static readonly LiveHudRole[] TabRow = { LiveHudRole.ZoneSelector, LiveHudRole.Memories, LiveHudRole.AreaCreator, LiveHudRole.Crafting, LiveHudRole.Language };

    private static bool Inside(HudRect inner, HudRect outer) => inner.Left >= outer.Left && inner.Right <= outer.Right && inner.Top >= outer.Top && inner.Bottom <= outer.Bottom;

    private static bool Overlaps(HudRect a, HudRect b) => a.Width > 0 && a.Height > 0 && b.Width > 0 && b.Height > 0 && a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    [Theory]
    [MemberData(nameof(Screens))]
    public void TheBottomRowIsCentredAndTheHudAndTheInventoryAreOnTheScreenClearOfEachOther(int width, int height, int percent)
    {
        var metrics = new HudMetrics(width, height, percent / 100f);
        var screen = new HudRect(0, 0, width, height);
        float u = UiTokens.Unit(metrics);
        LiveHudLayout vitals = LiveHud.Layout(metrics, human: true);
        Assert.True(vitals.Vitals, "the full vitals stack");
        foreach (bool tab in new[] { false, true })
        {
            string at = $"{width}x{height} at {percent} %, {(tab ? "Tab" : "first person")}";
            HandsLayout hands = LiveHud.Hands(metrics, true, false, vitals, hint: 300f * u, tab: tab);
            HandsLayout both = LiveHud.Hands(metrics, true, true);
            // centred: the hands facing each other on the screen's middle within a pixel, and the boxes with both at the active size
            Assert.InRange((hands.Left.Right + hands.Right.Left) / 2f - width / 2f, -1f, 1f);
            Assert.InRange(both.Left.Left - (width - both.Right.Right), -1f, 1f);
            var parts = new List<(string Name, HudRect Rect)> { ("left hand", hands.Left), ("right hand", hands.Right), ("doll", vitals.Doll), ("health", vitals.Health), ("mood", vitals.Mood) };
            parts.AddRange(Enumerable.Range(1, LiveHud.BarCells).Select(c => ($"cell {c}", LiveHud.BarCell(hands, c))));
            if (hands.Hint.Width > 0)
                parts.Add(("hint strip", hands.Hint));
            List<(string Name, HudRect Rect)> corner = FirstRow.Concat(tab ? TabRow : Enumerable.Empty<LiveHudRole>())
                .Select(r => (r.ToString(), LiveHud.DrawnPart(r, LiveHud.CornerSquare(r, metrics, vitals).Value))).ToList();
            parts.AddRange(corner);
            parts.AddRange(LiveHud.AlertStack(metrics, LiveHud.MaxChips, vitals).Select((c, i) => ($"chip {i}", c)));
            if (tab)
            {
                // the Tab inventory: the character panel on its backing and the storage column, clear of the HUD that stays under Tab
                TabInventoryLayout inventory = TabInventory.Layout(metrics, LiveHud.Hands(metrics, true, false, tab: true), vitals, corner.Select(c => c.Rect).ToList());
                Assert.True(inventory.Shown, $"{at}: no character panel");
                Assert.True(inventory.Column.Width > 0 && inventory.Column.Height > 0, $"{at}: no storage column");
                Assert.True(Inside(inventory.Sprite, inventory.Backing) && inventory.Cells.All(c => Inside(c, inventory.Backing)), $"{at}: the backing {inventory.Backing}");
                parts.Add(("character backing", inventory.Backing));
                parts.Add(("storage column", inventory.Column));
            }
            foreach ((string name, HudRect rect) in parts)
                Assert.True(rect.Width > 0 && Inside(rect, screen), $"{at}: {name} {rect} off the screen");
            for (int i = 0; i < parts.Count; i++)
                for (int j = i + 1; j < parts.Count; j++)
                    Assert.False(Overlaps(parts[i].Rect, parts[j].Rect), $"{at}: {parts[i].Name} {parts[i].Rect} over {parts[j].Name} {parts[j].Rect}");
        }
    }

    [Fact]
    public void TheRowNeverShrinksOrMovesAsTheScaleRisesAndTheGroupKeepsItsSizeBesideTheBar()
    {
        foreach ((int w, int h) in Sizes.Append((1024, 768)).Append((3440, 1440)))
        {
            float last = 0f;
            for (int percent = PlayOptions.MinUiScale; percent <= PlayOptions.MaxUiScale; percent += 5)
            {
                var metrics = new HudMetrics(w, h, percent / 100f);
                float k = LiveHud.BandUnit(metrics);
                Assert.True(k >= last - 0.0001f, $"{w}x{h} at {percent} %: the row's unit {k} under {last}");
                last = k;
                Assert.True(k <= UiTokens.Unit(metrics) + 0.0001f);
                HandsLayout hands = LiveHud.Hands(metrics, true, false);
                Assert.InRange((hands.Left.Right + hands.Right.Left) / 2f - w / 2f, -1f, 1f);
                // the group's tile beside the bar's cell, shrunk with it, and in proportion to the screen's height (above 1080 lines it grows, the
                // bar does not)
                HudRect combat = LiveHud.CornerSquare(LiveHudRole.CombatToggle, metrics, LiveHud.Layout(metrics, human: true)).Value;
                Assert.Equal(1f, combat.Width / (UiTokens.CornerTile * k * UiTokens.HeightUnit(metrics) / UiTokens.Unit(metrics)), 3);
                // the row and the group (its left column, the rest and run/walk buttons; ui-overhaul.md section 12) stand apart
                HudRect left = LiveHud.CornerSquare(LiveHudRole.MoveIntent, metrics, LiveHud.Layout(metrics, human: true)).Value;
                Assert.True(LiveHud.Hands(metrics, true, true).Right.Right < left.Left, $"{w}x{h} at {percent} %");
            }
        }
    }

    [Fact]
    public void OnTheOwnersScreenTheBottomRightGroupIsAboutFortyPerCentSmallerThanBeforeAndTheRowIsCentredAtTheOldLargestScale()
    {
        // 2560 x 1440 at the old slider's largest scale (200 %): the bar stood 264 pixels left of the middle, pushed off it by tg's bottom-right
        // menu's place; tg's own tile there is 192, the group's 112 (58 %) at the reference height, grown with the screen's height to 149 (78 %)
        var metrics = new HudMetrics(2560, 1440, 2f);
        HandsLayout hands = LiveHud.Hands(metrics, true, false);
        Assert.InRange((hands.Left.Right + hands.Right.Left) / 2f, 1279f, 1281f);
        HudRect combat = LiveHud.CornerSquare(LiveHudRole.CombatToggle, metrics, LiveHud.Layout(metrics, human: true)).Value;
        Assert.InRange(combat.Width / metrics.Tile, 0.73f, 0.83f);
    }

    [Fact]
    public void TheDefaultScaleIsLargerTheSliderGoesFurtherAndASavedFileKeepsItsScale()
    {
        Assert.Equal(150, PlayOptions.DefaultUiScale);
        Assert.Equal(PlayOptions.DefaultUiScale, new PlayOptions().UiScalePercent);
        Assert.Equal(300, PlayOptions.MaxUiScale);
        // the HUD at the new default against the old one (125 %), on a 1080 and a 1440 screen: the bar's cells 20 % larger
        foreach ((int w, int h) in new[] { (1920, 1080), (2560, 1440) })
        {
            float before = LiveHud.BarCell(LiveHud.Hands(new HudMetrics(w, h, 1.25f), true, false), 1).Width;
            float now = LiveHud.BarCell(LiveHud.Hands(new HudMetrics(w, h, PlayOptions.DefaultUiScale / 100f), true, false), 1).Width;
            Assert.True(now >= 1.19f * before, $"{w}x{h}: {now} against {before}");
        }
        // a new player starts from the shipped file at the default; a saved file keeps the scale it holds, the largest included
        Assert.Equal(PlayOptions.DefaultUiScale, PlayOptions.Parse(ShippedDefaults()).UiScalePercent);
        var errors = new List<string>();
        Assert.Equal(125, PlayOptions.Parse("options_version=7\nui_scale=125\n", errors).UiScalePercent);
        Assert.Equal(300, PlayOptions.Parse("ui_scale=300\n", errors).UiScalePercent);
        Assert.Empty(errors);
        Assert.Equal(PlayOptions.DefaultUiScale, PlayOptions.Parse("ui_scale=301\n", errors).UiScalePercent); // out of range: reported, the default kept
        Assert.Single(errors);
    }

    private static string ShippedDefaults([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        string dir = Path.GetDirectoryName(here);
        while (!File.Exists(Path.Combine(dir, "AnomalyStation.sln")))
            dir = Path.GetDirectoryName(dir);
        return File.ReadAllText(Path.Combine(dir, "godot", "default-options.cfg"));
    }

    [Fact]
    public void TheBarsGroupsAreCloseInsideAndApartBetween()
    {
        HandsLayout hands = LiveHud.Hands(new HudMetrics(1920, 1080, 1f), true, false);
        // ui-overhaul.md section 10: tg's four slots side by side left of the hands, the pockets side by side right of them, 16 from the boxes'
        // places at the active size (72), the boxes 16 apart
        foreach (int c in new[] { 2, 3, 4, 6 })
            Assert.Equal(0f, LiveHud.BarCell(hands, c).Left - LiveHud.BarCell(hands, c - 1).Right);
        Assert.Equal(16f, hands.Left.Left - LiveHud.BarCell(hands, 4).Right); // the left hand is active
        Assert.Equal(16f, hands.Right.Left - hands.Left.Right);
        Assert.Equal(16f, LiveHud.BarCell(hands, 5).Left - (hands.Right.Left + 72f));
    }

    [Fact]
    public void TheCharacterPanelsBackingHoldsTheSpriteAndTheCellsAtEveryScale()
    {
        foreach ((int w, int h) in Sizes)
            for (int percent = PlayOptions.MinUiScale; percent <= PlayOptions.MaxUiScale; percent += 25)
            {
                var metrics = new HudMetrics(w, h, percent / 100f);
                LiveHudLayout vitals = LiveHud.Layout(metrics, human: true);
                TabInventoryLayout inventory = TabInventory.Layout(metrics, LiveHud.Hands(metrics, true, false, tab: true), vitals, new List<HudRect>());
                if (!inventory.Shown)
                {
                    Assert.Equal(default, inventory.Backing);
                    continue;
                }
                // a pad round the sprite and the cells, inside the middle column
                float pad = TabInventory.BackingPad(inventory.Cells[0].Width);
                float left = inventory.Cells.Min(c => c.Left), top = inventory.Cells.Min(c => c.Top), right = inventory.Cells.Max(c => c.Right), bottom = inventory.Cells.Max(c => c.Bottom);
                Assert.Equal(new HudRect(left - pad, top - pad, right - left + 2 * pad, bottom - top + 2 * pad), inventory.Backing);
                Assert.True(Inside(inventory.Backing, inventory.Middle), $"{w}x{h} at {percent} %: {inventory.Backing} in {inventory.Middle}");
            }
    }

    [Fact]
    public void EachHudElementHasItsOwnScaleOnTopOfTheHudScaleSavedWithTheOptions()
    {
        // the options: saved and read back, refused outside 50 to 200 (the default kept)
        var options = new PlayOptions
        {
            BarScalePercent = 150, ActionsScalePercent = 80, VitalsScalePercent = 120, CornerScalePercent = 90, AlertsScalePercent = 50, TipScalePercent = 200,
            StatsScalePercent = 140,
        };
        PlayOptions read = PlayOptions.Parse(options.ToText());
        Assert.Equal((150, 80, 120, 90, 50, 200, 140), (read.BarScalePercent, read.ActionsScalePercent, read.VitalsScalePercent, read.CornerScalePercent,
            read.AlertsScalePercent, read.TipScalePercent, read.StatsScalePercent));
        Assert.Equal(new PlayOptions().BarScalePercent, PlayOptions.Parse("hud_bar_scale=20").BarScalePercent);
        HudMetrics m = options.HudMetricsAt(1920, 1080);
        Assert.Equal((1.5f, 0.8f, 1.2f, 0.9f, 0.5f, 2f, 1.4f), (m.BarScale, m.ActionsScale, m.VitalsScale, m.CornerScale, m.AlertsScale, m.TipScale, m.StatsScale));
        Assert.Equal(1.4f * UiTokens.TopRoom(new HudMetrics(1920, 1080, 1f)), UiTokens.TopRoom(m with { Scale = 1f }), 3);
        Assert.Equal(new PlayOptions().UiScale, new PlayOptions().HudMetricsAt(1920, 1080).Scale);
        // each element grows with its own factor alone; the others stay
        var plain = new HudMetrics(2560, 1440, 1f);
        Assert.Equal(1.5f * UiTokens.Unit(plain), UiTokens.BarUnit(plain with { BarScale = 1.5f }));
        Assert.Equal(LiveHud.BarCell(LiveHud.Hands(plain, true, false), 1).Width * 1.5f, LiveHud.BarCell(LiveHud.Hands(plain with { BarScale = 1.5f }, true, false), 1).Width, 0.5f);
        Assert.Equal(LiveHud.Layout(plain, human: true), LiveHud.Layout(plain with { BarScale = 1.5f, TipScale = 2f }, human: true));
        Assert.True(LiveHud.Layout(plain with { VitalsScale = 1.5f }, human: true).Doll.Width > LiveHud.Layout(plain, human: true).Doll.Width);
        LiveHudLayout vitals = LiveHud.Layout(plain, human: true);
        Assert.True(LiveHud.AlertStack(plain with { AlertsScale = 0.5f }, 1, vitals)[0].Width < LiveHud.AlertStack(plain, 1, vitals)[0].Width);
        // the bottom-right vitals and buttons keep their share of the screen's height on every screen, the bar stops growing at 1080 lines
        foreach (int h in new[] { 720, 1080, 1440, 2160 })
        {
            var at = new HudMetrics(h * 16 / 9, h, 1f);
            Assert.Equal(h / 1080f, UiTokens.VitalsUnit(at), 3);
            Assert.Equal(h / 1080f, UiTokens.CornerUnit(at), 3);
            Assert.Equal(Math.Min(1f, h / 1080f), UiTokens.BarUnit(at), 3);
        }
        Assert.True(LiveHud.CornerSquare(LiveHudRole.CombatToggle, plain with { CornerScale = 1.5f }, vitals).Value.Width
            > LiveHud.CornerSquare(LiveHudRole.CombatToggle, plain, vitals).Value.Width);
        // a 5:4 screen under Tab keeps a storage column of seven cells a row: room for one column of chips, not twelve chips' columns
        var square = new HudMetrics(1280, 1024, 1.75f);
        LiveHudLayout squareVitals = LiveHud.Layout(square, human: true);
        TabInventoryLayout tab = TabInventory.Layout(square, LiveHud.Hands(square, true, false, tab: true), squareVitals, new List<HudRect>(), LiveHud.ChipColumn);
        Assert.True(tab.Column.Width >= 7 * UiTokens.TabCellMinPixels + 16f, $"{tab.Column}");
        float Tip(HudMetrics at) => KeyChips.PromptBlock(at, 3, 100f, 1280f, 720f, 10f).Height;
        Assert.Equal(2f * Tip(plain), Tip(plain with { TipScale = 2f }), 0.01f);
    }

    // ui-overhaul.md section 12: tg's pull button stands over the resist button, drawn right on it, the full vitals on it, and under
    // Tab the zone selector and its four small buttons stand a gap left of the rest and run/walk buttons' column, on the group's bottom line, wherever that keeps clear of the bottom bar (the right pocket), the hands, the group's
    // buttons, the vitals and the chips' places; else over the hands' row as before. On the three common screens at every HUD scale and every
    // element's own scale it never stands over any of them, and where it stands in the group the storage column reaches down to the gap over the
    // rest and resist buttons or the bottom row's top line, never cut above the zone selector
    [Fact]
    public void UnderTabTheZoneSelectorStandsInTheGroupClearOfTheBarTheButtonsAndTheVitals()
    {
        int inGroup = 0, seen1600 = 0;
        foreach ((int w, int h) in new[] { (1280, 720), (1600, 900), (1920, 1080) })
        foreach (float element in new[] { 0.5f, 1f, 1.5f, 2f })
        for (int percent = PlayOptions.MinUiScale; percent <= PlayOptions.MaxUiScale; percent += 5)
        {
            foreach (HudMetrics metrics in new[]
            {
                new HudMetrics(w, h, percent / 100f) { BarScale = element }, new HudMetrics(w, h, percent / 100f) { VitalsScale = element },
                new HudMetrics(w, h, percent / 100f) { CornerScale = element }, new HudMetrics(w, h, percent / 100f) { AlertsScale = element },
            })
            {
                string at = $"{metrics}";
                LiveHudLayout vitals = LiveHud.Layout(metrics, human: true);
                List<(string Name, HudRect Rect)> row = TabRow.Select(r => (r.ToString(), LiveHud.DrawnPart(r, LiveHud.CornerSquare(r, metrics, vitals).Value))).ToList();
                var others = new List<(string Name, HudRect Rect)> { ("doll", vitals.Doll), ("health", vitals.Health), ("mood", vitals.Mood), ("stamina", vitals.Stamina) };
                foreach ((bool l, bool r) in new[] { (true, false), (false, true), (true, true) })
                foreach (HandsArrangement arrangement in new[] { HandsArrangement.Split, HandsArrangement.Together })
                {
                    HandsLayout hands = LiveHud.Hands(metrics, l, r, vitals, tab: true, arrangement: arrangement);
                    others.Add(("left hand", hands.Left));
                    others.Add(("right hand", hands.Right));
                    others.AddRange(Enumerable.Range(1, LiveHud.BarCells).Select(c => ($"cell {c}", LiveHud.BarCell(hands, c))));
                }
                others.AddRange(FirstRow.Select(r => (r.ToString(), LiveHud.CornerSquare(r, metrics, vitals).Value)));
                others.AddRange(LiveHud.AlertStack(metrics, LiveHud.MaxChips, vitals).Select((c, i) => ($"chip {i}", c)));
                foreach ((string name, HudRect part) in row)
                {
                    Assert.True(Inside(part, new HudRect(0, 0, w, h)), $"{at}: {name} {part} off the screen");
                    foreach ((string other, HudRect rect) in others)
                        Assert.False(Overlaps(part, rect), $"{at}: {name} {part} over {other} {rect}");
                }
                HudRect zone = row[0].Rect, combat = LiveHud.CornerSquare(LiveHudRole.CombatToggle, metrics, vitals).Value;
                HudRect pull = LiveHud.CornerSquare(LiveHudRole.Pull, metrics, vitals).Value, resist = LiveHud.CornerSquare(LiveHudRole.Resist, metrics, vitals).Value;
                HudRect rest = LiveHud.CornerSquare(LiveHudRole.Rest, metrics, vitals).Value;
                // the pull button in the resist button's column, its drawn rows right on the resist button's (as those stand on the combat toggle), clear of
                // the vitals, the chips and the screen's edges; the pick is per opaque pixel, so its empty top takes no clicks
                HudRect pullArt = LiveHud.DrawnPart(LiveHudRole.Pull, pull), resistArt = LiveHud.DrawnPart(LiveHudRole.Resist, resist);
                Assert.True(pull.Left == resist.Left && pull.Width == resist.Width && MathF.Abs(pullArt.Bottom - resistArt.Top) < 0.01f && MathF.Abs(resistArt.Bottom - resist.Bottom) < 0.01f, $"{at}: pull {pullArt} not on resist {resistArt}");
                Assert.True(MathF.Abs(resistArt.Bottom - combat.Top) < 0.01f && pullArt.Height == resistArt.Height && pullArt.Height < pull.Height, $"{at}: {pullArt} {resistArt} {combat}");
                Assert.True(Inside(pullArt, new HudRect(0, 0, w, h)), $"{at}: pull {pullArt} off the screen");
                foreach ((string other, HudRect rect) in others.Where(o => o.Name is "doll" or "health" or "mood" or "stamina" || o.Name.StartsWith("chip") || o.Name.StartsWith("cell") || o.Name.EndsWith("hand")))
                    Assert.False(Overlaps(pullArt, rect), $"{at}: pull {pullArt} over {other} {rect}");
                if (vitals.Vitals)
                {
                    // the full vitals as before, standing the gap over the pull button's drawn top instead of the resist button's square: tg leaves the top 17
                    // of the resist button's 32 rows empty and the pull button's 15 drawn rows fill 15 of them, so the stack stands 2 of the group's tg pixels lower
                    float vgap = MathF.Round(UiTokens.VitalsMargin * UiTokens.VitalsUnit(metrics));
                    float offset = vitals.Stamina.Bottom - MathF.Floor(resist.Top - vgap), expected = resist.Height * 2f / 32f;
                    Assert.True(vitals.Stamina.Bottom == MathF.Floor(pullArt.Top - vgap) && offset >= MathF.Floor(expected) && offset <= MathF.Ceiling(expected), $"{at}: the vitals {vitals.Stack} moved by {offset}, not {expected}");
                    Assert.False(Overlaps(vitals.Stamina, pullArt) || Overlaps(vitals.Stamina, resistArt), $"{at}: {vitals.Stamina} over the buttons");
                    Assert.True(vitals.Doll.Right == w && vitals.Health.Top == vitals.Doll.Bottom + vgap && vitals.Mood.Top == vitals.Health.Bottom + vgap && vitals.Stamina.Top == vitals.Mood.Bottom + vgap, $"{at}: {vitals}");
                }
                if (zone.Bottom != MathF.Floor(combat.Bottom))
                    continue; // over the hands' row, where the group's first row has no room left of the rest and run/walk buttons
                inGroup++;
                // snug: a gap left of the rest and run/walk buttons' column
                float groupGap = MathF.Round(UiTokens.VitalsMargin * UiTokens.CornerUnit(metrics) * LiveHud.BandUnit(metrics) / UiTokens.BarUnit(metrics));
                Assert.True(zone.Right <= rest.Left && zone.Right >= rest.Left - groupGap - 1f && row.All(p => p.Rect.Bottom <= zone.Bottom && p.Rect.Top >= zone.Top), $"{at}: the Tab row {zone} not snug left of the rest button {rest}");
                List<HudRect> drawn = FirstRow.Concat(TabRow).Select(r => LiveHud.DrawnPart(r, LiveHud.CornerSquare(r, metrics, vitals).Value)).ToList();
                TabInventoryLayout inventory = TabInventory.Layout(metrics, LiveHud.Hands(metrics, true, false, vitals, tab: true), vitals, drawn);
                if (inventory.Column.Height <= 0)
                    continue;
                foreach ((string name, HudRect part) in row)
                    Assert.False(Overlaps(inventory.Column, part), $"{at}: the storage column {inventory.Column} over {name} {part}");
                if (w == 1600 && element == 1f && percent == 100)
                {
                    // the reference screen: the column reaches the gap over the group's second row or the bottom row's top line, whichever is higher
                    seen1600++;
                    HandsLayout hands = LiveHud.Hands(metrics, true, false, vitals, tab: true);
                    float gap = MathF.Round(UiTokens.ChatRowGap * UiTokens.Unit(metrics));
                    float rowTop = MathF.Floor(hands.Hotbar.Bottom - MathF.Round(UiTokens.HandActive * hands.Unit));
                    Assert.True(inventory.Column.Bottom >= MathF.Floor(Math.Min(rowTop, rest.Top) - gap), $"{at}: the storage column {inventory.Column} cut short");
                }
            }
        }
        Assert.True(inGroup > 0 && seen1600 > 0, $"{inGroup} {seen1600}");
    }

    // ui-overhaul.md section 10: with the belt hotbar's server (HudMetrics.BeltHotbar) the bottom row is its ten cells between the hands, split or
    // together, with or without tg's storage slots at its ends (DV780); on the three common screens at every HUD scale and every element's own scale
    // its cells, boxes and end slots stand on the screen, clear of each other, of the bottom-right group's buttons, the vitals, the chips' places
    // and the Tab row, which keeps clear of the row's right end
    [Fact]
    public void TheBeltHotbarsRowStandsClearOfTheGroupTheVitalsAndTheTabRowAtEveryScale()
    {
        int checkedRows = 0;
        foreach ((int w, int h) in new[] { (1280, 720), (1600, 900), (1920, 1080) })
        foreach (float element in new[] { 0.5f, 1f, 1.5f, 2f })
        for (int percent = PlayOptions.MinUiScale; percent <= PlayOptions.MaxUiScale; percent += 5)
        {
            foreach (HudMetrics plain in new[]
            {
                new HudMetrics(w, h, percent / 100f) { BarScale = element }, new HudMetrics(w, h, percent / 100f) { VitalsScale = element },
                new HudMetrics(w, h, percent / 100f) { CornerScale = element }, new HudMetrics(w, h, percent / 100f) { AlertsScale = element },
            })
            {
                HudMetrics metrics = plain with { BeltHotbar = true };
                string at = $"{metrics}";
                LiveHudLayout vitals = LiveHud.Layout(metrics, human: true);
                var others = new List<(string Name, HudRect Rect)> { ("doll", vitals.Doll), ("health", vitals.Health), ("mood", vitals.Mood), ("stamina", vitals.Stamina) };
                others.AddRange(FirstRow.Concat(TabRow).Select(r => (r.ToString(), LiveHud.DrawnPart(r, LiveHud.CornerSquare(r, metrics, vitals).Value))));
                others.AddRange(LiveHud.AlertStack(metrics, LiveHud.MaxChips, vitals).Select((c, i) => ($"chip {i}", c)));
                foreach ((bool l, bool r) in new[] { (true, false), (false, true), (true, true) })
                foreach (HandsArrangement arrangement in new[] { HandsArrangement.Split, HandsArrangement.Together })
                foreach (bool ends in new[] { false, true })
                {
                    HandsLayout row = LiveHud.Hands(metrics, l, r, vitals, tab: true, arrangement: arrangement, storageEnds: ends);
                    Assert.True(row.Belt && row.StorageEnds == ends, at);
                    var parts = new List<(string Name, HudRect Rect)> { ("left hand", row.Left), ("right hand", row.Right) };
                    parts.AddRange(Enumerable.Range(1, HotbarMessage.CellCount).Select(c => ($"cell {c}", LiveHud.BarCell(row, c))));
                    parts.AddRange(LiveHud.StorageLeft.Concat(LiveHud.StorageRight).Select(s => ($"end slot {s}", LiveHud.RowStorageCell(row, s))).Where(p => p.Item2.Width > 0));
                    Assert.Equal(ends ? 15 : 12, parts.Count); // two boxes, ten cells and the backpack, belt and suit storage
                    checkedRows++;
                    for (int i = 0; i < parts.Count; i++)
                    {
                        Assert.True(Inside(parts[i].Rect, new HudRect(0, 0, w, h)), $"{at}, {arrangement}, ends {ends}: {parts[i].Name} {parts[i].Rect} off the screen");
                        for (int j = i + 1; j < parts.Count; j++)
                            Assert.False(Overlaps(parts[i].Rect, parts[j].Rect), $"{at}, {arrangement}, ends {ends}: {parts[i].Name} {parts[i].Rect} over {parts[j].Name} {parts[j].Rect}");
                        foreach ((string other, HudRect rect) in others)
                            Assert.False(Overlaps(parts[i].Rect, rect), $"{at}, {arrangement}, ends {ends}: {parts[i].Name} {parts[i].Rect} over {other} {rect}");
                    }
                }
            }
        }
        Assert.True(checkedRows > 0);
    }
}

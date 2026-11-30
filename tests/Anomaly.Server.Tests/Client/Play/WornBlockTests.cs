using System.Collections.Generic;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>DV789: the worn tab at the bottom left and the block of tg's clothing slots it opens (<see cref="WornBlock"/>).</summary>
public class WornBlockTests
{
    private static readonly (int W, int H)[] Screens = { (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1080), (2560, 1440), (3840, 2160) };
    private static readonly int[] HudScales = { 100, 125, 150, 175, 200, 250, 300 };
    private static readonly float[] BarScales = { 0.5f, 1f, 1.25f, 2f };

    private static IEnumerable<HudMetrics> AllMetrics()
        => from s in Screens from u in HudScales from b in BarScales select new HudMetrics(s.W, s.H, u / 100f) { BarScale = b };

    private static bool Over(HudRect a, HudRect b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    private static bool OnScreen(HudRect r, in HudMetrics m) => r.Left >= 0f && r.Top >= 0f && r.Right <= m.Width && r.Bottom <= m.Height;

    // from 100 to 300 percent: the tab and the open block on the screen, clear of the hands' row in every arrangement, of the top-left action row and
    // of the bottom-right vitals and buttons
    [Fact]
    public void TheTabAndTheOpenBlockFitAtEveryScale()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            (HudRect tab, HudRect block, float cell, float gap, _) = WornBlock.Places(metrics, open: true);
            Assert.True(OnScreen(tab, metrics) && OnScreen(block, metrics), $"{metrics}: {tab} {block}");
            Assert.True(block.Bottom <= tab.Top && block.Left == tab.Left, $"{metrics}: the block above the tab");
            Assert.Equal(LiveHud.BarCell(LiveHud.Hands(metrics, true, false), 1).Width, tab.Width);
            Assert.InRange(cell, tab.Width * 0.4f, tab.Width); // the block's cells are the bar's, smaller only where the room is short
            var row = new List<HudRect>();
            foreach (HandsArrangement arrangement in Enum.GetValues<HandsArrangement>())
            {
                foreach (bool storage in new[] { false, true })
                {
                    HandsLayout hands = LiveHud.Hands(metrics, true, false, arrangement: arrangement, storageEnds: storage);
                    row.AddRange(new[] { hands.Left, hands.Right, LiveHud.BarCell(hands, 1) });
                    foreach (uint slot in LiveHud.StorageLeft)
                        row.Add(LiveHud.RowStorageCell(hands, slot));
                }
            }
            float u = UiTokens.ActionsUnit(metrics), actionCell = MathF.Round(UiTokens.HotbarSlot * u);
            row.AddRange(ActionsMenu.Row(actionCell, u));
            LiveHudLayout vitals = LiveHud.Layout(metrics, human: true);
            foreach (HudRect other in new List<HudRect>(row) { vitals.Doll, vitals.Health, vitals.Mood, vitals.Stamina })
            {
                Assert.False(Over(tab, other), $"{metrics}: the tab {tab} over {other}");
                Assert.False(Over(block, other), $"{metrics}: the block {block} over {other}");
            }
        }
    }

    [Fact]
    public void TheBlockHoldsTgsClothingSlotsInTgsArrangementAndNothingWhileClosed()
    {
        var metrics = new HudMetrics(1920, 1080, PlayOptions.DefaultUiScale / 100f) { BarScale = 1.25f };
        (HudRect _, HudRect block, float cell, float gap, _) = WornBlock.Places(metrics, open: true);
        var cells = new List<HudRect>();
        foreach ((uint slot, int column, int row) in WornBlock.Cells)
        {
            HudRect at = WornBlock.CellOf(block, cell, gap, slot);
            Assert.Equal(new HudRect(block.Left + column * (cell + gap), block.Top + row * (cell + gap), cell, cell), at);
            Assert.True(at.Right <= block.Right && at.Bottom <= block.Bottom);
            Assert.DoesNotContain(cells, c => Over(c, at));
            cells.Add(at);
        }
        Assert.Equal(default, WornBlock.CellOf(block, cell, gap, 1u << 10)); // the backpack is not a clothing slot
        (HudRect tab, HudRect closed, float none, _, _) = WornBlock.Places(metrics, open: false);
        Assert.True(tab.Width > 0f);
        Assert.Equal(default, closed);
        Assert.Equal(default, WornBlock.CellOf(closed, none, gap, 1u << 5));
    }

    [Fact]
    public void TheOptionsRoundTripAndWriteNothingAtTheirDefaults()
    {
        Assert.DoesNotContain("hud.worn", new PlayOptions().ToText());
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse("hud.worn_tab=on\nhud.worn_open=on\n", errors);
        Assert.Empty(errors);
        Assert.True(options.Hud.WornTab && options.Hud.WornOpen);
        Assert.Equal(options.ToText(), PlayOptions.Parse(options.ToText(), errors).ToText());
        // the tab turned off with its block left open writes no line: every option off, no hud. line
        options.Hud.WornTab = false;
        Assert.DoesNotContain("hud.", options.ToText());
        PlayOptions.Parse("hud.worn_tab=yes\nhud.worn_open=1\n", errors);
        Assert.Equal(2, errors.Count);
    }
}

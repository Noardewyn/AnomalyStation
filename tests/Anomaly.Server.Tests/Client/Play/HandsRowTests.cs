using System.Collections.Generic;
using System.Linq;
using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md section 10: the hands' row as tg lays its bottom bar out round the hands
/// (__DEFINES/hud.dm:219-226): suit storage, the ID, the belt and the back left of the two hand boxes, the left and the right pocket right of them;
/// DV780's hands option only sizes the other hand's box (<see cref="LiveHud.Hands"/>).
/// </summary>
public class HandsRowTests
{
    private static readonly (int W, int H)[] Screens = { (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1080), (2560, 1440), (3840, 2160) };
    private static readonly float[] HudScales = { 1f, 1.5f, 2f, 3f };
    private static readonly float[] BarScales = { 0.5f, 1f, 1.25f, 2f };

    private static IEnumerable<HudMetrics> AllMetrics()
        => from s in Screens from u in HudScales from b in BarScales select new HudMetrics(s.W, s.H, u) { BarScale = b };

    private static List<HudRect> Pieces(in HandsLayout row)
    {
        var pieces = new List<HudRect> { row.Left, row.Right };
        for (int cell = 1; cell <= LiveHud.BarCells; cell++)
            pieces.Add(LiveHud.BarCell(row, cell));
        return pieces;
    }

    private static bool Over(HudRect a, HudRect b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    [Fact]
    public void TheBoxesStandTogetherOnTheScreensMiddleWithTgsFourSlotsLeftAndThePocketsRight()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            foreach (HandsArrangement arrangement in Enum.GetValues<HandsArrangement>())
            {
                HandsLayout row = LiveHud.Hands(metrics, true, false, arrangement: arrangement);
                Assert.True(row.Left.Right < row.Right.Left);
                Assert.InRange((row.Left.Right + row.Right.Left) / 2f, metrics.Width / 2f - 1f, metrics.Width / 2f + 1f);
                Assert.Equal(LiveHud.BarLeftCells, row.SplitAt);
                for (int cell = 1; cell <= LiveHud.BarCells; cell++)
                {
                    HudRect rect = LiveHud.BarCell(row, cell);
                    if (cell <= LiveHud.BarLeftCells)
                        Assert.True(rect.Right <= row.Left.Left, $"{metrics}: cell {cell} {rect} not left of {row.Left}");
                    else
                        Assert.True(rect.Left >= row.Right.Right, $"{metrics}: cell {cell} {rect} not right of {row.Right}");
                    if (cell > 1)
                        Assert.True(rect.Left >= LiveHud.BarCell(row, cell - 1).Right);
                    Assert.Equal(row.Hotbar.Bottom, rect.Bottom); // on the bar's bottom line
                }
                Assert.Equal(row.Hotbar.Left, LiveHud.BarCell(row, 1).Left);
                Assert.Equal(row.Hotbar.Right, LiveHud.BarCell(row, LiveHud.BarCells).Right);
            }
        }
    }

    [Fact]
    public void TheCellsAreTgsSlotsInTgsOrderLeftToRight()
    {
        // suit storage (ui_sstore1), ID (ui_id), belt (ui_belt), back (ui_back), left pocket (ui_storage1), right pocket (ui_storage2)
        uint[] order = { 1u << 14, 1u << 8, 1u << 9, 1u << 10, 1u << 15, 1u << 16 };
        HandsLayout row = LiveHud.Hands(new HudMetrics(1920, 1080, 1f), true, false);
        float last = float.NegativeInfinity;
        foreach (uint slot in order)
        {
            HudRect cell = LiveHud.BarCell(row, LiveHud.BarCellOfSlot(slot));
            Assert.True(cell.Left > last);
            last = cell.Left;
        }
        Assert.Equal(6, LiveHud.BarCells);
        Assert.Equal(4, LiveHud.BarLeftCells);
    }

    [Fact]
    public void NoPieceOfTheRowCoversAnotherAndItStaysOnTheScreen()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            foreach (HandsArrangement arrangement in Enum.GetValues<HandsArrangement>())
            {
                List<HudRect> pieces = Pieces(LiveHud.Hands(metrics, true, false, arrangement: arrangement));
                Assert.Equal(2 + LiveHud.BarCells, pieces.Count);
                for (int i = 0; i < pieces.Count; i++)
                {
                    Assert.True(pieces[i].Left >= 0f && pieces[i].Right <= metrics.Width && pieces[i].Bottom <= metrics.Height, $"{metrics}: {pieces[i]} off the screen");
                    for (int j = i + 1; j < pieces.Count; j++)
                        Assert.False(Over(pieces[i], pieces[j]), $"{metrics} {arrangement}: {pieces[i]} over {pieces[j]}");
                }
            }
        }
    }

    // a swap moves neither the cells nor the boxes' facing edges
    [Fact]
    public void ASwapMovesNothingButTheBoxSizes()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            foreach (HandsArrangement arrangement in Enum.GetValues<HandsArrangement>())
            {
                HandsLayout a = LiveHud.Hands(metrics, true, false, arrangement: arrangement);
                HandsLayout b = LiveHud.Hands(metrics, false, true, arrangement: arrangement);
                for (int cell = 1; cell <= LiveHud.BarCells; cell++)
                    Assert.Equal(LiveHud.BarCell(a, cell), LiveHud.BarCell(b, cell));
                Assert.Equal(a.Left.Right, b.Left.Right);
                Assert.Equal(a.Right.Left, b.Right.Left);
                Assert.Equal(a.Hotbar, b.Hotbar);
            }
        }
    }

    // the hands option sizes the other hand's box: upstream's step split, TogetherEmphasis of it together
    [Fact]
    public void TheHandsOptionOnlySizesTheOtherBox()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            HandsLayout split = LiveHud.Hands(metrics, true, false, arrangement: HandsArrangement.Split);
            HandsLayout together = LiveHud.Hands(metrics, true, false, arrangement: HandsArrangement.Together);
            float k = split.Unit;
            Assert.Equal(MathF.Round(UiTokens.HandActive * k), split.Left.Width);
            Assert.Equal(MathF.Round(UiTokens.HandInactive * k), split.Right.Width);
            Assert.Equal(MathF.Round((UiTokens.HandActive - (UiTokens.HandActive - UiTokens.HandInactive) * LiveHud.TogetherEmphasis) * k), together.Right.Width);
            Assert.Equal(split.Left, together.Left);
            Assert.Equal(split.Hotbar, together.Hotbar);
            Assert.Equal(split, LiveHud.Hands(metrics, true, false));
        }
    }

    // the row is at the bottom row's unit and as tall as the active box over its margin
    [Fact]
    public void TheRowStandsAtTheBottomAtTheBandUnit()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            HandsLayout row = LiveHud.Hands(metrics, true, false);
            float k = LiveHud.BandUnit(metrics);
            Assert.Equal(k, row.Unit);
            Assert.Equal(MathF.Round(metrics.Height - UiTokens.HotbarMargin * k), row.Hotbar.Bottom);
            Assert.Equal(row.Hotbar.Bottom, row.Left.Bottom);
            Assert.Equal(MathF.Round(UiTokens.HotbarSlot * k), LiveHud.BarCell(row, 1).Width);
        }
    }

    [Fact]
    public void TheOptionsRoundTripTheRetiredStorageSlotsLineIsReadAndRefuseOtherValues()
    {
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse("hud.hands=together\nhud.storage_slots=on\n", errors);
        Assert.Empty(errors);
        Assert.Equal(HandsArrangement.Together, options.Hud.Hands);
        Assert.True(options.Hud.StorageSlots); // the belt hotbar's row ends (the slot keys' bar always shows them)
        Assert.Contains("hud.storage_slots=on\n", options.ToText());
        Assert.DoesNotContain("storage_slots", PlayOptions.Parse("hud.hands=together\n", errors).ToText()); // off by default: no line
        PlayOptions back = PlayOptions.Parse(options.ToText(), errors);
        Assert.Empty(errors);
        Assert.Equal(options.ToText(), back.ToText());
        PlayOptions.Parse("hud.hands=both\nhud.storage_slots=yes\n", errors);
        Assert.Equal(2, errors.Count);
    }

    // DV782, DV791: the docked layout's row stands in the room the bar leaves, its hands side by side on the room's middle, whichever the server's mode
    // and with the belt cells shown or hidden
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void TheDockedRowStandsInTheRoomBesideTheBarInBothServerModes(bool beltHotbar, bool cellsShown)
    {
        foreach ((int width, int height) in Screens)
        foreach (float scale in HudScales)
        {
            var metrics = new HudMetrics(width, height, scale) { BeltHotbar = beltHotbar };
            var room = new HudRect(0f, 0f, width - 420f * Math.Min(1f, width / 1920f), height);
            HandsLayout row = LiveHud.Hands(metrics, true, false, arrangement: HandsArrangement.Together, storageEnds: beltHotbar, within: room, beltCells: cellsShown);
            string at = $"{width}x{height} at {scale}, belt hotbar {beltHotbar}, cells {cellsShown}";
            Assert.Equal(!cellsShown, row.Condensed);
            Assert.False(Over(row.Left, row.Right), at);
            Assert.InRange((row.Left.Right + row.Right.Left) / 2f - room.Width / 2f, -1f, 1f);
            List<HudRect> pieces = Pieces(row).Where(r => r.Width > 0f).ToList();
            Assert.All(pieces, r => Assert.True(r.Left >= room.Left && r.Right <= room.Right && r.Bottom <= height, $"{at}: {r} outside {room}"));
            for (int i = 0; i < pieces.Count; i++)
            for (int j = i + 1; j < pieces.Count; j++)
                Assert.False(Over(pieces[i], pieces[j]), $"{at}: {pieces[i]} over {pieces[j]}");
            // hidden, the row draws no bar cell of the first six; shown, it draws them (the belt hotbar's condensed cells are drawn by their own slots)
            Assert.Equal(cellsShown, pieces.Count > 2);
        }
    }
}

using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md section 12, slice 4A: the Tab inventory on the human HUD: the chat column, the character panel (the own sprite with tg's worn slots
/// round it), the sprite's clicks as the health doll's, the overlay closing on damage, and tg's inventory kept expanded.
/// </summary>
public class TabInventoryTests
{
    // tg's human HUD entries still drawn under Tab (hud/human.dm, __DEFINES/hud.dm): the bottom-right group (LiveHud.CornerSquare: the combat toggle, run/walk, pull; the Tab row of the zone
    // selector, the memories button, the area creator); with the reduced vitals tg's right status column and sleep button
    private static readonly LiveHudRole[] TgBottomRight =
    {
        LiveHudRole.CombatToggle, LiveHudRole.MoveIntent, LiveHudRole.Pull, LiveHudRole.ZoneSelector, LiveHudRole.Memories, LiveHudRole.AreaCreator,
        LiveHudRole.Resist, LiveHudRole.Rest, LiveHudRole.Crafting, LiveHudRole.Language,
    };

    private static readonly string[] TgStatus =
    {
        "EAST-1:28,CENTER-1:19", "EAST-1:28,CENTER:21", "EAST-1:2,CENTER:21", "EAST-1:28,CENTER-3:14", "EAST-1:28,CENTER+1:21", "EAST-1:28,CENTER-4:14",
        "EAST-1:28,SOUTH+1:41",
    };

    // tg's listed action buttons (action_group.dm ButtonNumberToScreenCoords: column c at WEST+c:(4 + 2 (c + 1)), row r at NORTH-r:-6, ten to a
    // row) and the palette under them (ui_action_palette_offset)
    private static IEnumerable<string> ActionButtons(int rows)
    {
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < 10; c++)
                yield return $"WEST+{c}:{4 + 2 * (c + 1)},NORTH{(r == 0 ? "+0" : "-" + r)}:-6";
        yield return $"WEST+0:23,NORTH-{rows}:5";
    }

    private static ScreenLocSpec Parse(string loc) => ScreenLoc.TryParse(loc, out ScreenLocSpec spec) ? spec : throw new ArgumentException(loc);

    private static HudRect Place(string loc, HudMetrics metrics) => ScreenLoc.Place(Parse(loc), metrics, 32, 32, 0, 0, out _);

    private static List<(string Name, HudRect Rect)> TgDrawn(HudMetrics metrics, LiveHudLayout vitals, int actionRows)
        => TgBottomRight.Select(role => (role.ToString(), LiveHud.DrawnPart(role, LiveHud.CornerSquare(role, metrics, vitals).Value)))
            .Concat((vitals.Vitals ? Array.Empty<string>() : TgStatus).Concat(ActionButtons(actionRows)).Select(loc => (loc, Place(loc, metrics)))).ToList();

    private static bool Overlaps(HudRect a, HudRect b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    private static bool Inside(HudRect inner, HudRect outer) => inner.Left >= outer.Left && inner.Right <= outer.Right && inner.Top >= outer.Top && inner.Bottom <= outer.Bottom;

    private static bool Whole(HudRect r) => r.Left == MathF.Round(r.Left) && r.Top == MathF.Round(r.Top) && r.Width == MathF.Round(r.Width) && r.Height == MathF.Round(r.Height);

    private static TabInventoryLayout Reference(int actionRows = 0)
    {
        var metrics = new HudMetrics(1920, 1080, 1f);
        LiveHudLayout vitals = LiveHud.Layout(metrics, human: true);
        return TabInventory.Layout(metrics, LiveHud.Hands(metrics, true, false, tab: true), vitals, TgDrawn(metrics, vitals, actionRows).Select(t => t.Rect).ToList());
    }

    [Fact]
    public void AtTheReferenceSizeTheChatColumnTheSpriteAndTheTwelveCellsAreWhereTheDesignPutsThem()
    {
        TabInventoryLayout tab = Reference(actionRows: 1);
        // the chat column: the left 28 % (538 of 1920), from 8 under tg's action buttons (the first row and the palette button under it, its bottom at
        // 133) to 8 over the bottom row's top line (the active hand box's top, 992)
        Assert.Equal(new HudRect(0, 141, 538, 843), tab.Chat);
        // the panel centred in the middle column (538 to 1229) between the same lines, at 1.5 times the bar's size: the sprite at 9 screen pixels per
        // tg pixel (288 across) ...
        Assert.Equal(9, tab.SpriteScale);
        Assert.Equal(new HudRect(739, 490, 288, 288), tab.Sprite);
        Assert.Equal(1.5f, tab.CellUnit);
        // ... and the cells at 1.5 times the bar's (72), side by side and 9 from the sprite: above it the ears, the head and the eyes, under them the
        // mask and the neck; left of it the suit, the uniform and the gloves; right of it the back, suit storage and the belt; under it the shoes
        HudRect[] expected =
        {
            new(775, 265, 72, 72), new(847, 265, 72, 72), new(919, 265, 72, 72), // ears, head, eyes
            new(847, 337, 72, 72), new(847, 409, 72, 72), // mask, neck
            new(658, 526, 72, 72), new(658, 598, 72, 72), new(658, 670, 72, 72), // suit, uniform, gloves
            new(1036, 526, 72, 72), new(1036, 598, 72, 72), new(1036, 670, 72, 72), // back, suit storage, belt
            new(847, 787, 72, 72), // shoes
        };
        Assert.Equal(expected, tab.Cells);
        // the see-through backing behind them, 6 round the sprite and the cells
        Assert.Equal(new HudRect(652, 259, 462, 606), tab.Backing);
        // with no action buttons the chat and the panel stand where they do with one row (under the palette button's place), so they do not jump when
        // the first button comes; a second row (the palette under it) moves the chat's top down
        TabInventoryLayout none = Reference(actionRows: 0), two = Reference(actionRows: 2);
        Assert.Equal((tab.Chat, tab.Sprite), (none.Chat, none.Sprite));
        Assert.Equal(tab.Cells, none.Cells);
        Assert.True(two.Chat.Top > tab.Chat.Top && two.Chat.Bottom == tab.Chat.Bottom, $"{two.Chat}");
    }

    [Fact]
    public void EachWornSlotHasItsCellAndThePocketsAndTheIdSlotStayBarCells()
    {
        // tg's ITEM_SLOT_* bits in the panel's order
        uint[] order = { 1u << 4, 1u << 6, 1u << 3, 1u << 5, 1u << 12, 1u << 0, 1u << 1, 1u << 2, 1u << 10, 1u << 14, 1u << 9, 1u << 7 };
        for (int i = 0; i < order.Length; i++)
        {
            Assert.Equal(i, TabInventory.CellOf(order[i]));
        }
        // ui-overhaul.md section 10: the back, suit storage and the belt are also the bar's cells 4, 1 and 3 (shown in both places; a strip
        // target's panel places them by the same arrangement); the others are no bar cell
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0, 0, 4, 1, 3, 0 }, order.Select(s => LiveHud.BarCellOfSlot(s)));
        Assert.Equal(TabInventory.CellCount, order.Length);
        // the pockets and the ID slot are the bar's cells 5, 6 and 2, never in the panel
        foreach ((uint slot, int cell) in new[] { (1u << 15, 5), (1u << 16, 6), (1u << 8, 2) })
        {
            Assert.Equal(-1, TabInventory.CellOf(slot));
            Assert.Equal(cell, LiveHud.BarCellOfSlot(slot));
        }
        Assert.Equal(-1, TabInventory.CellOf(0));
        Assert.Equal(-1, TabInventory.CellOf(1u << 11)); // a slot the panel has no cell for (tg's ITEM_SLOT_DEX_STORAGE) is drawn nowhere
        // under Tab only, on the human HUD; on another HUD a slot keeps tg's place, always drawn
        Assert.False(LiveHud.Shown(LiveHud.Placed(LiveHudRole.WornSlot, humanHud: true), cursorMode: false));
        Assert.True(LiveHud.Shown(LiveHud.Placed(LiveHudRole.WornSlot, humanHud: true), cursorMode: true));
        Assert.Equal(LiveHudRole.Tg, LiveHud.Placed(LiveHudRole.WornSlot, humanHud: false));
        Assert.True(LiveHud.Shown(LiveHud.Placed(LiveHudRole.WornSlot, humanHud: false), cursorMode: false));
        // a worn slot's cell: none without the panel (first person) or for a slot it has no cell for
        TabInventoryLayout tab = Reference();
        Assert.Equal(tab.Cells[11], tab.CellAt(TabInventory.CellOf(1u << 7)));
        Assert.Equal(default, tab.CellAt(-1));
        Assert.Equal(default, default(TabInventoryLayout).CellAt(0));
    }

    [Theory]
    [MemberData(nameof(LiveHudTests.HandScreens), MemberType = typeof(LiveHudTests))]
    public void UnderTabTheChatAndThePanelAreOnTheScreenAtWholePixelsAndClearOfEverythingElse(int width, int height, float scale)
    {
        var metrics = new HudMetrics(width, height, scale);
        var screen = new HudRect(0, 0, width, height);
        LiveHudLayout vitals = LiveHud.Layout(metrics, human: true);
        float u = UiTokens.Unit(metrics);
        List<HudRect> anyChip = Enumerable.Range(0, LiveHud.MaxChips + 1).SelectMany(n => LiveHud.AlertStack(metrics, n, vitals)).Distinct().ToList();
        float split = MathF.Round(UiTokens.OverlayLeftShare * width), end = MathF.Round(UiTokens.OverlayRightShare * width);
        foreach (int actionRows in new[] { 0, 1, 2 })
        {
            List<(string Name, HudRect Rect)> tg = TgDrawn(metrics, vitals, actionRows);
            TabInventoryLayout layout = default;
            foreach ((bool leftActive, bool rightActive) in new[] { (true, false), (false, true), (false, false) })
            {
                HandsLayout hands = LiveHud.Hands(metrics, leftActive, rightActive, vitals, 300f * u, tab: true);
                string at = $"{width}x{height} at {scale}, {actionRows} action rows, active {(leftActive ? "left" : rightActive ? "right" : "neither")}";
                TabInventoryLayout tab = TabInventory.Layout(metrics, hands, vitals, tg.Select(t => t.Rect).ToList());
                // nothing of it moves with a swap of hands
                if (layout.Cells != null)
                {
                    Assert.Equal(layout.Chat, tab.Chat);
                    Assert.Equal(layout.Sprite, tab.Sprite);
                    Assert.Equal(layout.Cells, tab.Cells);
                }
                layout = tab;
                Assert.True(tab.Shown, $"{at}: the panel left out");
                Assert.True(tab.Chat.Width > 0 && tab.Chat.Height > 0, $"{at}: no chat column");
                // the chat at the left edge, 28 % wide; the panel in the middle column
                Assert.Equal(0f, tab.Chat.Left);
                Assert.Equal(split, tab.Chat.Right);
                var ours = new List<(string Name, HudRect Rect)> { ("chat", tab.Chat), ("sprite", tab.Sprite) };
                ours.AddRange(tab.Cells.Select((c, i) => ($"cell {i}", c)));
                foreach ((string name, HudRect rect) in ours.Skip(1))
                    Assert.True(rect.Left >= split && rect.Right <= end, $"{at}: {name} {rect} out of the middle column {split}..{end}");
                // the sprite a whole number of screen pixels per tg pixel; the cells square, at 1.5 times the bar's size unless the sprite is at 1 already
                Assert.True(tab.SpriteScale >= 1 && tab.Sprite.Width == 32 * tab.SpriteScale && tab.Sprite.Height == tab.Sprite.Width, $"{at}: sprite {tab.Sprite} at {tab.SpriteScale}");
                float bar = MathF.Round(LiveHud.BarCell(hands, 1).Width * UiTokens.TabPanelGrowth);
                foreach (HudRect cell in tab.Cells)
                {
                    // (where the bar's own cells are smaller than the least the panel shrinks to, a 4:3 screen at the largest scales, they are the bar's)
                    Assert.True(cell.Width == cell.Height && cell.Width >= Math.Min(bar, UiTokens.TabCellMinPixels) && cell.Width <= bar, $"{at}: cell {cell}");
                    // smaller with the sprite, in proportion (below a sprite of 1 the cells alone)
                    int natural = Math.Max(1, (int)Math.Round(UiTokens.TabSpritePixels * UiTokens.TabPanelGrowth * UiTokens.Unit(metrics), MidpointRounding.AwayFromZero));
                    Assert.True(tab.SpriteScale == 1 || cell.Width == Math.Max(UiTokens.TabCellMinPixels, MathF.Round(bar * tab.SpriteScale / natural)), $"{at}: cell {cell} at sprite {tab.SpriteScale}");
                }
                // the bar, the hands, the vitals and every chip's place, ours too
                ours.AddRange(new[] { ("left hand", hands.Left), ("right hand", hands.Right), ("hotbar", hands.Hotbar), ("doll", vitals.Doll) });
                if (vitals.Vitals)
                    ours.AddRange(new[] { ("health", vitals.Health), ("mood", vitals.Mood), ("stamina", vitals.Stamina) });
                ours.AddRange(Enumerable.Range(1, LiveHud.BarCells).Select(c => ($"bar cell {c}", LiveHud.BarCell(hands, c))));
                foreach ((string name, HudRect rect) in ours.Take(2 + TabInventory.CellCount))
                {
                    Assert.True(Inside(rect, screen) && Whole(rect), $"{at}: {name} {rect} off the screen or not at whole pixels");
                    foreach ((string loc, HudRect tgRect) in tg)
                        Assert.False(Overlaps(rect, tgRect), $"{at}: {name} {rect} over tg's {loc} {tgRect}");
                    foreach (HudRect chip in anyChip)
                        Assert.False(Overlaps(rect, chip), $"{at}: {name} {rect} over chip {chip}");
                }
                for (int i = 0; i < 2 + TabInventory.CellCount; i++)
                    for (int j = i + 1; j < ours.Count; j++)
                        Assert.False(Overlaps(ours[i].Rect, ours[j].Rect), $"{at}: {ours[i].Name} {ours[i].Rect} over {ours[j].Name} {ours[j].Rect}");
                // first person: nothing of it (no docked chat; the slots are not drawn: LiveHud.Shown)
                Assert.Null(TabInventory.ChatDock(false, true, tab));
                Assert.Equal(tab.Chat, TabInventory.ChatDock(true, true, tab));
                Assert.Null(TabInventory.ChatDock(true, false, tab)); // another HUD: the chat stays where it is
            }
        }
    }

    public static IEnumerable<object[]> PortraitScreens()
    {
        foreach ((int w, int h) in new[] { (640, 990), (600, 1024), (720, 1280), (768, 1024), (800, 1280), (900, 1600), (1080, 1920) })
        {
            for (int percent = 50; percent <= 300; percent += 5)
                yield return new object[] { w, h, percent / 100f };
        }
    }

    // On a portrait screen the chips left of the vitals reach into the left columns: whatever of the Tab inventory is laid out there (the chat column,
    // or none where nothing is left for it; the panel, or none) is on the screen at whole pixels and clear of the vitals, every place a chip can take
    // (twelve chips), tg's entries still drawn, the bottom row and each other.
    [Theory]
    [MemberData(nameof(PortraitScreens))]
    public void OnAPortraitScreenTheChatAndThePanelKeepClearOfTheVitalsAndEveryChip(int width, int height, float scale)
    {
        var metrics = new HudMetrics(width, height, scale);
        var screen = new HudRect(0, 0, width, height);
        LiveHudLayout vitals = LiveHud.Layout(metrics, human: true);
        List<HudRect> anyChip = Enumerable.Range(0, LiveHud.MaxChips + 1).SelectMany(n => LiveHud.AlertStack(metrics, n, vitals)).Distinct().ToList();
        var others = anyChip.Select((c, i) => ($"chip place {i}", c)).ToList();
        others.Add(("doll", vitals.Doll));
        if (vitals.Vitals)
            others.AddRange(new[] { ("health", vitals.Health), ("mood", vitals.Mood) });
        foreach (int actionRows in new[] { 0, 1, 2 })
        {
            List<(string Name, HudRect Rect)> tg = TgDrawn(metrics, vitals, actionRows);
            HandsLayout hands = LiveHud.Hands(metrics, true, false, vitals, tab: true);
            TabInventoryLayout tab = TabInventory.Layout(metrics, hands, vitals, tg.Select(t => t.Rect).ToList());
            string at = $"{width}x{height} at {scale}, {actionRows} action rows";
            var ours = new List<(string Name, HudRect Rect)>();
            if (tab.Chat.Width > 0 || tab.Chat.Height > 0)
            {
                Assert.True(tab.Chat.Width > 0 && tab.Chat.Height > 0, $"{at}: chat {tab.Chat}");
                ours.Add(("chat", tab.Chat));
                Assert.Equal(tab.Chat, TabInventory.ChatDock(true, true, tab));
            }
            else
                Assert.Null(TabInventory.ChatDock(true, true, tab)); // no room: the chat stays at its own place
            if (tab.Shown)
                ours.AddRange(tab.Cells.Select((c, i) => ($"cell {i}", c)).Prepend(("sprite", tab.Sprite)));
            var row = new[] { ("left hand", hands.Left), ("right hand", hands.Right), ("hotbar", hands.Hotbar) };
            foreach ((string name, HudRect rect) in ours)
            {
                Assert.True(Inside(rect, screen) && Whole(rect), $"{at}: {name} {rect}");
                foreach ((string other, HudRect o) in others.Concat(tg).Concat(row))
                    Assert.False(Overlaps(rect, o), $"{at}: {name} {rect} over {other} {o}");
            }
            for (int i = 0; i < ours.Count; i++)
                for (int j = i + 1; j < ours.Count; j++)
                    Assert.False(Overlaps(ours[i].Rect, ours[j].Rect), $"{at}: {ours[i].Name} {ours[i].Rect} over {ours[j].Name} {ours[j].Rect}");
        }
    }

    [Fact]
    public void OnTheTestersPortraitScreenTheChatKeepsClearOfTheChipLeftOfTheVitals()
    {
        // the tester's 640 x 990 and other portrait screens at large scales, no action buttons: wherever one of the twelve chips' places stands over
        // the chat column's right edge (28 % of the width), the docked chat keeps clear of every chip, docked under it the full 28 % wide where the
        // column has room; at least one such screen is checked
        int seen = 0;
        foreach ((int w, int h) in new[] { (640, 990), (600, 960), (720, 1280), (768, 1024) })
        for (int percent = 150; percent <= PlayOptions.MaxUiScale; percent += 5)
        {
            var metrics = new HudMetrics(w, h, percent / 100f);
            float split = MathF.Round(UiTokens.OverlayLeftShare * w);
            LiveHudLayout vitals = LiveHud.Layout(metrics, human: true);
            List<HudRect> chips = LiveHud.AlertStack(metrics, LiveHud.MaxChips, vitals);
            if (!chips.Any(c => c.Left < split && c.Right > split))
                continue;
            seen++;
            TabInventoryLayout tab = TabInventory.Layout(metrics, LiveHud.Hands(metrics, true, false, vitals, tab: true), vitals, TgDrawn(metrics, vitals, 0).Select(t => t.Rect).ToList());
            foreach (HudRect c in chips)
                Assert.False(Overlaps(tab.Chat, c), $"{w}x{h} at {percent} %: chat {tab.Chat} over chip {c}");
            Assert.True(tab.Chat.Height <= 0 || tab.Chat.Right == split, $"{w}x{h} at {percent} %: {tab.Chat}");
        }
        Assert.True(seen > 0);
    }

    [Fact]
    public void TabOnlyFreesTheCursorAndTheInventoryKeyOpensTheInventory()
    {
        // DV694: the default keys are two actions: Tab cursor mode, I the inventory
        KeyBindings keys = KeyBindings.Defaults();
        Assert.Equal(PlayAction.CursorMode, keys.ActionOfPress("Tab", false));
        Assert.Equal(PlayAction.Inventory, keys.ActionOfPress("I", false));
        // Tab from the view: the cursor free, no inventory overlay; Tab again: the view
        Assert.Equal((true, false), TabInventory.TabPressed(cursor: false, inventory: false));
        Assert.Equal((false, false), TabInventory.TabPressed(cursor: true, inventory: false));
        // Tab with the inventory open closes it too and returns to the view
        Assert.Equal((false, false), TabInventory.TabPressed(cursor: true, inventory: true));
        // I on the human HUD: the inventory with the cursor free, from the view or from Tab's cursor mode; I again: the view
        Assert.Equal((true, true), TabInventory.InventoryPressed(cursor: false, inventory: false, humanHud: true));
        Assert.Equal((true, true), TabInventory.InventoryPressed(cursor: true, inventory: false, humanHud: true));
        Assert.Equal((false, false), TabInventory.InventoryPressed(cursor: true, inventory: true, humanHud: true));
        // another HUD has no inventory overlay: its I does what Tab does, as before
        Assert.Equal((true, false), TabInventory.InventoryPressed(cursor: false, inventory: false, humanHud: false));
        Assert.Equal((false, false), TabInventory.InventoryPressed(cursor: true, inventory: false, humanHud: false));
    }

    [Fact]
    public void WhatTgOpensOpensTheInventoryAndAMachinesWindowOnlyFreesTheCursor()
    {
        // a container opened (or opened again), a strip window, a listed storage's window: the inventory with the cursor free, on the human HUD
        Assert.Equal((true, true), TabInventory.InventoryEvent(cursor: false, inventory: false, humanHud: true));
        Assert.Equal((true, true), TabInventory.InventoryEvent(cursor: true, inventory: false, humanHud: true));
        Assert.Equal((true, true), TabInventory.InventoryEvent(cursor: true, inventory: true, humanHud: true));
        Assert.Equal((false, false), TabInventory.InventoryEvent(cursor: false, inventory: false, humanHud: false)); // no overlay elsewhere
        // a machine's (or any tgui) window opening frees the cursor by itself (MouseOwner) and opens no inventory; its closing takes the cursor back
        var mouse = new MouseOwner();
        Assert.True(mouse.Windows(true) && mouse.CursorMode);
        bool inventory = false; // nothing in the window's path opens it
        Assert.False(TabInventory.CloseOnDamage(damaged: true, inventoryOpen: inventory, typing: false, pointerWindow: true));
        Assert.True(mouse.Windows(false) && !mouse.CursorMode);
    }

    [Fact]
    public void ThePanelStepsTheSpriteDownThenShrinksTheCellsWhereItDoesNotFitTheHeight()
    {
        // a low wide screen at a large scale: the sprite at less than its scale for the unit and the cells smaller with it, in proportion; below a
        // sprite of 1 the cells alone
        var seen = new HashSet<string>();
        foreach (object[] row in LiveHudTests.HandScreens())
        {
            var metrics = new HudMetrics((int)row[0], (int)row[1], (float)row[2]);
            HandsLayout hands = LiveHud.Hands(metrics, true, false, tab: true);
            TabInventoryLayout tab = TabInventory.Layout(metrics, hands, LiveHud.Layout(metrics, human: true), Array.Empty<HudRect>());
            int natural = Math.Max(1, (int)Math.Round(UiTokens.TabSpritePixels * UiTokens.TabPanelGrowth * UiTokens.Unit(metrics), MidpointRounding.AwayFromZero));
            Assert.True(tab.SpriteScale <= natural);
            if (tab.SpriteScale < natural)
                seen.Add("stepped");
            float full = MathF.Round(LiveHud.BarCell(hands, 1).Width * UiTokens.TabPanelGrowth);
            if (tab.SpriteScale > 1)
                Assert.Equal(Math.Max(UiTokens.TabCellMinPixels, MathF.Round(full * tab.SpriteScale / natural)), tab.Cells[0].Width);
            if (tab.Cells[0].Width < full)
                seen.Add("shrunk");
        }
        Assert.Contains("stepped", seen);
    }

    // a body seen from the front on tg's 32 x 32 square: the head rows 23 to 29 (columns 12 to 20), the chest rows 10 to 22 (12 to 20), the right arm
    // (the viewer's left) columns 8 to 11 and the left arm 21 to 24 on rows 12 to 22, the right leg columns 12 to 15 and the left leg 17 to 20 on rows
    // 1 to 9; everything else transparent
    private static AimZone[] Body()
    {
        var onTop = new AimZone[32 * 32];
        void Fill(int x0, int x1, int y0, int y1, AimZone zone)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    onTop[x - 1 + (y - 1) * 32] = zone;
        }
        Fill(12, 20, 23, 29, AimZone.Head);
        Fill(12, 20, 10, 22, AimZone.Chest);
        Fill(8, 11, 12, 22, AimZone.RightArm);
        Fill(21, 24, 12, 22, AimZone.LeftArm);
        Fill(12, 15, 1, 9, AimZone.RightLeg);
        Fill(17, 20, 1, 9, AimZone.LeftLeg);
        return onTop;
    }

    private sealed class Surface(List<HudDrawn> drawn) : IHudSurface
    {
        public void Collect(List<HudDrawn> bottomToTop) => bottomToTop.AddRange(drawn);
    }

    [Fact]
    public void APointOnTheSpriteIsThePartUnderItAndATransparentPixelIsNoClickOnIt()
    {
        AimZone[] body = Body();
        BodyZoneMap map = BodyZoneMap.Build(body, ByondDir.South);
        var picture = new Raster(32, 32);
        for (int y = 1; y <= 32; y++)
            for (int x = 1; x <= 32; x++)
                picture.Pixels[((32 - y) * 32 + x - 1) * 4 + 3] = body[x - 1 + (y - 1) * 32] != AimZone.None ? (byte)255 : (byte)0;
        TabInventoryLayout tab = Reference();
        // as HudLayer reports it: the picture over the sprite's square (a 32 x 32 picture fills it)
        HudRect drawn = ScreenLoc.FitIcon(tab.Sprite, 32, 32, 0, 0);
        Assert.Equal(tab.Sprite, drawn);
        var picker = new HudPicker(new Surface(new List<HudDrawn> { new(TabInventory.SpriteId, drawn, picture, 0, 0) }));
        float k = tab.SpriteScale;
        PickHit At(int x, int y) => picker.PickScreen(drawn.Left + (x - 0.5f) * k, drawn.Top + (32 - y + 0.5f) * k);
        foreach ((int x, int y, AimZone zone) in new[]
        {
            (16, 28, AimZone.Head), (16, 26, AimZone.Eyes), (14, 26, AimZone.Eyes), (16, 24, AimZone.Mouth), (16, 18, AimZone.Chest), (16, 11, AimZone.Groin),
            (9, 15, AimZone.RightArm), (23, 15, AimZone.LeftArm), (13, 5, AimZone.RightLeg), (18, 5, AimZone.LeftLeg),
        })
        {
            PickHit hit = At(x, y);
            Assert.Equal(TabInventory.SpriteId, hit.Id);
            Assert.Equal(TargetKind.Screen, hit.Kind);
            Assert.Equal(((byte)x, (byte)y), (hit.IconX, hit.IconY));
            Assert.Equal(zone, map.At(hit.IconX, hit.IconY));
        }
        // between the legs, beside the head, over it: no click on the sprite
        foreach ((int x, int y) in new[] { (16, 5), (5, 28), (16, 31), (26, 15) })
            Assert.False(At(x, y).IsHit, $"{x},{y}");
        // the pointer's prompt names the part
        Assert.Equal("Eyes", TabInventory.PartName(map.At(16, 26)));
        Assert.Equal("Groin", TabInventory.PartName(map.At(16, 11)));
        Assert.Equal("Left arm", TabInventory.PartName(map.At(23, 15)));
        Assert.Equal("Right leg", TabInventory.PartName(map.At(13, 5)));
        Assert.Null(TabInventory.PartName(map.At(16, 5)));
    }

    [Fact]
    public void APictureLargerThanTheSquareIsPickedOnlyWhereItIsDrawnAtTheIconPixelShownThere()
    {
        // a 64 x 64 picture (a long held item, a big hat) with its icon square at (16, 16) from its lower left: the body in the square, and opaque
        // pixels all round it outside the square, which the panel cuts off when it draws the sprite
        AimZone[] body = Body();
        BodyZoneMap map = BodyZoneMap.Build(body, ByondDir.South);
        const int origin = 16, size = 64;
        var picture = new Raster(size, size);
        for (int fromBottom = 0; fromBottom < size; fromBottom++)
            for (int col = 0; col < size; col++)
            {
                int x = col - origin + 1, y = fromBottom - origin + 1; // tg's icon pixel
                bool inSquare = x is >= 1 and <= 32 && y is >= 1 and <= 32;
                bool opaque = inSquare ? body[x - 1 + (y - 1) * 32] != AimZone.None : true;
                picture.Pixels[((size - 1 - fromBottom) * size + col) * 4 + 3] = opaque ? (byte)255 : (byte)0;
            }
        Raster pick = TabInventory.SpritePick(picture, origin, origin);
        Assert.Equal((32, 32), (pick.Width, pick.Height));
        TabInventoryLayout tab = Reference();
        // reported as HudLayer reports it: the square alone, over the sprite's square
        var picker = new HudPicker(new Surface(new List<HudDrawn> { new(TabInventory.SpriteId, tab.Sprite, pick, 0, 0) }));
        float k = tab.SpriteScale;
        // the whole picture as drawn before the cut would stand at FitIcon's place, reaching 16 tg pixels past the square on each side
        HudRect whole = ScreenLoc.FitIcon(tab.Sprite, size, size, origin, origin);
        Assert.True(whole.Left < tab.Sprite.Left && whole.Right > tab.Sprite.Right);
        PickHit At(float x, float y) => picker.PickScreen(tab.Sprite.Left + (x - 0.5f) * k, tab.Sprite.Top + (32 - y + 0.5f) * k);
        // outside the square, on the picture's opaque pixels that are not drawn: no click on the sprite (left, right, above, below, a corner)
        foreach ((float x, float y) in new[] { (-3f, 15f), (36f, 15f), (16f, 35f), (16f, -2f), (-5f, -5f) })
            Assert.False(At(x, y).IsHit, $"{x},{y}");
        // inside it: the icon pixel drawn there and its zone, never one clamped to the square's edge
        foreach ((int x, int y, AimZone zone) in new[] { (16, 26, AimZone.Eyes), (16, 18, AimZone.Chest), (9, 15, AimZone.RightArm), (23, 15, AimZone.LeftArm), (18, 5, AimZone.LeftLeg) })
        {
            PickHit hit = At(x, y);
            Assert.Equal(TabInventory.SpriteId, hit.Id);
            Assert.Equal(((byte)x, (byte)y), (hit.IconX, hit.IconY));
            // (the pointer's prompt is named from this same hit's icon pixel: GameScene.HudTooltip reads the hover the picker gives)
            Assert.Equal(zone, map.At(hit.IconX, hit.IconY));
        }
        // a transparent pixel in the square stays no click, though the picture is opaque just outside it
        Assert.False(At(2, 30).IsHit);
        // a picture smaller than the square, or set off in it: the square's uncovered pixels are transparent
        var small = new Raster(8, 8);
        Array.Fill(small.Pixels, (byte)255);
        Raster smallPick = TabInventory.SpritePick(small, 0, 0);
        Assert.Equal(255, smallPick.Pixels[((32 - 1) * 32 + 0) * 4 + 3]); // icon pixel (1, 1)
        Assert.Equal(0, smallPick.Pixels[((32 - 9) * 32 + 0) * 4 + 3]); // icon pixel (1, 9): above the picture
        Assert.Null(TabInventory.SpritePick(null, 0, 0));
    }

    [Fact]
    public void AClickOnTheSpriteIsTheDollsAnItemUsedOnOneselfOrTheGraspOfTheLimb()
    {
        var sprite = new ClickTarget(TargetKind.Screen, TabInventory.SpriteId, 0, 0, 0, 16, 26);
        const long own = 99, doll = 40;
        // an item in the active hand: a click on the own mob aimed at the part clicked, the nine zones
        foreach (AimZone zone in new[] { AimZone.Head, AimZone.Eyes, AimZone.Mouth, AimZone.Chest, AimZone.Groin, AimZone.LeftArm, AimZone.RightArm, AimZone.LeftLeg, AimZone.RightLeg })
            Assert.Equal(new ClickTarget(TargetKind.Entity, own, 0, 0, 0, 0, 0, zone), TabInventory.SelfClick(sprite, ClickModifiers.None, true, own, doll, zone));
        // an empty hand: tg's self-check, the click on the health doll
        Assert.Equal(new ClickTarget(TargetKind.Screen, doll, 0, 0, 0, 16, 16), TabInventory.SelfClick(sprite, ClickModifiers.None, false, own, doll, AimZone.Chest));
        // Ctrl+click: the own mob's ctrl-click at the limb clicked (tg grasps it; the eyes and the mouth are the head's, the groin the chest's), item or not
        Assert.Equal(new ClickTarget(TargetKind.Entity, own, 0, 0, 0, 0, 0, AimZone.Head), TabInventory.SelfClick(sprite, ClickModifiers.Ctrl, false, own, doll, AimZone.Eyes));
        Assert.Equal(new ClickTarget(TargetKind.Entity, own, 0, 0, 0, 0, 0, AimZone.Chest), TabInventory.SelfClick(sprite, ClickModifiers.Ctrl, true, own, doll, AimZone.Groin));
        Assert.Equal(new ClickTarget(TargetKind.Entity, own, 0, 0, 0, 0, 0, AimZone.LeftLeg), TabInventory.SelfClick(sprite, ClickModifiers.Ctrl, true, own, doll, AimZone.LeftLeg));
        // any other modifier is the doll's click (Shift examines it, as on the doll)
        Assert.Equal(new ClickTarget(TargetKind.Screen, doll, 0, 0, 0, 16, 16), TabInventory.SelfClick(sprite, ClickModifiers.Shift, true, own, doll, AimZone.Chest));
        // with no doll and an empty hand nothing is sent; with no own mob yet nothing reaches it
        Assert.False(TabInventory.SelfClick(sprite, ClickModifiers.None, false, own, 0, AimZone.Chest).IsSet);
        Assert.Equal(new ClickTarget(TargetKind.Screen, doll, 0, 0, 0, 16, 16), TabInventory.SelfClick(sprite, ClickModifiers.None, true, 0, doll, AimZone.Chest));
        // any other target is kept
        var slot = new ClickTarget(TargetKind.Screen, 41, 0, 0, 0, 16, 16);
        Assert.Equal(slot, TabInventory.SelfClick(slot, ClickModifiers.None, true, own, doll, AimZone.Chest));
        // the sprite is ours: the server is never told of it
        Assert.True(LiveHud.IsOurs(sprite));
        Assert.False(LiveHud.IsOurs(slot));
    }

    [Fact]
    public void TheOverlayClosesOnDamageUnlessThePlayerTypesOrAWindowNeedsThePointer()
    {
        Assert.True(TabInventory.CloseOnDamage(damaged: true, inventoryOpen: true, typing: false, pointerWindow: false));
        Assert.False(TabInventory.CloseOnDamage(damaged: true, inventoryOpen: true, typing: true, pointerWindow: false));
        Assert.False(TabInventory.CloseOnDamage(damaged: true, inventoryOpen: true, typing: false, pointerWindow: true));
        Assert.False(TabInventory.CloseOnDamage(damaged: true, inventoryOpen: true, typing: true, pointerWindow: true));
        // first person, or Tab's cursor mode with no inventory open (DV694): nothing to close, cursor mode alone is not ended by damage
        Assert.False(TabInventory.CloseOnDamage(damaged: true, inventoryOpen: false, typing: false, pointerWindow: false));
        Assert.False(TabInventory.CloseOnDamage(damaged: false, inventoryOpen: true, typing: false, pointerWindow: false)); // no damage, no close
    }

    [Fact]
    public void TheChatIsDockedUnderTabAndBackAtItsOwnPlaceAfter()
    {
        TabInventoryLayout tab = Reference();
        var own = new HudRect(12, 600, 700, 340); // its default place or the player's
        // under Tab on the human HUD: the left column, whatever its own place
        Assert.Equal(tab.Chat, ChatPlace.Docked(own, TabInventory.ChatDock(true, true, tab)));
        // Tab off: its own place again, unchanged
        Assert.Equal(own, ChatPlace.Docked(own, TabInventory.ChatDock(false, true, tab)));
        // another HUD, or a column with no room: its own place
        Assert.Equal(own, ChatPlace.Docked(own, TabInventory.ChatDock(true, false, tab)));
        Assert.Equal(own, ChatPlace.Docked(own, TabInventory.ChatDock(true, true, tab with { Chat = default })));
    }

    [Fact]
    public void TgsInventoryIsExpandedOnceWheneverItShowsCollapsed()
    {
        var expander = new InventoryExpander();
        Assert.Equal(0, expander.Next(0, 0)); // no toggle (another HUD)
        Assert.Equal(7, expander.Next(7, 0)); // collapsed: one click
        Assert.Equal(0, expander.Next(7, 0)); // still collapsed while the click is on its way: no second click
        Assert.Equal(0, expander.Next(0, 7)); // expanded
        Assert.Equal(7, expander.Next(7, 0)); // collapsed again by the server: one click again
        Assert.Equal(9, expander.Next(9, 0)); // a new HUD's toggle
        Assert.Equal(0, expander.Next(9, 0));
    }
}

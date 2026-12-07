using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>Placement, controls and saved options for the docked HUD.</summary>
public class HudArrangementTests
{
    [Fact]
    public void Floating_chat_scale_does_not_force_the_docked_layout_out_of_a_1280_pixel_view()
    {
        PlayOptions options = PlayOptions.Parse("hud.layout=docked\nchat_scale=200\nhud.chat_text=24\n");
        Assert.Equal(200, options.ChatScalePercent);
        Assert.Equal(270f, options.Hud.DockedChatMinimumWidth);
        var metrics = options.HudMetricsAt(1280, 720);
        var dock = HudFrame.Docked(metrics, 0f, options.Hud.DockedChatMinimumWidth, 0f);
        Assert.NotNull(dock);
        Assert.True(dock.Chat.Width > 0f);
        Assert.Equal(180f, new HudOptions().DockedChatMinimumWidth);
    }


    [Theory]
    [InlineData(DockSide.Right)]
    [InlineData(DockSide.Left)]
    public void TheBarsEdgeGripIsAtLeastSixteenPixelsWideAndCentredOnTheInnerEdge(DockSide side)
    {
        DockedLayout dock = HudFrame.Docked(new HudMetrics(1920, 1080, 1.25f), 0f, 288f, 200f, side);
        HudRect grip = HudFrame.DockGrip(dock, side);
        float edge = side == DockSide.Right ? dock.Bar.Left : dock.Bar.Right;
        Assert.True(grip.Width >= 16f);
        Assert.Equal(edge, grip.Left + grip.Width / 2f);
        Assert.Equal(dock.Bar.Top, grip.Top);
        Assert.Equal(dock.Bar.Height, grip.Height);
        Assert.True(Overlaps(grip, dock.Bar) && Overlaps(grip, dock.World)); // half over the bar, half over the view
    }

    private static bool Overlaps(HudRect a, HudRect b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    private static bool Inside(HudRect inner, HudRect outer)
        => inner.Left >= outer.Left && inner.Top >= outer.Top && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;

    private sealed class Buttons(params HudDrawn[] items) : IHudSurface
    {
        public void Collect(List<HudDrawn> drawn) => drawn.AddRange(items);
    }

    [Theory]
    [InlineData(400f, false)]
    [InlineData(800f, true)]
    public void DockedFloorArrowsStayClickableOverTheViewAfterLayoutChanges(float width, bool flat)
    {
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        var art = Enum.GetValues<TgKeyButton>().Where(k => k != TgKeyButton.Pull)
            .ToDictionary(k => k, k => k switch { TgKeyButton.FloorChanger => (32f, 16f), TgKeyButton.Run => (32f, 32f), _ => (32f, 13f) });
        var vitals = new HashSet<LiveHudRole> { LiveHudRole.Doll, LiveHudRole.Health, LiveHudRole.CombatToggle };
        DockedLayout dock = HudFrame.Docked(metrics, width, 288f, 200f, keys: true, visibleKeys: art.Keys.ToHashSet(), visibleVitals: vitals);
        Assert.Equal(flat, dock.KeysFlat);
        Assert.Equal(default, dock.Vitals.Mood);
        var places = HudFrame.KeyRowPlaces(dock, art);
        HudRect floor = places[TgKeyButton.FloorChanger], drop = places[TgKeyButton.Drop], swap = places[TgKeyButton.Swap];
        // the changer is over the view above the zone selector, not a cell of the key row
        Assert.True(Inside(floor, dock.FloorChanger) && !Overlaps(floor, dock.Status) && !Overlaps(floor, dock.Bar) && floor.Bottom <= dock.ZoneSelector.Top);
        Assert.True(dock.Keys.Right >= Math.Max(drop.Right, swap.Right) && !Overlaps(floor, dock.Keys));
        Assert.True(places[TgKeyButton.Run].Left > dock.Combat.Right);
        Assert.Equal(drop.Left, swap.Left);
        Assert.True(drop.Bottom < swap.Top);
        Assert.Equal(places[TgKeyButton.Rest].Left, places[TgKeyButton.Resist].Left);
        Assert.True(places[TgKeyButton.Rest].Bottom < places[TgKeyButton.Resist].Top);
        // the wide piece: its two halves are clicked as the server's vertical object, up on the right and down on the left
        var sprite = new Raster(32, 32);
        for (int y = 8; y < 24; y++)
        for (int x = 0; x < 32; x++)
            sprite.Pixels[(y * 32 + x) * 4 + 3] = 255;
        HudRect picture = HudFrame.KeyPicture(floor, new HudRect(0, 8, 32, 16), 32, 32, 0, 0);
        var picker = new HudPicker(new Buttons(new HudDrawn(4, picture, sprite, 0, 0, null, floor.Left + floor.Width / 2f),
            new HudDrawn(5, drop, null, 0, 0), new HudDrawn(6, swap, null, 0, 0)));
        float yFloor = floor.Top + floor.Height / 2f;
        PickHit up = picker.PickScreen(floor.Left + floor.Width * 3f / 4f, yFloor), down = picker.PickScreen(floor.Left + floor.Width / 4f, yFloor);
        Assert.Equal((4L, (byte)16, (byte)24), (up.Id, up.IconX, up.IconY));
        Assert.Equal((4L, (byte)16, (byte)8), (down.Id, down.IconX, down.IconY));
        Assert.Equal(5, picker.PickScreen(drop.Left + drop.Width / 2f, drop.Top + drop.Height / 2f).Id);
        Assert.Equal(6, picker.PickScreen(swap.Left + swap.Width / 2f, swap.Top + swap.Height / 2f).Id);
    }

    [Fact]
    public void PaneHeightsAndLockRoundTripAndRespectTheAvailableSpace()
    {
        var options = new PlayOptions();
        Assert.True(options.TrySet("hud.map_height", "22", out _));
        Assert.True(options.TrySet("hud.status_height", "19", out _));
        Assert.True(options.TrySet("hud.chat_height", "32", out _));
        Assert.True(options.TrySet("hud.panes_locked", "on", out _));
        var saved = new System.Text.StringBuilder();
        options.Hud.AppendTo(saved);
        var loaded = new PlayOptions();
        foreach (string line in saved.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = line.Split('=', 2);
            Assert.True(loaded.TrySet(pair[0], pair[1], out _));
        }
        HudOptions hud = loaded.Hud;
        Assert.True(hud.PanesLocked);
        Assert.Equal((22, 19, 32), (hud.MapHeightPercent, hud.StatusHeightPercent, hud.ChatHeightPercent));
        foreach ((int width, int height) in new[] { (1280, 720), (1920, 1080) })
        {
            var metrics = new HudMetrics(width, height, 1.25f);
            var dock = HudFrame.Docked(metrics, 0f, 288f, 200f, keys: true,
                mapHeightPercent: hud.MapHeightPercent, statusHeightPercent: hud.StatusHeightPercent, chatHeightPercent: hud.ChatHeightPercent);
            Assert.True(dock.Of(HudModule.Pane).Body.Height >= MathF.Round(height * .22f));
            // the saved height is the whole pane, band included, and never under the row and the folded band
            float least = HudFrame.Docked(metrics, 0f, 288f, 200f, keys: true).Status.Height;
            Assert.Equal(MathF.Max(MathF.Round(height * .19f), least), dock.Status.Height);
            Assert.Equal(MathF.Round(height * .32f), dock.Chat.Height);
            Assert.True(dock.Minimap.Bottom < dock.Status.Top && dock.Status.Bottom < dock.Chat.Top);
        }
    }

    [Fact]
    public void SavedClassicHeightsFillTheDockThroughStatusAndChat()
    {
        var metrics = new HudMetrics(1920, 1080, 1.5f);
        var keys = Enum.GetValues<TgKeyButton>().ToHashSet();
        var vitals = new HashSet<LiveHudRole> { LiveHudRole.Doll, LiveHudRole.Health, LiveHudRole.Stamina, LiveHudRole.Mood, LiveHudRole.CombatToggle };
        var options = new HudOptions { MapHeightPercent = 18, ChatHeightPercent = 42, PanesLocked = true };
        HudArrangement tabbed = new HudArrangement();
        DockedLayout Layout() => HudFrame.Docked(metrics, 345, 288, 200, keys: true, arrangement: tabbed,
            mapHeightPercent: options.MapHeightPercent, chatHeightPercent: options.ChatHeightPercent, visibleKeys: keys, visibleVitals: vitals);
        DockedLayout dock = Layout();
        HudRect pane = dock.Of(HudModule.Pane).Body;
        float gap = MathF.Round(HudFrame.SectionGap * UiTokens.Unit(metrics));
        Assert.Equal(gap, dock.Status.Top - pane.Bottom);
        Assert.Equal(gap, dock.Chat.Top - dock.Status.Bottom);
        Assert.Equal(454f, dock.Chat.Height);
        Assert.Equal((18, 42, true), (options.MapHeightPercent, options.ChatHeightPercent, options.PanesLocked));
        {
            Assert.True(pane.Height > 194f && Inside(dock.Minimap, pane));
            options.ResizeMap(metrics, (int)MathF.Round((pane.Height - 54f) * 100f / metrics.Height), pane.Height + dock.Chat.Height);
            DockedLayout resized = Layout();
            Assert.InRange(pane.Height - resized.Of(HudModule.Pane).Body.Height, 48f, 60f);
            Assert.InRange(resized.Chat.Height - dock.Chat.Height, 48f, 60f);
            Assert.Equal(dock.Status.Height, resized.Status.Height);
            Assert.Equal(gap, resized.Chat.Top - resized.Status.Bottom);
        }
    }

    [Fact]
    public void MapSliderAndGripShareTheSavedSplitAndBothHeightsCanReturnToAutomatic()
    {
        var metrics = new HudMetrics(1920, 1080, 1.5f);
        HudArrangement tabbed = new HudArrangement();
        DockedLayout Layout(HudOptions hud) => HudFrame.Docked(metrics, 345, 288, 200, keys: true, arrangement: tabbed,
            mapHeightPercent: hud.MapHeightPercent, chatHeightPercent: hud.ChatHeightPercent);
        static float Map(DockedLayout dock) => dock.Of(HudModule.Pane).Body.Height;
        var profile = PlayOptions.Parse("hud.map_height=18\nhud.chat_height=42\n");
        DockedLayout before = Layout(profile.Hud);
        profile.Hud.ResizeMap(metrics, 26, Map(before) + before.Chat.Height);
        DockedLayout slider = Layout(profile.Hud);
        Assert.InRange(Map(slider), 275f, 287f);
        Assert.True(Map(slider) > Map(before)); // the band takes the room, so the saved 18 % is cut

        profile = PlayOptions.Parse(profile.ToText());
        Assert.Equal(slider.Chat, Layout(profile.Hud).Chat);
        Assert.Equal(Map(slider), Map(Layout(profile.Hud)));
        int gripPercent = (int)MathF.Round((Map(slider) + 54f) * 100f / metrics.Height);
        profile.Hud.ResizeMap(metrics, gripPercent, Map(slider) + slider.Chat.Height);
        DockedLayout grip = Layout(profile.Hud);
        Assert.InRange(Map(grip) - Map(slider), 48f, 60f);
        profile = PlayOptions.Parse(profile.ToText());
        Assert.Equal(Map(grip), Map(Layout(profile.Hud)));

        int manualChat = profile.Hud.ChatHeightPercent;
        profile.Hud.ResizeMap(metrics, 0, Map(grip) + grip.Chat.Height);
        Assert.Equal((0, manualChat), (profile.Hud.MapHeightPercent, profile.Hud.ChatHeightPercent));
        profile.Hud.ChatHeightPercent = 0;
        profile = PlayOptions.Parse(profile.ToText());
        Assert.Equal((0, 0), (profile.Hud.MapHeightPercent, profile.Hud.ChatHeightPercent));
    }

    [Fact]
    public void WideningTheStatusPaneFlattensTheControlsWithoutChangingTheirOrder()
    {
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        var art = Enum.GetValues<TgKeyButton>().Where(b => b != TgKeyButton.FloorChanger)
            .ToDictionary(b => b, b => (32f, b == TgKeyButton.Run ? 32f : 15f));
        DockedLayout narrow = HudFrame.Docked(metrics, 400f, 288f, 200f, keys: true);
        DockedLayout wide = HudFrame.Docked(metrics, 800f, 288f, 200f, keys: true);
        Assert.False(narrow.KeysFlat);
        Assert.True(wide.KeysFlat);
        Assert.True(wide.Status.Height < narrow.Status.Height);
        var buttons = HudFrame.KeyRowPlaces(wide, art);
        Assert.Equal(wide.Combat.Top, buttons[TgKeyButton.Run].Top);
        HudRect previous = wide.Combat;
        foreach (TgKeyButton key in new[] { TgKeyButton.Run, TgKeyButton.Pull, TgKeyButton.Rest, TgKeyButton.Drop })
        {
            HudRect button = buttons[key];
            Assert.True(previous.Right < button.Left && Inside(button, wide.Status));
            previous = button;
        }
    }

    [Fact]
    public void TheAutomaticStatusFrameTracksTheVisibleBandsAndAllowsExtraManualHeight()
    {
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        var keys = Enum.GetValues<TgKeyButton>().ToHashSet();
        var vitals = new HashSet<LiveHudRole> { LiveHudRole.Doll, LiveHudRole.Health, LiveHudRole.Stamina, LiveHudRole.Mood, LiveHudRole.CombatToggle };
        DockedLayout At(float width, int manual = 0)
            => HudFrame.Docked(metrics, width, 288f, 200f, keys: true, visibleKeys: keys, visibleVitals: vitals, statusHeightPercent: manual);
        DockedLayout wrapped = At(400f), flat = At(800f);
        Assert.False(wrapped.KeysFlat);
        Assert.True(flat.KeysFlat);
        Assert.True(wrapped.Status.Height > flat.Status.Height);
        foreach (DockedLayout dock in new[] { wrapped, flat })
        {
            float contentBottom = Math.Max(dock.Vitals.Doll.Bottom, Math.Max(dock.Combat.Bottom, dock.Keys.Bottom));
            Assert.Equal(7f, dock.Status.Bottom - contentBottom); // the row stands at the pane's bottom, Info's band flush over it at the top
            Assert.Equal(dock.Status.Top, dock.Info.Top);
            Assert.True(dock.Of(HudModule.Pane).Body.Bottom < dock.Status.Top && dock.Status.Bottom < dock.Chat.Top);
        }
        Assert.Equal(216f, At(800f, manual: 20).Status.Height);
        vitals.Clear();
        keys.Clear();
        Assert.Equal(default, HudFrame.Docked(metrics, 400f, 288f, 200f, visibleKeys: keys, visibleVitals: vitals).Status);
    }

    public static TheoryData<int, int, float> Screens => new()
    {
        { 1280, 720, 1f }, { 1280, 720, 1.25f }, { 1920, 1080, 1.25f }, { 1920, 1080, 2f }, { 3440, 1440, 1.25f }, { 5120, 1440, 1f },
    };

    [Theory]
    [MemberData(nameof(Screens))]
    public void TheDockedBarHoldsThePanesBesideTheView(int width, int height, float scale)
    {
        var metrics = new HudMetrics(width, height, scale);
        float u = UiTokens.Unit(metrics), chat = ChatPlace.MinWidth * 0.8f, cell = MathF.Round(UiTokens.HotbarSlot * u);
        foreach (DockSide side in Enum.GetValues<DockSide>())
        foreach (ViewCentring centring in Enum.GetValues<ViewCentring>())
        {
            string at = $"{width}x{height} at {scale}, bar {side}, {centring}";
            DockedLayout dock = HudFrame.Docked(metrics, 0f, chat, MinimapSide * height / 1080f, side, centring, chips: LiveHud.MaxChips, wornOpen: true, keys: true);
            if (dock == null) // too narrow for the bar at this HUD scale: the upstream layout, nothing moved
            {
                Assert.True(HudFrame.Least(metrics, chat) > HudFrame.Most(width), at);
                continue;
            }
            bool right = side == DockSide.Right;
            HudRect bar = dock.Bar, world = dock.World, room = world;
            float least = HudFrame.Least(metrics, chat);
            Assert.Equal(right ? width - bar.Width : 0f, bar.Left);
            Assert.Equal(Math.Clamp(Math.Max(MathF.Round(HudFrame.BarWidth * u), least), least, HudFrame.Most(width)), bar.Width);
            Assert.True(world.Width >= Math.Max(HudFrame.MinWorldPixels, width * HudFrame.MinWorldShare) - 1f, $"{at}: view {world}");
            Assert.Equal((float)width, bar.Width + world.Width);
            Assert.False(Overlaps(world, bar), $"{at}: {bar} {world}");
            // the bar's panes, top to bottom
            HudRect pane = dock.Of(HudModule.Pane).Body;
            var panes = new List<(string Name, HudRect Rect)> { ("pane", pane), ("status", dock.Status), ("chat", dock.Chat), ("map", dock.Minimap) };
            foreach ((string name, HudRect rect) in panes)
                Assert.True(rect.Width > 0f && rect.Height > 0f && Inside(rect, bar), $"{at}: {name} {rect} in {bar}");
            Assert.True(pane.Bottom < dock.Status.Top && dock.Status.Bottom < dock.Chat.Top && Inside(dock.Minimap, pane), $"{at}: {pane} {dock.Status} {dock.Chat}");
            Assert.True(dock.Chat.Width >= chat && (scale > 1.5f || dock.Chat.Height >= (height - 2 * MathF.Round(UiTokens.ScreenMargin * u)) / 2f - 1f), $"{at}: chat {dock.Chat}");
            Assert.True(dock.Minimap.Width == pane.Width - 2 * MathF.Round(HudFrame.SectionPad * u) && dock.Minimap.Height <= dock.Minimap.Width, $"{at}: map {dock.Minimap}");
            // the Status row: the icons left to right (tg's pictures may share their transparent margins), then the toggle; the key buttons' line under them
            LiveHudLayout row = dock.Vitals;
            foreach (HudRect r in new[] { row.Doll, row.Health, row.Mood, row.Stamina, dock.Combat, dock.Keys })
                Assert.True(Inside(r, dock.Status), $"{at}: {r} in {dock.Status}");
            Assert.True(row.Doll.Left < row.Health.Left && row.Health.Left < row.Mood.Left && row.Mood.Left < row.Stamina.Left);
            Assert.True(row.Stamina.Bottom < dock.Combat.Top && dock.Combat.Top == dock.Keys.Top && dock.Combat.Right < dock.Keys.Left, at);
            Assert.Equal(cell, dock.Combat.Width);
            // the alert chips: a column over the view against the bar, none in the bar
            List<HudRect> chips = HudFrame.ChipRow(dock, LiveHud.MaxChips);
            foreach (HudRect chip in chips)
                Assert.True(Inside(chip, world) && !Overlaps(chip, bar), $"{at}: chip {chip}");
            Assert.Equal(right ? bar.Left - dock.ChipGap : bar.Right + dock.ChipGap, right ? chips[0].Right : chips[0].Left);
            // the floating pieces and the worn tab and block, in the view or the strip
            HudRect[] actions = HudFrame.ActionGrid(dock.Actions, cell, u);
            var loose = new List<(string Name, HudRect Rect)> { ("tab", dock.WornTab), ("worn", dock.Worn), ("pager", dock.Pager) };
            loose.AddRange(actions.Select((r, i) => ($"action {i + 1}", r)));
            foreach ((string name, HudRect rect) in loose)
                Assert.True(rect.Width > 0f && Inside(rect, room), $"{at}: {name} {rect} in {room}");
            for (int i = 0; i < loose.Count; i++)
                for (int j = i + 1; j < loose.Count; j++)
                    Assert.False(Overlaps(loose[i].Rect, loose[j].Rect), $"{at}: {loose[i]} over {loose[j]}");
            Assert.True(dock.WornTab.Left - room.Left < room.Width / 4f && dock.WornTab.Bottom > height * 0.9f, $"{at}: the tab {dock.WornTab} at the bottom left of {room}");
            Assert.True(dock.Worn.Bottom < dock.WornTab.Top && dock.Worn.Left == dock.WornTab.Left, $"{at}: worn {dock.Worn} above the tab");
            // DV793: the zone selector over the view by the bar, clear of chips, worn slots and the hands.
            HudRect zone = dock.ZoneSelector;
            Assert.True(Inside(zone, world), $"{at}: zone {zone}");
            foreach ((string name, HudRect rect) in loose.Concat(chips.Select((c, i) => ($"chip {i}", c))))
                Assert.False(Overlaps(rect, zone), $"{at}: {name} {rect} under zone {zone}");
            // DV786: the view's middle: the view's own in Free space, the screen's in Screen middle; the hands' room centred on it inside the view
            Assert.Equal(centring == ViewCentring.Screen ? width / 2f : world.Left + world.Width / 2f, dock.ViewMiddleX);
            Assert.True(Inside(dock.HandsRoom, world) && MathF.Abs(dock.HandsRoom.Left + dock.HandsRoom.Width / 2f - dock.ViewMiddleX) < 0.01f, $"{at}: hands' room {dock.HandsRoom}");
            // the bottom row on the view, centred on the pair of hands at the view's middle, the belt's cells left out, clear of the worn button and
            // block, the zone selector and the floor changer
            HandsLayout hands = LiveHud.Hands(metrics, true, false, LiveHud.Layout(metrics, human: true), 300f * u, arrangement: HandsArrangement.Together, within: dock.HandsRoom, beltCells: false);
            Assert.InRange((hands.Left.Right + hands.Right.Left) / 2f - dock.ViewMiddleX, -1f, 1f);
            foreach (HudRect over in new[] { hands.Left, hands.Right, hands.Hotbar, LiveHud.HintSpan(metrics, hands) })
            {
                Assert.True(Inside(over, world), $"{at}: {over} not over the view {world}");
                foreach (HudRect piece in new[] { dock.Worn, dock.WornTab, zone })
                    Assert.False(Overlaps(over, piece), $"{at}: {over} under {piece}");
            }
            // a dragged width within the bounds
            Assert.Equal(least, HudFrame.Docked(metrics, 1f, chat, 0f, side, centring, keys: true).Bar.Width);
            Assert.Equal(HudFrame.Most(width), HudFrame.Docked(metrics, 100000f, chat, 0f, side, centring, keys: true).Bar.Width);
        }
    }

    // The right-hand dock at its reference size.
    [Theory]
    [InlineData(1.4f)]
    [InlineData(2f)]
    public void ScaledActionsFitTheirDockOrFloatingRowWithThePager(float scale)
    {
        var metrics = new HudMetrics(1280, 720, 1.25f) { ActionsScale = scale };
        var arrangement = new HudArrangement();
        foreach (bool docked in new[] { false, true })
        {
            if (docked)
                arrangement = arrangement.WithDocked(HudModule.Actions);
            DockedLayout dock = HudFrame.Docked(metrics, 0, 240, 0, arrangement: arrangement);
            float unit = UiTokens.ActionsUnit(metrics), cell = MathF.Round(UiTokens.HotbarSlot * unit);
            HudRect[] grid = HudFrame.ActionGrid(dock.Actions, cell, unit);
            HudRect available = docked ? dock.Of(HudModule.Actions).Body : dock.World;
            Assert.All(grid, r => Assert.True(Inside(r, available)));
            Assert.True(Inside(dock.Pager, available));
            Assert.DoesNotContain(grid, r => Overlaps(r, dock.Pager));
            Assert.Equal(grid[^1].Bottom, dock.Actions.Bottom);
        }
    }

    [Fact]
    public void DefaultDockedPanesAtReferenceSize()
    {
        float chat = ChatPlace.MinWidth * 0.8f;
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        DockedLayout Lay(ViewCentring centring = ViewCentring.Screen, VitalsSize size = VitalsSize.Normal, bool keys = true, HudArrangement a = null, int chips = 0)
            => HudFrame.Docked(metrics, 0f, chat, MinimapSide, centring: centring, keys: keys, vitals: size, arrangement: a ?? new HudArrangement(), chips: chips);
        DockedLayout map = Lay();
        Assert.Equal((new HudRect(0, 0, 1500, 1080), new HudRect(1500, 0, 420, 1080)), (map.World, map.Bar));
        Assert.Equal(new HudRect(1520, 20, 380, 20), map.Of(HudModule.Pane).Heading);
        Assert.Equal(new[] { HudModule.Map }, map.PaneTabs.Select(t => t.Tab));
        Assert.Equal(HudModule.Map, map.PaneShowing);
        // the Status pane 236 tall: Info's band (88, folded) over the row of vitals and key buttons (148, at the pane's bottom), so the map's square is cut 146 px and Chat keeps half the bar
        Assert.Equal((new HudRect(1525, 45, 370, 224), 146f), (map.Minimap, map.MapCut));
        Assert.Equal(new HudRect(1520, 289, 380, 236), map.Status);
        Assert.Equal((540f, 1060f), (map.Chat.Top, map.Chat.Bottom)); // its title bar is the header
        // line 1: squares of 64 (tg scale 2) 10 apart, the toggle a cell; line 2: run or walk a cell as big, three columns of half-height cells
        Assert.Equal((new HudRect(1530, 384, 64, 64), 1604f, 1678f), (map.Vitals.Doll, map.Vitals.Health.Left, map.Vitals.Mood.Left));
        Assert.Equal(new HudRect(1752, 384, 64, 64), map.Vitals.Stamina);
        Assert.Equal((new HudRect(1530, 458, 60, 60), new HudRect(1595, 458, 255, 60), 60f), (map.Combat, map.Keys, map.KeyCell));
        var art = new Dictionary<TgKeyButton, (float, float)>
        {
            [TgKeyButton.Pull] = (32f, 15f), [TgKeyButton.Resist] = (32f, 15f), [TgKeyButton.Rest] = (32f, 15f), [TgKeyButton.Throw] = (32f, 15f),
            [TgKeyButton.Run] = (32f, 32f), [TgKeyButton.FloorChanger] = (32f, 32f), [TgKeyButton.Drop] = (32f, 10f), [TgKeyButton.Swap] = (32f, 10f),
        };
        Dictionary<TgKeyButton, HudRect> keys = HudFrame.KeyRowPlaces(map, art);
        Assert.Equal((new HudRect(1595, 458, 60, 60), new HudRect(1660, 458, 60, 28), new HudRect(1660, 489, 60, 28)), (keys[TgKeyButton.Run], keys[TgKeyButton.Pull], keys[TgKeyButton.Throw]));
        Assert.Equal((new HudRect(1725, 458, 60, 28), new HudRect(1725, 489, 60, 28)), (keys[TgKeyButton.Rest], keys[TgKeyButton.Resist]));
        Assert.Equal((new HudRect(1790, 463, 60, 19), new HudRect(1790, 494, 60, 19)), (keys[TgKeyButton.Drop], keys[TgKeyButton.Swap]));
        // DV793: the zone selector a tile (90) square at the view's bottom against the bar, 5 tg pixels up.
        Assert.Equal(new HudRect(1405, 976, 90, 90), map.ZoneSelector);
        Assert.Equal(map.ZoneSelector, Lay(chips: LiveHud.MaxChips).ZoneSelector); // twelve chips end at y 675, above it
        // switched off: no line; the pane one row (78), the map whole again
        DockedLayout off = Lay(keys: false);
        Assert.Equal((78f + off.Info.Height, new HudRect(1530, off.Status.Top + off.Info.Height + 7f, 64, 64), default(HudRect)), (off.Status.Height, off.Vitals.Doll, off.Keys));
        Assert.True(off.Chat.Height >= map.Chat.Height && off.MapCut < map.MapCut);
        // the alert chips at upstream's size in a column against the bar from y 20 (the spec's 1441 to 1495 counts a 54 px chip; upstream's is 50)
        Assert.Equal(new HudRect(1445, 20, 50, 50), HudFrame.ChipRow(map, 1)[0]);
        Assert.Equal(new HudRect(1445, 75, 50, 50), HudFrame.ChipRow(map, 2)[1]);
        // the slots one row of nine over the view's top left, the page control at its end; the worn button at the view's bottom left, its opened
        // block above it clear of the row
        Assert.Equal((new HudRect(20, 20, 580, 60), new HudRect(605, 20, 30, 60)), (map.Actions, map.Pager));
        DockedLayout open = HudFrame.Docked(metrics, 0f, chat, MinimapSide, centring: ViewCentring.Screen, keys: true, wornOpen: true);
        Assert.True(open.WornTab == new HudRect(20, 1000, 60, 60) && open.Worn.Top > 600f, $"tab {open.WornTab} block {open.Worn}");
        // the map popped out: at the view's top right, 10 px left of the alert column (the spec's 1231 with its 1441); docked again, the tab is back
        var popped = new HudArrangement();
        Assert.True(popped.PopOut(HudModule.Map));
        DockedLayout floating = Lay(a: popped);
        Assert.Equal(new HudRect(1435 - MinimapSide, 20, MinimapSide, MinimapSide), floating.Minimap); // at the minimap's own size setting
        Assert.Empty(floating.PaneTabs);
        Assert.Contains(HudModule.Map, Lay(a: popped.WithDocked(HudModule.Map)).PaneTabs.Select(t => t.Tab));
        // Info's band: over the vitals row inside Status, the pane's width, two lines tall folded (the App's version line and ping chip)
        Assert.Equal((map.Status.Left, map.Status.Width, map.Status.Top), (map.Info.Left, map.Info.Width, map.Info.Top));
        Assert.True(map.Info.Bottom <= map.Vitals.Doll.Top && Inside(map.Info, map.Status));
        // Compact fits one band, so its frame shrinks. The larger controls wrap below the vitals.
        DockedLayout compact = Lay(size: VitalsSize.Compact), large = Lay(size: VitalsSize.Large);
        Assert.Equal((46f + compact.Info.Height, 32f, 32f, new HudRect(compact.Keys.Left, compact.Keys.Top, 143, 32)), (compact.Status.Height, compact.Vitals.Doll.Width, compact.Combat.Width, compact.Keys));
        Assert.Equal((204f + large.Info.Height, 96f, 84f, new HudRect(large.Combat.Right + 5f, large.Keys.Top, 351, 84)), (large.Status.Height, large.Vitals.Doll.Width, large.Combat.Width, large.Keys));
        Assert.True(compact.MapCut < map.MapCut && compact.Chat.Height >= map.Chat.Height); // Compact cuts the map less
        // Large: the map's square is cut by the rest and Chat keeps half
        Assert.True(large.MapCut > 0f && large.Chat.Height >= 520f && large.Minimap.Width == large.Of(HudModule.Pane).Body.Width - 2 * MathF.Round(HudFrame.SectionPad * UiTokens.Unit(metrics)), $"large: chat {large.Chat} map {large.Minimap}");
        Assert.Equal((1, 2, 3), (HudFrame.VitalsScale(1.25f, VitalsSize.Compact), HudFrame.VitalsScale(1.25f, VitalsSize.Normal), HudFrame.VitalsScale(1.25f, VitalsSize.Large)));
        // Free space: the same places
        DockedLayout free = Lay(ViewCentring.Free);
        Assert.Equal((map.World, map.Actions, map.Pager, map.WornTab), (free.World, free.Actions, free.Pager, free.WornTab));
        // Screen middle: the view's middle at the screen's (960), the hands' room 420 to 1500 round it; Free space: the view's own (750)
        Assert.Equal((960f, new HudRect(420, 0, 1080, 1080), 750f, free.World), (map.ViewMiddleX, map.HandsRoom, free.ViewMiddleX, free.HandsRoom));
        // 1280 x 720 at 100 %: the map as wide as the pane and cut in height so Chat keeps half the bar
        var small = new HudMetrics(1280, 720, 1f);
        DockedLayout cut = HudFrame.Docked(small, 0f, chat, MinimapSide * 720f / 1080f, centring: ViewCentring.Screen, keys: true);
        float smallMargin = MathF.Round(UiTokens.ScreenMargin * UiTokens.Unit(small));
        Assert.True(cut.Chat.Height >= (720f - 2 * smallMargin) / 2f - 1f && cut.Minimap.Height < cut.Minimap.Width, $"720: chat {cut.Chat} map {cut.Minimap}");
        // the unit stops growing at 1080 lines: a 4K screen keeps 1080's bar
        DockedLayout tall = HudFrame.Docked(new HudMetrics(3840, 2160, 1.25f), 0f, chat, MinimapSide, keys: true);
        Assert.Equal(420f, tall.Bar.Width);
    }

    // DV784, DV790: the bar's panes framed inside it, the Status pane with no header, the tabbed pane's strip its tabs, none over another or the chat;
    // the Commands button at the right end of the strip
    [Theory]
    [MemberData(nameof(Screens))]
    public void TheDockedSectionsFrameTheirContentWithoutOverlap(int width, int height, float scale)
    {
        var metrics = new HudMetrics(width, height, scale);
        DockedLayout dock = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide * height / 1080f, keys: true);
        if (dock == null)
            return;
        List<DockSection> sections = HudFrame.Sections(dock);
        Assert.Equal(new[] { string.Empty, "Status" }, sections.Select(s => s.Title)); // the map's pane, then Status (Info's band is part of it)
        Assert.Equal(default, sections[1].Heading);
        foreach (DockSection s in sections)
            Assert.True(Inside(s.Frame, dock.Bar) && !Overlaps(s.Frame, dock.Chat), $"{s}");
        for (int i = 0; i < sections.Count; i++)
        for (int j = i + 1; j < sections.Count; j++)
            Assert.False(Overlaps(sections[i].Frame, sections[j].Frame) || Overlaps(sections[i].Heading, sections[j].Frame), $"{sections[i]} {sections[j]}");
        foreach ((HudModule _, HudRect tab) in dock.PaneTabs)
            Assert.True(Inside(tab, sections[0].Heading), $"tab {tab}");
        float u = UiTokens.Unit(metrics);
        HudRect commands = HudFrame.CommandsPlace(sections[0].Heading, 100f * u, 15f * u);
        Assert.Equal(sections[0].Heading.Right, commands.Right);
        Assert.False(Overlaps(commands, sections[1].Frame), $"commands {commands}");
        // the version tag: its own size where it fits, smaller by the share it overflows, never 0
        Assert.Equal(27, HudFrame.FitFont(27, 300f, 400f));
        Assert.Equal(13, HudFrame.FitFont(27, 800f, 400f));
        Assert.Equal(1, HudFrame.FitFont(27, 100000f, 1f));
    }

    // DV787, DV790: Status pops out as its row at the view's bottom right over the hands and their hint strip and docks back; Info, Chat and the pane
    // never float; the map pops out of the pane and docks back into it; the action slots dock as a
    // section and a dock that would leave Chat under half the bar is refused; the pane reordered under Status is saved
    [Fact]
    public void ModulesPopOutDockAndReorderKeepingHalfTheBarForTheChat()
    {
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        float chat = ChatPlace.MinWidth * 0.8f;
        var options = new PlayOptions();
        HudArrangement arrangement = options.Hud.ArrangementFor(ViewCentring.Screen);
        Assert.Equal(HudArrangement.DefaultDocked, arrangement.Docked);
        Assert.Equal(new[] { HudModule.Pane, HudModule.Map, HudModule.Status, HudModule.Chat }, arrangement.Docked);
        DockedLayout Lay(HudArrangement a) => HudFrame.Docked(metrics, 0f, chat, MinimapSide, centring: ViewCentring.Screen, arrangement: a, keys: true);
        Assert.False(arrangement.PopOut(HudModule.Info) || arrangement.PopOut(HudModule.Chat) || arrangement.PopOut(HudModule.Pane));
        Assert.True(arrangement.PopOut(HudModule.Status));
        DockedLayout floated = Lay(arrangement);
        HudRect status = floated.Status;
        Assert.False(floated.Of(HudModule.Status).Docked);
        HandsLayout hands = LiveHud.Hands(metrics, true, false, LiveHud.Layout(metrics, human: true), 1f, arrangement: HandsArrangement.Together, storageEnds: true, within: floated.HandsRoom, beltCells: false);
        Assert.True(Inside(status, floated.World) && status.Bottom < hands.Left.Top && status.Height == 148f, $"floating status {status}, hands {hands.Left}");
        Assert.False(Overlaps(status, LiveHud.HintSpan(metrics, hands)) || HudFrame.ChipRow(floated, LiveHud.MaxChips).Any(c => Overlaps(c, status)), $"status {status}");
        foreach (HudRect r in new[] { floated.Vitals.Doll, floated.Vitals.Health, floated.Vitals.Mood, floated.Combat, floated.Keys })
            Assert.True(Inside(r, status), $"{r} in {status}");
        arrangement.Take(arrangement.WithDocked(HudModule.Status, 2));
        Assert.Equal(new[] { HudModule.Pane, HudModule.Map, HudModule.Status, HudModule.Chat }, arrangement.Docked);

        // the action slots dock as a section (380 x 155, rows of five); with the map showing Chat would fall under half: refused; with the map floating, allowed
        DockedLayout acted = Lay(arrangement.WithDocked(HudModule.Actions));
        Assert.NotNull(HudFrame.DockRefusal(acted, HudModule.Actions));
        HudArrangement mapFloating = arrangement.WithDocked(HudModule.Actions);
        Assert.True(mapFloating.PopOut(HudModule.Map));
        var infoShowing = HudFrame.Docked(metrics, 0f, chat, MinimapSide, centring: ViewCentring.Screen, arrangement: mapFloating, keys: true);
        Assert.Null(HudFrame.DockRefusal(infoShowing, HudModule.Actions));
        DockModule actions = infoShowing.Of(HudModule.Actions);
        Assert.Equal((380f, 155f), (actions.Body.Width, actions.Body.Bottom - actions.Heading.Top));
        Assert.All(HudFrame.ActionGrid(infoShowing.Actions, 60f, 1.25f), c => Assert.True(Inside(c, actions.Body), $"{c} in {actions.Body}"));

        // the pane dropped under Status reorders them and is saved; a drop above the Status pane's top lands before it
        DockedLayout now = Lay(arrangement);
        Assert.Equal(1, HudFrame.DropIndex(now, now.Status.Top - 1f));
        arrangement.Take(arrangement.WithDocked(HudModule.Pane, 3));
        Assert.Contains("hud.dock.screen=map,status,pane,chat\n", options.ToText());
        Assert.True(Lay(arrangement).Status.Top < Lay(arrangement).Of(HudModule.Pane).Heading.Top);
        // Chat never moves, and stays last
        Assert.Equal(arrangement.Docked, arrangement.WithDocked(HudModule.Chat, 0).Docked);
        Assert.Equal(HudModule.Chat, arrangement.WithDocked(HudModule.Actions, 99).Docked[^1]);
    }

    // DV787: a floating module's saved place keeps its share of the screen at another size, mirrors with the bar on the left, stays on the screen
    // and off the bar; each centring mode keeps its own arrangement; Reset brings back the defaults; the saved lines read back and wrong ones are refused
    [Fact]
    public void FloatingPlacesKeepTheirShareStayOffTheBarAndAreSavedPerMode()
    {
        var big = new HudMetrics(3840, 2160, 1.25f);
        (int X, int Y) saved = HudArrangement.ToReference(400f, 300f, 100f, new HudMetrics(1920, 1080, 1.25f), DockSide.Right);
        Assert.Equal((400, 300), saved);
        Assert.Equal((800f, 600f), HudArrangement.FromReference(saved, 200f, big, DockSide.Right));
        Assert.Equal((3840f - 800f - 200f, 600f), HudArrangement.FromReference(saved, 200f, big, DockSide.Left));
        Assert.Equal(saved, HudArrangement.ToReference(3840f - 800f - 200f, 600f, 200f, big, DockSide.Left));
        var screen = new HudMetrics(1920, 1080, 1.25f);
        var bar = new HudRect(1500, 0, 420, 1080);
        Assert.Equal(new HudRect(1400, 0, 100, 50), HudFrame.Clear(new HudRect(1450, -30, 100, 50), screen, bar)); // half over the bar: slid clear, kept on the screen
        Assert.Equal(new HudRect(420, 1030, 100, 50), HudFrame.Clear(new HudRect(300, 2000, 100, 50), screen, new HudRect(0, 0, 420, 1080)));
        // in the layout: a place saved over the bar floats beside it
        var a = new HudArrangement();
        a.PopOut(HudModule.Status, (1900, 500));
        DockedLayout dock = HudFrame.Docked(screen, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, arrangement: a);
        Assert.True(!Overlaps(dock.Status, dock.Bar) && Inside(dock.Status, new HudRect(0, 0, 1920, 1080)), $"{dock.Status}");

        var options = new PlayOptions();
        Assert.DoesNotContain("hud.dock.", options.ToText());
        Assert.DoesNotContain("hud.ability_shape", options.ToText());
        var shapeErrors = new List<string>();
        PlayOptions.Parse("hud.ability_shape=rows\n", shapeErrors); // the strip's line from an older file loads clean and is not written again
        Assert.Empty(shapeErrors);
        options.Hud.ArrangementFor(ViewCentring.Free).PopOut(HudModule.Status, (100, 200));
        options.Hud.ArrangementFor(ViewCentring.Screen).Take(options.Hud.ArrangementFor(ViewCentring.Screen).WithDocked(HudModule.Actions));
        string text = options.ToText();
        Assert.Contains("hud.dock.free=pane,map,chat\nhud.float.free.status=100,200\n", text);
        Assert.Contains("hud.dock.screen=pane,map,status,actions,chat\n", text); // docked just above Chat
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse(text + "hud.dock.free=pane,chat,map\nhud.dock.screen=pane,bogus,chat\nhud.float.free.info=1,1\nhud.float.free.map=1\n"
            + "hud.dock.free=map,info,chat\n", errors);
        Assert.Equal(5, errors.Count); // the map without the pane too
        Assert.Equal(new[] { HudModule.Pane, HudModule.Map, HudModule.Chat }, read.Hud.ArrangementFor(ViewCentring.Free).Docked);
        Assert.Equal((100, 200), read.Hud.ArrangementFor(ViewCentring.Free).Floating[HudModule.Status]);
        Assert.Equal(new[] { HudModule.Pane, HudModule.Map, HudModule.Status, HudModule.Actions, HudModule.Chat }, read.Hud.ArrangementFor(ViewCentring.Screen).Docked);
        // a step-2 file's list (Info a pane of its own, the map floating) still loads, Info dropped and the order kept
        Assert.Equal(new[] { HudModule.Status, HudModule.Chat }, PlayOptions.Parse("hud.dock.screen=info,status,chat\n", new List<string>()).Hud.ArrangementFor(ViewCentring.Screen).Docked);
        var droppedInfo = new List<string>();
        Assert.Equal(new[] { HudModule.Pane, HudModule.Map, HudModule.Status, HudModule.Chat }, PlayOptions.Parse("hud.dock.free=pane,map,info,status,chat\n", droppedInfo).Hud.ArrangementFor(ViewCentring.Free).Docked);
        Assert.Empty(droppedInfo);
        read.Hud.ViewCentre = ViewCentring.Free;
        read.Hud.Arrangement.Reset();
        Assert.Equal(HudArrangement.DefaultDocked, read.Hud.Arrangement.Docked);
        Assert.Empty(read.Hud.Arrangement.Floating);
        Assert.Equal(5, read.Hud.ArrangementFor(ViewCentring.Screen).Docked.Count); // the other mode's own stays
    }

    [Theory]
    [InlineData("-2147483648,0")]
    [InlineData("0,-2147483648")]
    [InlineData("2147483647,-2147483647")]
    public void InvalidFloatingCoordinatesLeaveTheRestOfTheProfileReadable(string coordinates)
    {
        var problems = new List<string>();
        PlayOptions options = PlayOptions.Parse("hud.float.free.map=" + coordinates + "\nhud.float.free.status=-10000,10000\n", problems);
        Assert.Single(problems);
        Assert.False(options.Hud.ArrangementFor(ViewCentring.Free).Floating.ContainsKey(HudModule.Map));
        Assert.Equal((-10000, 10000), options.Hud.ArrangementFor(ViewCentring.Free).Floating[HudModule.Status]);
    }

    // DV788, DV790: tg's key buttons in the Status pane's line, at every vitals size: run or walk as big as the combat toggle, the six others as wide
    // and half as tall, two to a column; an unticked one leaves its cell empty and the floor changer is not in the line (DV793); the saved lines
    [Fact]
    public void TheKeyButtonsSitInCombatSizedCellsAndAreSaved()
    {
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        float chat = ChatPlace.MinWidth * 0.8f;
        var art = new Dictionary<TgKeyButton, (float, float)>
        {
            [TgKeyButton.Pull] = (32f, 15f), [TgKeyButton.Resist] = (32f, 15f), [TgKeyButton.Rest] = (32f, 15f), [TgKeyButton.Throw] = (32f, 15f),
            [TgKeyButton.Run] = (32f, 32f), [TgKeyButton.FloorChanger] = (32f, 32f), [TgKeyButton.Drop] = (32f, 10f), [TgKeyButton.Swap] = (32f, 10f),
        };
        foreach (VitalsSize size in Enum.GetValues<VitalsSize>())
        {
            DockedLayout dock = HudFrame.Docked(metrics, 0f, chat, MinimapSide, keys: true, vitals: size);
            Dictionary<TgKeyButton, HudRect> places = HudFrame.KeyRowPlaces(dock, art);
            float c = dock.Combat.Width, h = MathF.Floor(c / 2f) - 1f;
            string at = $"{size}: combat {dock.Combat} keys {dock.Keys}";
            Assert.True(dock.KeyCell == c && dock.Keys.Top == dock.Combat.Top && dock.Keys.Left > dock.Combat.Right && dock.Keys.Height == c && Inside(dock.Keys, dock.Status), at);
            Assert.False(places.ContainsKey(TgKeyButton.FloorChanger), at);
            Assert.Equal(new HudRect(dock.Keys.Left, dock.Keys.Top, c, c), places[TgKeyButton.Run]); // 32 x 32 fills its square
            foreach ((TgKeyButton top, TgKeyButton under, int column) in new[] { (TgKeyButton.Pull, TgKeyButton.Throw, 1), (TgKeyButton.Rest, TgKeyButton.Resist, 2), (TgKeyButton.Drop, TgKeyButton.Swap, 3) })
            {
                HudRect a = places[top], b = places[under];
                Assert.True(a.Width == c && b.Width == c && a.Height <= h && b.Height <= h && a.Bottom <= b.Top && b.Bottom <= dock.Keys.Bottom, $"{at}: {top} {a} over {under} {b}");
                Assert.True(a.Left == b.Left && a.Left > places[TgKeyButton.Run].Right + (column - 1) * c && a.Right <= dock.Keys.Right, $"{at}: column {column} at {a.Left}");
            }
            Assert.Equal(places[TgKeyButton.Throw], HudFrame.KeyRowPlaces(dock, art.Where(p => p.Key != TgKeyButton.Pull).ToDictionary(p => p.Key, p => p.Value))[TgKeyButton.Throw]);
        }
        // a key button's whole picture drawn so its drawn part (the plaque at the icon's bottom) lands on its place, at the scale that fits it
        Assert.Equal(new HudRect(1624, 1028 - 17, 32, 32), HudFrame.KeyPicture(new HudRect(1624, 1028, 32, 15), new HudRect(0, 17, 32, 15), 32, 32, 0, 0));
        Assert.Equal(new HudRect(1600, 1000 - 34, 64, 64), HudFrame.KeyPicture(new HudRect(1600, 1000, 64, 30), new HudRect(0, 17, 32, 15), 32, 32, 0, 0));
        Assert.Equal((TgKeyButton.Rest, TgKeyButton.Run, (TgKeyButton?)null), (HudFrame.KeyButtonOf("act_rest_on"), HudFrame.KeyButtonOf("walking"), HudFrame.KeyButtonOf("craft")));
        var options = new PlayOptions();
        Assert.DoesNotContain("hud.key_buttons", options.ToText());
        options.Hud.KeyButtonsHidden.UnionWith(new[] { TgKeyButton.Swap, TgKeyButton.Drop });
        Assert.Contains("hud.key_buttons.hide=drop,swap\n", options.ToText());
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse(options.ToText() + "hud.key_buttons.hide=drop,jump\nhud.pane_tab=info\nhud.pane_tab=chat\nhud.vitals_size=large\nhud.vitals_size=huge\n"
            + "hud.belt_cells=shown\nhud.belt_cells=maybe\n", errors);
        Assert.Equal((true, 2, 3), (read.Hud.KeyButtons, read.Hud.KeyButtonsHidden.Count, errors.Count)); // the retired pane_tab line is read and ignored
        Assert.Equal((VitalsSize.Large, (bool?)true), (read.Hud.VitalsSize, read.Hud.BeltCells));
        Assert.DoesNotContain("pane_tab", read.ToText());
        // the belt's cells: shown by default in both layouts (DV791), the player's choice either way
        Assert.Equal((true, true), (new HudOptions().BeltCellsShown, new HudOptions { Layout = HudLayoutKind.Docked }.BeltCellsShown));
        Assert.False(new HudOptions { Layout = HudLayoutKind.Docked, BeltCells = false }.BeltCellsShown);
        Assert.DoesNotContain("hud.belt_cells", new PlayOptions().ToText());
    }
    // DV782, SPEC step 2d: the docked chat's text 16 px by default at 1080 lines and 125 % (32 at 4K), 12 to 24, saved as hud.chat_text
    [Fact]
    public void TheDockedChatTextIsItsOwnOption()
    {
        var options = new PlayOptions();
        Assert.Equal(16, options.Hud.ChatText);
        Assert.DoesNotContain("hud.chat_text", options.ToText());
        const float log = 13f; // ChatWindow.LogFontSize, tg's chat font
        Assert.Equal(16f, log * options.Hud.DockedChatScale(log, 1080f, 1.25f), 3);
        Assert.Equal(32f, log * options.Hud.DockedChatScale(log, 2160f, 1.25f), 3);
        options.Hud.ChatText = 22;
        Assert.Equal(22f, log * options.Hud.DockedChatScale(log, 1080f, 1.25f), 3);
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse("hud.chat_text=22\nhud.chat_text=11\nhud.chat_text=25\nhud.chat_text=big\n", errors);
        Assert.Equal((22, 3), (read.Hud.ChatText, errors.Count));
    }

    // DV792: the ability slots' pages in the docked layout: a tenth action lands in slot 1 of page 2 (counted as landing away); the PDA's light takes
    // slot 1 of page 1 and the others start at slot 2; stepping past the last page in use shows one empty page and then page 1; back from page 1, that
    // page; a drop on page 2 swaps with an action of page 1; one page (upstream's nine slots) keeps a tenth out of the row and shows no control
    [Fact]
    public void TheAbilitySlotsTurnPages()
    {
        var slots = new ActionSlots { PageLimit = ActionSlots.Pages };
        slots.Sync(Enumerable.Range(1, 10).Select(i => (long)i));
        Assert.Equal((1L, 9L, 10L, 2, 1), (slots.ButtonIn(1), slots.ButtonIn(9), slots.ButtonOn(2, 1), slots.PageOf(10), slots.LandedAway));
        Assert.Equal((true, 2), (slots.PagerShown(false), slots.LastUsedPage));
        slots.Step(1);
        Assert.Equal((2, 10L, 1), (slots.Page, slots.ButtonIn(1), slots.SlotOf(10)));
        slots.Step(1);
        Assert.Equal((3, 0L), (slots.Page, slots.ButtonIn(1))); // one empty page past the last in use
        slots.Step(1);
        Assert.Equal(1, slots.Page);
        slots.Step(-1);
        Assert.Equal(3, slots.Page);
        slots.Step(-1);
        slots.Assign(1, 1); // page 2's slot 1 takes page 1's first; the tenth goes to its old slot
        Assert.Equal((1L, 10L), (slots.ButtonOn(2, 1), slots.ButtonOn(1, 1)));

        var pda = new ActionSlots { PageLimit = ActionSlots.Pages, Reserved = 50 };
        pda.Sync(new long[] { 7, 8, 50 });
        Assert.Equal((50L, 7L, 8L), (pda.ButtonIn(1), pda.ButtonIn(2), pda.ButtonIn(3)));

        var upstream = new ActionSlots();
        upstream.Sync(Enumerable.Range(1, 10).Select(i => (long)i));
        Assert.Equal((0, false), (upstream.PageOf(10), upstream.PagerShown(true)));
        upstream.Step(1);
        Assert.Equal(1, upstream.Page);
    }

    // DV791: the bottom row without the belt's cells, at every size: suit storage, the ID slot, the worn belt and the worn backpack left of the pair of
    // hands, the two pockets right of it, in that order, the same side, none over another; centred on the hands; no belt cell drawn or picked
    [Theory]
    [MemberData(nameof(Screens))]
    public void TheCondensedRowKeepsTgsOrderRoundTheHands(int width, int height, float scale)
    {
        var metrics = new HudMetrics(width, height, scale) { BeltHotbar = true };
        HandsLayout row = LiveHud.Hands(metrics, true, false, LiveHud.Layout(metrics, human: true), arrangement: HandsArrangement.Together, storageEnds: true, beltCells: false);
        string at = $"{width}x{height} at {scale}";
        HudRect[] cells =
        {
            LiveHud.RowStorageCell(row, 1u << 14), LiveHud.BarCell(row, 10), LiveHud.RowStorageCell(row, 1u << 9), LiveHud.RowStorageCell(row, 1u << 10),
            row.Left, row.Right, LiveHud.BarCell(row, 8), LiveHud.BarCell(row, 9),
        };
        for (int i = 1; i < cells.Length; i++)
            Assert.True(cells[i - 1].Right <= cells[i].Left, $"{at}: {i - 1} {cells[i - 1]} then {cells[i]}");
        Assert.All(new[] { 0, 1, 2, 3, 6, 7 }, i => Assert.Equal(LiveHud.CellSide(row), cells[i].Width));
        Assert.InRange((row.Left.Right + row.Right.Left) / 2f - width / 2f, -1f, 1f);
        Assert.All(Enumerable.Range(1, HotbarMessage.BeltCells), c => Assert.Equal(default, LiveHud.BarCell(row, c)));
        var picked = new List<HudDrawn>();
        LiveHud.BeltDrawn(row, picked);
        Assert.Empty(picked);
        Assert.True(row.Hotbar.Left <= cells[0].Left && row.Hotbar.Right >= cells[^1].Right && Inside(row.Hotbar, new HudRect(0, 0, width, height)), $"{at}: {row.Hotbar}");
    }

    // MinimapPanel.Side (a Godot class) at the options' default size, 200 %, on a 1080-line screen
    private const float MinimapSide = 200f * 2f;

    // DV782, DV790: the docked map fills the tabbed pane's inner place at every HUD scale, minimap size and window (a wide 2000 x 805 and
    // 1896 x 1071 among them): under the tab strip, inside the bar, clear of Status and the view; the size setting moves nothing; the map's canvas at
    // the floating map's scale is exactly that place; the version line stands in Info's body, or at the view's top right off the bar's tab strip
    [Fact]
    public void TheDockedMapFitsThePaneAtEveryScaleAndSize()
    {
        float chat = ChatPlace.MinWidth * 0.8f;
        int laid = 0;
        foreach ((int width, int height) in new[] { (2000, 805), (1896, 1071), (1920, 1080), (1280, 720), (1024, 768), (2560, 600), (3840, 2160) })
        foreach (float scale in new[] { 0.75f, 1f, 1.25f, 1.5f })
        foreach (DockSide side in Enum.GetValues<DockSide>())
        foreach (ViewCentring centring in Enum.GetValues<ViewCentring>())
        foreach (VitalsSize vitals in Enum.GetValues<VitalsSize>())
        {
            var metrics = new HudMetrics(width, height, scale);
            HudArrangement arrangement = new HudArrangement();
            string at = $"{width}x{height} at {scale}, bar {side}, {centring}, {vitals}";
            HudRect? first = null;
            foreach (int percent in new[] { 25, 50, 100, 200, 300 })
            {
                DockedLayout dock = HudFrame.Docked(metrics, 0f, chat, 200f * percent / 100f * height / 1080f, side, centring, keys: true, vitals: vitals, arrangement: arrangement);
                if (dock == null)
                    break;
                HudRect map = dock.Minimap, pane = dock.Of(HudModule.Pane).Body, strip = dock.Of(HudModule.Pane).Heading;
                Assert.True(map.Width > 0f && map.Height > 0f && Inside(map, pane) && Inside(map, dock.Bar) && map.Top >= strip.Bottom, $"{at}, {percent} %: map {map} pane {pane} strip {strip}");
                Assert.False(Overlaps(map, dock.Status) || Overlaps(map, dock.World) || Overlaps(map, dock.Chat), $"{at}, {percent} %: map {map} status {dock.Status}");
                Assert.Equal(first ??= map, map);
                (float canvasWidth, float canvasHeight) = HudFrame.DockedMapCanvas(map, height / 1080f);
                Assert.True(MathF.Abs(canvasWidth * height / 1080f - map.Width) < 0.01f && MathF.Abs(canvasHeight * height / 1080f - map.Height) < 0.01f, $"{at}: canvas {canvasWidth}x{canvasHeight}");
                // DV790: one tidy strip: the tabs side by side from its left, one size, one baseline; Settings a pad in from its right and Commands a pad
                // left of it, as tall as each other, off the pane's frame, clear of the tabs (their widths as the strip font draws them, about 4.4 and 5.6
                // of its size)
                float u = UiTokens.Unit(metrics), pad = MathF.Round(HudFrame.SectionPad * u), font = HudFrame.StripFont(u);
                HudRect firstTab = dock.PaneTabs[0].Rect, lastTab = dock.PaneTabs[^1].Rect;
                for (int i = 0; i < dock.PaneTabs.Count; i++)
                    Assert.Equal(new HudRect(strip.Left + i * (firstTab.Width + pad), strip.Top, firstTab.Width, strip.Height), dock.PaneTabs[i].Rect);
                HudRect settings = HudFrame.StripButton(strip, u, strip.Right, 4.4f * font), commands = HudFrame.StripButton(strip, u, settings.Left, 5.6f * font);
                Assert.True(settings.Right == strip.Right - pad && commands.Right == settings.Left - pad && (settings.Top, settings.Height) == (commands.Top, commands.Height)
                    && settings.Top == strip.Top && settings.Bottom < strip.Bottom && commands.Left > lastTab.Right && Inside(firstTab, strip), $"{at}: tabs {firstTab} {lastTab} commands {commands} settings {settings} in {strip}");
                HudRect version = HudFrame.VersionRoom(dock);
                // Info's band lies inside the Status pane, full width, and the version line stands in it
                Assert.True(version == dock.Info && Inside(dock.Info, dock.Status) && dock.Info.Width == dock.Status.Width, $"{at}: info {dock.Info} status {dock.Status}");
                laid++;
            }
        }
        Assert.True(laid > 1000, $"{laid} layouts"); // most combinations dock; the rest are too narrow for the bar
    }

    // DV782, DV790: dragging the bar's width from its least to its most (every pixel, both centrings, 1920 x 1080 and the same two windows)
    // keeps the map in the pane under its strip and clear of Status; the map, the pane and Status's top only grow with the bar and never jump back,
    // and Chat keeps half the bar
    [Fact]
    public void DraggingTheBarsWidthGrowsTheMapSmoothly()
    {
        float chat = ChatPlace.MinWidth * 0.8f;
        foreach ((int width, int height) in new[] { (1920, 1080), (2000, 805), (1896, 1071) })
        foreach (ViewCentring centring in Enum.GetValues<ViewCentring>())
        {
            var metrics = new HudMetrics(width, height, 1.25f);
            float least = HudFrame.Least(metrics, chat), most = HudFrame.Most(width), half = (height - 2 * MathF.Round(UiTokens.ScreenMargin * UiTokens.Unit(metrics))) / 2f;
            DockedLayout last = null;
            for (float w = least; w <= most; w++)
            {
                DockedLayout dock = HudFrame.Docked(metrics, w, chat, MinimapSide * height / 1080f, centring: centring, keys: true);
                string at = $"{width}x{height}, {centring}, bar {w}";
                HudRect map = dock.Minimap, pane = dock.Of(HudModule.Pane).Body;
                Assert.Equal(w, dock.Bar.Width);
                Assert.True(Inside(map, pane) && map.Top >= dock.Of(HudModule.Pane).Heading.Bottom && !Overlaps(map, dock.Status) && map.Height <= map.Width, $"{at}: map {map} pane {pane}");
                Assert.True(dock.Chat.Height >= half - 1f, $"{at}: chat {dock.Chat}");
                if (last != null)
                {
                    float releasedHeight = Math.Max(0f, last.Status.Height - dock.Status.Height);
                    Assert.True(map.Width >= last.Minimap.Width && map.Height >= last.Minimap.Height && dock.Status.Top >= last.Status.Top
                        && map.Width - last.Minimap.Width <= 1f && map.Height - last.Minimap.Height <= 1f + releasedHeight,
                        $"{at}: map {last.Minimap} to {map}, status {last.Status.Top} to {dock.Status.Top}");
                }
                last = dock;
            }
        }
    }

    // DV794: the strip menu: the inventory's view by default in the upstream layout, tg's window in the docked one, a saved choice winning in either;
    // saved only when chosen; with tg's window a strip window does not open the Tab inventory, and one still open when the choice turns back does
    [Fact]
    public void TheStripMenuFollowsTheLayoutAndTheSavedChoice()
    {
        Assert.Equal((StripMenuView.Inventory, StripMenuView.Tg), (new HudOptions().StripMenuShown, new HudOptions { Layout = HudLayoutKind.Docked }.StripMenuShown));
        Assert.Equal(StripMenuView.Inventory, new HudOptions { Layout = HudLayoutKind.Docked, StripMenu = StripMenuView.Inventory }.StripMenuShown);
        Assert.Equal(StripMenuView.Tg, new HudOptions { StripMenu = StripMenuView.Tg }.StripMenuShown);
        Assert.DoesNotContain("hud.strip_menu", new PlayOptions().ToText());
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse("hud.layout=docked\nhud.strip_menu=inventory\nhud.strip_menu=window\n", errors);
        Assert.Equal((StripMenuView.Inventory, 1), (read.Hud.StripMenuShown, errors.Count));
        Assert.Contains("hud.strip_menu=inventory\n", read.ToText());
        read.Hud.StripMenu = StripMenuView.Tg;
        Assert.Equal(StripMenuView.Tg, PlayOptions.Parse(read.ToText(), new List<string>()).Hud.StripMenu);
        // the scene's call: a strip window opens the Tab inventory only with the inventory's view; flipped back while it is open, it opens it then, once
        var openings = new StripOpenings();
        Assert.False(openings.TakeNew(new[] { 7 }, humanHud: true && read.Hud.StripMenuShown == StripMenuView.Inventory));
        read.Hud.StripMenu = StripMenuView.Inventory;
        Assert.True(openings.TakeNew(new[] { 7 }, humanHud: true && read.Hud.StripMenuShown == StripMenuView.Inventory));
        Assert.False(openings.TakeNew(new[] { 7 }, humanHud: true));
    }

    // DV782, DV786: a live change of the options (the layout away and back, the bar's side flipped and back) gives the frame a fresh load of the same
    // options gives, and each piece stands on its side: the bar and its panes and map at the bar's side, the alert column on the view against it, and
    // with Whole screen the strip, the ability column and the worn button and block on the other side
    [Theory]
    [InlineData(ViewCentring.Screen)]
    [InlineData(ViewCentring.Free)]
    public void ALiveSettingsChangeGivesAFreshLoadsFrame(ViewCentring centring)
    {
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        DockedLayout Frame(HudOptions hud) => HudFrame.Docked(metrics, hud.PanelWidth, ChatPlace.MinWidth * 0.8f, MinimapSide, hud.BarSide, hud.ViewCentre,
            wornOpen: hud.WornOpen, arrangement: hud.Arrangement, keys: hud.KeyButtons, vitals: hud.VitalsSize);
        object Pieces(DockedLayout d) => (d.Bar, d.World, d.ViewMiddleX, d.HandsRoom, d.Info, d.Status, d.Chat, d.Minimap, d.ChipsAt, d.Actions, d.Pager, d.WornTab, d.Worn, d.Keys, d.ZoneSelector, d.FloorChanger,
            string.Join(" ", d.Modules), string.Join(" ", d.PaneTabs));
        HudOptions Fresh(DockSide side) => PlayOptions.Parse($"hud.layout=docked\nhud.bar_side={(side == DockSide.Left ? "left" : "right")}\nhud.view_centre={(centring == ViewCentring.Screen ? "screen" : "free")}\nhud.worn_open=true\n", new List<string>()).Hud;
        HudOptions live = Fresh(DockSide.Right);
        foreach (DockSide side in new[] { DockSide.Left, DockSide.Right, DockSide.Left })
        {
            // the layout away, the side changed while away, then back to Docked; and the side flipped while docked
            live.Layout = HudLayoutKind.Upstream;
            live.BarSide = side;
            live.Layout = HudLayoutKind.Docked;
            DockedLayout round = Frame(live), fresh = Frame(Fresh(side));
            live.BarSide = side == DockSide.Left ? DockSide.Right : DockSide.Left;
            live.BarSide = side;
            Assert.Equal(Pieces(fresh), Pieces(round));
            Assert.Equal(Pieces(fresh), Pieces(Frame(live)));
            bool left = side == DockSide.Left;
            HudRect bar = fresh.Bar, room = fresh.World;
            Assert.Equal(left ? 0f : 1920f - bar.Width, bar.Left);
            Assert.True(Inside(fresh.Minimap, bar) && Inside(fresh.Status, bar) && Inside(fresh.Chat, bar), $"{side}: map {fresh.Minimap} in {bar}");
            Assert.True(live.Arrangement.IsDocked(HudModule.Chat) && round.Chat.Height >= (1080f - 2 * 20f) / 2f - 1f, $"{side}: chat {round.Chat}");
            Assert.True(left ? fresh.ChipsAt.Left >= bar.Right : fresh.ChipsAt.Right <= bar.Left, $"{side}: chips {fresh.ChipsAt}");
            Assert.True(Inside(fresh.Actions, room) && Inside(fresh.WornTab, room) && Inside(fresh.Worn, room), $"{side}: slots {fresh.Actions} worn {fresh.WornTab} in {room}");
        }
    }
    // DV781: the compact view stays open whatever the cursor does and through the inventory (hidden while it is open, shown again after); it closes
    // when tg's listing drops its storage or off the human HUD
    [Fact]
    public void TheCompactViewStaysOpenThroughTheInventoryAndClosesWhenItsStorageGoes()
    {
        CarriedStorage box = StorageColumnTests.Storage(900, StoragePlace.Other, "box", 7, 2, 14, new[] { StorageColumnTests.Item(901) });
        List<StoragePanel> listed = StorageColumn.Panels(new[] { box }, new long[HotbarMessage.BeltCells]), gone = StorageColumn.Panels(Array.Empty<CarriedStorage>(), new long[HotbarMessage.BeltCells]);
        long kept = CompactContainer.Kept(900, listed, humanHud: true);
        Assert.Equal(900, kept);
        Assert.True(CompactContainer.Shown(kept, inventoryOpen: false));
        // the inventory opens over it: kept, not drawn; the inventory closes: drawn again
        kept = CompactContainer.Kept(kept, listed, humanHud: true);
        Assert.Equal(900, kept);
        Assert.False(CompactContainer.Shown(kept, inventoryOpen: true));
        Assert.True(CompactContainer.Shown(CompactContainer.Kept(kept, listed, humanHud: true), inventoryOpen: false));
        // tg closes the other container (out of reach): no longer listed, closed; another HUD: closed
        Assert.Equal(0, CompactContainer.Kept(kept, gone, humanHud: true));
        Assert.Equal(0, CompactContainer.Kept(kept, listed, humanHud: false));
        Assert.False(CompactContainer.Shown(0, inventoryOpen: false));
    }

    // DV740: the HUD's chrome under the interface theme: upstream's own tokens, exactly, with Classic; another theme's roles at the tokens' alpha
    [Fact]
    public void TheHudChromeIsUpstreamsWithClassicAndTheThemesOtherwise()
    {
        UiTheme was = InterfaceThemes.Current;
        try
        {
            InterfaceThemes.Current = UiTheme.Classic;
            Assert.Equal((UiTokens.DollPanelBack, UiTokens.StoragePanelBack, UiTokens.LocalText, UiTokens.StorageLine, HudFrame.PanelBack, HudFrame.PanelEdge),
                (HudChrome.ChipBack, HudChrome.StorageBack, HudChrome.StorageText, HudChrome.StorageLine, HudChrome.DockBack, HudChrome.DockEdge));
            InterfaceThemes.Current = UiTheme.Ss14Neutral; // #171e27 background, #2f3d4d border, #e6edf5 text, #8fb5e4 accent
            Assert.Equal((0x171E27B3u, 0x171E2780u, 0xE6EDF5FFu, 0x2F3D4D80u, 0x171E27FFu, 0x8FB5E4FFu),
                (HudChrome.ChipBack, HudChrome.StorageBack, HudChrome.StorageText, HudChrome.StorageLine, HudChrome.DockBack, HudChrome.DockEdge));
        }
        finally
        {
            InterfaceThemes.Current = was;
        }
    }

    [Theory]
    [InlineData(DockSide.Left, 1920, 1080)]
    [InlineData(DockSide.Right, 1920, 1080)]
    [InlineData(DockSide.Left, 1280, 720)]
    [InlineData(DockSide.Right, 1280, 720)]
    public void DockedUtilityButtonsStayVisibleAndOccupySeparateQuarters(DockSide side, int width, int height)
    {
        var metrics = new HudMetrics(width, height, 1.25f);
        var keys = new HashSet<TgKeyButton> { TgKeyButton.Run };
        var withoutArrows = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth, 0f, side, keys: true, visibleKeys: keys);
        keys.Add(TgKeyButton.FloorChanger);
        var withArrows = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth, 0f, side, keys: true, visibleKeys: keys);
        Assert.Equal(default, withoutArrows.FloorChanger);
        Assert.True(withArrows.FloorChanger.Width > 0f);

        foreach (DockedLayout dock in new[] { withoutArrows, withArrows })
        {
            var cells = new List<HudRect>();
            foreach (var role in new[] { LiveHudRole.ZoneSelector, LiveHudRole.Memories, LiveHudRole.Crafting, LiveHudRole.Language, LiveHudRole.AreaCreator })
            {
                Assert.Equal(role != LiveHudRole.AreaCreator, LiveHud.Shown(role, false, true));
                Assert.True(LiveHud.Shown(role, true, true));
                Assert.False(LiveHud.Shown(role, false));

                HudRect square = role == LiveHudRole.ZoneSelector ? dock.ZoneSelector : dock.UtilitySquare(role);
                HudRect cell = LiveHud.DrawnPart(role, square);
                Assert.True(Inside(cell, dock.World), $"{role}: {cell} outside {dock.World}");
                Assert.All(cells, other => Assert.False(Overlaps(cell, other)));
                if (role != LiveHudRole.ZoneSelector)
                {
                    // the squares stand above the floor changer when it is shown, where they were when it is not
                    HudRect bare = withoutArrows.UtilitySquare(role);
                    Assert.Equal(bare with { Top = bare.Top - dock.FloorChanger.Height }, square);
                    Assert.True(cell.Bottom <= dock.ZoneSelector.Top);
                }
                cells.Add(cell);
            }
        }
    }

    [Fact]
    public void DockedOptionsSurviveLayoutAndBeltChanges()
    {
        var errors = new List<string>();
        var options = PlayOptions.Parse("hud.layout=docked\nhud.dock_hands=split\nhud.dock_storage_slots=off\nhud.dock_worn_tab=off\n", errors);
        var saved = PlayOptions.Parse(options.ToText(), errors).Hud;
        Assert.Empty(errors);
        Assert.False(saved.DockStorageSlots);
        Assert.False(saved.WornTabShown);
        Assert.Equal(HandsArrangement.Split, saved.HandsShown); // the belt cells are shown by default (DV791)
        saved.BeltCells = false;
        Assert.Equal(HandsArrangement.Together, saved.HandsShown);
        saved.BeltCells = true;
        Assert.Equal(HandsArrangement.Split, saved.HandsShown);
        saved.Layout = HudLayoutKind.Upstream;
        Assert.False(saved.WornTab);
        Assert.False(saved.StorageSlots);
        Assert.Equal(HandsArrangement.Split, saved.Hands);
    }

    [Fact]
    public void TheHudOptionsDefaultToUpstreamsHudAndRoundTrip()
    {
        var options = new PlayOptions();
        Assert.Equal((HandsArrangement.Split, ContainerView.Inventory, HudLayoutKind.Upstream, 0), (options.Hud.Hands, options.Hud.Containers, options.Hud.Layout, options.Hud.PanelWidth));
        Assert.Equal(HudLayoutKind.Upstream, HudOptions.DefaultLayout);
        Assert.Equal((HandsArrangement.Split, false), (options.Hud.HandsShown, options.Hud.ContainersShown == ContainerView.Compact));
        Assert.DoesNotContain("hud.", options.ToText());
        Assert.Equal(ViewCentring.Screen, PlayOptions.Parse("hud.view_centre=screen\n", new List<string>()).Hud.ViewCentre); // a saved choice stays: "screen", once Whole screen, is Screen middle
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse("hud.hands=together\nhud.hands=sideways\nhud.containers=compact\nhud.containers=window\nhud.layout=docked\nhud.layout=left\n"
            + "hud.panel_width=340\nhud.panel_width=-5\nhud.bar_side=left\nhud.view_centre=free\nhud.worn_open=true\nhud.worn_side=left\nhud.status_side=right\nhud.bar_side=top\n", errors);
        Assert.Equal((HandsArrangement.Together, ContainerView.Compact, HudLayoutKind.Docked, 340), (read.Hud.Hands, read.Hud.Containers, read.Hud.Layout, read.Hud.PanelWidth));
        Assert.Equal((DockSide.Left, ViewCentring.Free, true), (read.Hud.BarSide, read.Hud.ViewCentre, read.Hud.WornOpen));
        Assert.Equal(5, errors.Count); // the two-bar layout's worn_side and status_side lines load clean and are not written again
        Assert.DoesNotContain("worn_side", read.ToText());
        Assert.Equal(read.ToText(), PlayOptions.Parse(read.ToText(), new List<string>()).ToText());
        // the docked layout keeps the hands together and opens containers compactly, whatever those options say
        var docked = new HudOptions { Layout = HudLayoutKind.Docked };
        Assert.Equal((HandsArrangement.Together, true), (docked.HandsShown, docked.ContainersShown == ContainerView.Compact));
    }

    // DV790: the default is the Map pane, then Status with Info's band over its row, then Chat; Info is not a module or a tab
    [Fact]
    public void TheDefaultArrangementDocksTheMapPaneThenStatusWithInfoInsideItThenChat()
    {
        var arrangement = new HudArrangement();
        Assert.Equal(new[] { HudModule.Pane, HudModule.Map, HudModule.Status, HudModule.Chat }, arrangement.Docked);
        Assert.Equal(new[] { HudModule.Map }, arrangement.PaneTabs);

        DockedLayout dock = HudFrame.Docked(new HudMetrics(1920, 1080, 1.25f), 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true);
        Assert.Equal(new[] { HudModule.Map }, dock.PaneTabs.Select(t => t.Tab));
        Assert.Equal(HudModule.Map, dock.PaneShowing);
        Assert.Equal(new[] { HudModule.Pane, HudModule.Status, HudModule.Chat }, dock.Modules.Where(m => m.Docked).Select(m => m.Module));
        Assert.False(dock.Of(HudModule.Info).Docked); // Info is never a module
        DockModule map = dock.Of(HudModule.Pane), status = dock.Of(HudModule.Status);
        // the band: the Status pane's full width, over the row of vitals and buttons, inside it
        Assert.True(map.Body.Bottom <= status.Body.Top && dock.Info.Width == status.Body.Width && dock.Info.Left == status.Body.Left);
        Assert.True(dock.Info.Bottom <= dock.Vitals.Doll.Top && dock.Info.Bottom <= dock.Keys.Top && dock.Info.Top >= status.Body.Top && Inside(dock.Info, dock.Status));
    }

    // with the map floating the pane is gone, Status takes a heading of its own and the Settings, lock and Commands buttons stand on it
    [Fact]
    public void ThePaneIsGoneWhileTheMapIsPoppedOutAndStatusHasTheHeading()
    {
        var arrangement = new HudArrangement();
        Assert.True(arrangement.PopOut(HudModule.Map));
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        DockedLayout dock = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true, arrangement: arrangement);
        Assert.Empty(dock.PaneTabs);
        Assert.False(dock.Of(HudModule.Pane).Docked);
        DockModule status = dock.Of(HudModule.Status);
        Assert.True(status.Docked && status.Heading.Width > 0f && status.Heading.Bottom <= status.Body.Top && dock.Info.Width > 0f);
        Assert.Equal("Status", HudFrame.Sections(dock).Single().Title);
        Assert.Equal(new[] { HudModule.Map }, arrangement.WithDocked(HudModule.Map).PaneTabs);
        // with the map back the Status pane has no heading again
        Assert.Equal(default, HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true).Of(HudModule.Status).Heading);
    }

    // the chat keeps at least half the bar with the default, at the reference size and at 720 lines, Info folded and open (F3); the band is never
    // under its folded height
    [Theory]
    [InlineData(1920, 1080, 1.25f, false)]
    [InlineData(1920, 1080, 1.25f, true)]
    [InlineData(1280, 720, 1f, false)]
    [InlineData(1280, 720, 1f, true)]
    public void TheChatKeepsHalfTheBarWithTheDefault(int width, int height, float scale, bool f3)
    {
        var metrics = new HudMetrics(width, height, scale);
        DockedLayout dock = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide * height / 1080f, keys: true, infoOpen: f3);
        Assert.NotNull(dock);
        float margin = MathF.Round(UiTokens.ScreenMargin * UiTokens.Unit(metrics));
        Assert.True(dock.Chat.Height >= (height - 2 * margin) / 2f - 1f, $"chat {dock.Chat} in a bar {dock.Bar}");
        Assert.True(dock.Info.Height >= MathF.Ceiling(HudFrame.InfoFolded * UiTokens.Unit(metrics)) && dock.Minimap.Width > 0f);
    }

    // F3 grows the band and the pane at the top: the map gives the room, so the pane's top rises and its bottom stays, and the row of vitals and
    // buttons at the bottom stays where it is on screen (DV790); at the reference size and on a short bar
    [Theory]
    [InlineData(1920, 1080, 1.25f)]
    [InlineData(1280, 720, 1f)]
    public void TheF3ReadoutGrowsTheInfoBandUpwardAndTheVitalsRowStaysWhereItIsOnScreen(int width, int height, float scale)
    {
        Assert.False(HudFrame.InfoBelowVitals);
        var metrics = new HudMetrics(width, height, scale);
        DockedLayout Lay(bool f3) => HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide * height / 1080f, keys: true, infoOpen: f3);
        DockedLayout folded = Lay(false), open = Lay(true);
        Assert.True(open.Info.Height > folded.Info.Height && open.Status.Height > folded.Status.Height && open.Status.Top < folded.Status.Top);
        Assert.Equal((folded.Vitals.Doll, folded.Combat, folded.Keys, folded.Status.Bottom), (open.Vitals.Doll, open.Combat, open.Keys, open.Status.Bottom));
        Assert.True(folded.Info.Bottom <= folded.Vitals.Doll.Top && open.Info.Bottom <= open.Vitals.Doll.Top);
    }

    // the strip of the Settings, lock and Commands buttons: the Map pane's heading, a docked Status's with the map floating, none while both float
    [Fact]
    public void TheStripIsTheMapPanesHeadingThenADockedStatusesAndNoneWhileBothFloat()
    {
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        DockedLayout Lay(HudArrangement a) => HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true, arrangement: a);
        DockedLayout docked = Lay(new HudArrangement());
        Assert.Equal(docked.Of(HudModule.Pane).Heading, HudFrame.Strip(docked));
        var mapFloating = new HudArrangement();
        Assert.True(mapFloating.PopOut(HudModule.Map));
        DockedLayout noMap = Lay(mapFloating);
        Assert.True(HudFrame.Strip(noMap).Width > 0f);
        Assert.Equal(noMap.Of(HudModule.Status).Heading, HudFrame.Strip(noMap));
        var both = new HudArrangement();
        Assert.True(both.PopOut(HudModule.Map) && both.PopOut(HudModule.Status));
        DockedLayout none = Lay(both);
        Assert.True(none.Of(HudModule.Status).Heading.Width > 0f); // the floating Status's drag tab is not a strip
        Assert.Equal(default, HudFrame.Strip(none));
        Assert.Equal(default, HudFrame.Strip(null));
        // a saved lock stands while a strip shows its button and is ignored while none does, so the panes can always be moved or unlocked
        Assert.True(HudFrame.PanesLocked(true, docked) && HudFrame.PanesLocked(true, noMap));
        Assert.False(HudFrame.PanesLocked(true, none));
        Assert.False(HudFrame.PanesLocked(false, docked) || HudFrame.PanesLocked(false, none));
        Assert.True(HudFrame.PanesLocked(true, Lay(new HudArrangement())) && !HudFrame.PanesLocked(true, Lay(both)));
    }

    // a floating Status keeps its row alone: Info has no band and the version line goes to the view's top right
    [Fact]
    public void AFloatingStatusHasNoInfoBandAndTheVersionLineGoesToTheViewsTopRight()
    {
        var floating = new HudArrangement();
        Assert.True(floating.PopOut(HudModule.Status));
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        DockedLayout dock = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true, arrangement: floating);
        DockedLayout docked = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true);
        Assert.Equal(default, dock.Info);
        HudRect version = HudFrame.VersionRoom(dock);
        Assert.Equal((dock.World.Left, dock.World.Right, 0f), (version.Left, version.Right, version.Height));
        Assert.True(dock.Status.Height < docked.Status.Height); // the row alone
    }

    // DV793: the floor changer is tg's wide piece, flush on top of the zone selector, over the view; the utility squares stand above it
    [Theory]
    [InlineData(DockSide.Right)]
    [InlineData(DockSide.Left)]
    public void TheFloorChangerStandsAboveTheBodyTargetingDisplayOutsideTheBar(DockSide side)
    {
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        var visible = new HashSet<TgKeyButton> { TgKeyButton.Run, TgKeyButton.Pull, TgKeyButton.Throw, TgKeyButton.FloorChanger };
        DockedLayout dock = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, side, ViewCentring.Screen, chips: LiveHud.MaxChips, wornOpen: true,
            keys: true, visibleKeys: visible);
        HudRect zone = dock.ZoneSelector, floor = dock.FloorChanger;
        Assert.Equal((zone.Left, zone.Width, MathF.Round(zone.Width / 2f), zone.Top), (floor.Left, floor.Width, floor.Height, floor.Bottom));
        // the three utility squares moved up by the changer's height, and nothing of them stands on it
        DockedLayout bare = dock with { FloorChanger = default };
        foreach (LiveHudRole role in new[] { LiveHudRole.Crafting, LiveHudRole.Language, LiveHudRole.AreaCreator })
            Assert.Equal(floor.Height, bare.UtilitySquare(role).Top - dock.UtilitySquare(role).Top);
        Assert.False(Overlaps(floor, dock.Bar) || Overlaps(floor, dock.Status));
        Assert.DoesNotContain(HudFrame.ChipRow(dock, LiveHud.MaxChips), chip => Overlaps(floor, chip) || Overlaps(zone, chip));
        Assert.False(Overlaps(floor, dock.Worn) || Overlaps(floor, dock.WornTab));
        Assert.False(Overlaps(floor, dock.Actions));
    }

    // the split follows the art box it was given, so a box moved by a pixel moves the split with it; a picture without a split reports tg's own point
    [Fact]
    public void AFloorChangerSplitFollowsItsArtBoxAndAPlainPictureKeepsItsPoint()
    {
        var sprite = new Raster(32, 32);
        Array.Fill(sprite.Pixels, (byte)255);
        var box = new HudRect(100, 50, 64, 32);
        foreach (float shift in new[] { 0f, 1f, -1f })
        {
            var picker = new HudPicker(new Buttons(new HudDrawn(4, box, sprite, 0, 0, null, box.Left + box.Width / 2f + shift)));
            PickHit leftOf = picker.PickScreen(box.Left + box.Width / 2f + shift - 1f, 60), rightOf = picker.PickScreen(box.Left + box.Width / 2f + shift, 60);
            Assert.Equal(((byte)8, (byte)24), (leftOf.IconY, rightOf.IconY));
        }
        var plain = new HudPicker(new Buttons(new HudDrawn(4, box, sprite, 0, 0))).PickScreen(box.Left + 3f * box.Width / 4f, box.Top);
        Assert.Equal(((byte)25, (byte)32), (plain.IconX, plain.IconY));
    }

    // a theme with only the vertical piece: a tile-high square, the utility squares up by a tile; no changer leaves them where they were
    [Fact]
    public void ASquareFloorChangerIsATileHighAndMovesTheUtilitySquaresUpByATile()
    {
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        var withFloor = new HashSet<TgKeyButton> { TgKeyButton.Run, TgKeyButton.FloorChanger };
        DockedLayout square = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true, visibleKeys: withFloor, floorSquare: true);
        DockedLayout wide = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true, visibleKeys: withFloor);
        DockedLayout none = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true, visibleKeys: new HashSet<TgKeyButton> { TgKeyButton.Run });
        Assert.Equal((square.ZoneSelector.Width, square.ZoneSelector.Top), (square.FloorChanger.Height, square.FloorChanger.Bottom));
        Assert.Equal((none.ZoneSelector, default), (square.ZoneSelector, none.FloorChanger));
        Assert.Equal(none.ZoneSelector, wide.ZoneSelector);
        Assert.Equal(square.FloorChanger.Height, none.UtilitySquare(LiveHudRole.Language).Top - square.UtilitySquare(LiveHudRole.Language).Top);
    }

    // the changer moves outward with the zone selector past a floating Status, and is not in the key row
    [Fact]
    public void TheFloorChangerFollowsTheZoneSelectorPastAFloatingStatusAndLeavesTheKeyRow()
    {
        var metrics = new HudMetrics(1920, 1080, 1.25f);
        var floating = new HudArrangement();
        Assert.True(floating.PopOut(HudModule.Status));
        var withFloor = new HashSet<TgKeyButton> { TgKeyButton.Run, TgKeyButton.Pull, TgKeyButton.Throw, TgKeyButton.FloorChanger };
        DockedLayout dock = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, arrangement: floating, keys: true, visibleKeys: withFloor);
        Assert.Equal(dock.ZoneSelector.Left, dock.FloorChanger.Left);
        Assert.False(Overlaps(dock.FloorChanger, dock.Status));
        Assert.False(Overlaps(dock.ZoneSelector, dock.Status));

        // the key row is as wide as its columns: the floor cell no longer adds to it
        DockedLayout docked = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true, visibleKeys: withFloor);
        DockedLayout without = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth * 0.8f, MinimapSide, keys: true,
            visibleKeys: withFloor.Where(k => k != TgKeyButton.FloorChanger).ToHashSet());
        Assert.Equal(without.Keys, docked.Keys);
        Assert.Equal(default, without.FloorChanger);
        var art = withFloor.ToDictionary(k => k, k => k == TgKeyButton.FloorChanger ? (32f, 16f) : (32f, 32f));
        Dictionary<TgKeyButton, HudRect> places = HudFrame.KeyRowPlaces(docked, art);
        Assert.Equal(docked.FloorChanger, places[TgKeyButton.FloorChanger]);
        Assert.True(places[TgKeyButton.Throw].Right <= docked.Keys.Right);
    }

    // DV782: a grip hidden mid-drag ends the drag as a release (the save of the width or height hangs on it) and stops following the pointer
    [Fact]
    public void AGripHiddenMidDragEndsItWithARelease()
    {
        var drag = new GripDrag();
        var moves = new List<(float X, float Y)>();
        int released = 0;
        drag.Moved += moves.Add;
        drag.Released += () => released++;

        drag.Press((100f, 50f));
        drag.Move((90f, 50f));
        drag.Move((70f, 55f));
        Assert.Equal(new[] { (-10f, 0f), (-20f, 5f) }, moves);
        Assert.True(drag.Active);

        drag.Hide();
        Assert.Equal(1, released);
        Assert.False(drag.Active);
        drag.Move((0f, 0f));
        Assert.Equal(2, moves.Count);
        drag.Hide(); // no drag, no second release
        Assert.Equal(1, released);

        drag.Press((10f, 10f));
        drag.Release();
        Assert.Equal(2, released);
    }
}

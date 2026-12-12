using System.Linq;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>DV784: a docked bar's section: its heading's text, its frame and its heading's place over the frame.</summary>
public readonly record struct DockSection(string Title, HudRect Frame, HudRect Heading);

/// <summary>
/// DV787: a module's place this frame: docked, its section's <paramref name="Body"/> under its <paramref name="Heading"/> in the bar; floating, the
/// piece itself and its name tab's strip above its top left (shown in cursor mode).
/// </summary>
public readonly record struct DockModule(HudModule Module, bool Docked, HudRect Body, HudRect Heading);

/// <summary>
/// DEVIATION(DV782): the docked HUD's places, screen pixels. One bar (<see cref="Bar"/>) at a screen edge holds the docked modules
/// (<see cref="Modules"/>, DV787, DV790: by default top to bottom the Map pane, the Status pane and Chat last): Info's
/// band (<see cref="Info"/>: the version line and the ping chip, inside the Status pane over its row), the Status pane or the
/// floating Status row (<see cref="Status"/>: the vitals in one row, <see cref="Vitals"/>, tg's combat toggle, <see cref="Combat"/>, and tg's key
/// buttons, <see cref="Keys"/>), the alert chips in a column over the view at the bar's inner edge from <see cref="ChipsAt"/>, and the chat window
/// (<see cref="Chat"/>, its own title bar the section's header). DV786: the 3D view is drawn in
/// <see cref="World"/>, everything beside the bar. The action slots
/// (<see cref="Actions"/>, rows filling its width), the minimap (<see cref="Minimap"/>) and an opened container (<see cref="Container"/>; empty:
/// the compact view's own place over the hands; no size: its place moved there) float in the view, or dock. DV783: tg's inventory
/// button (<see cref="WornTab"/>) at the view's bottom left opens the Worn block (<see cref="Worn"/>, tg's clothing slots in cells of
/// <see cref="WornCell"/>, <see cref="WornGap"/> apart; empty while closed) above it.
/// </summary>
public sealed record DockedLayout(HudRect Bar, HudRect World, HudRect Info, HudRect Status, HudRect Chat, LiveHudLayout Vitals, HudRect Combat,
    HudRect ChipsAt, float ChipCell, float ChipGap, HudRect Actions, HudRect Minimap, HudRect WornTab, HudRect Worn, float WornCell, float WornGap,
    IReadOnlyList<DockModule> Modules, HudRect Container = default, HudRect Keys = default, float KeyCell = 0f, HudRect Pager = default)
{
    /// <summary>
    /// DV786: where the view's middle stands across the screen: the middle of <see cref="World"/> in Free space, the screen's middle in Screen middle.
    /// The camera's forward, the crosshair and everything centred on the view stand there.
    /// </summary>
    public float ViewMiddleX { get; init; }

    /// <summary>DV786: the room the hands' row is centred in: <see cref="World"/>, or in Screen middle its widest span centred on the screen's middle.</summary>
    public HudRect HandsRoom { get; init; }

    /// <summary>DV793: tg's zone selector over the view, tight against the bar's inner edge (or the alert column beside it) at the bottom.</summary>
    public HudRect ZoneSelector { get; init; }

    // DEVIATION(DV793): tg's quarter-tile utilities use the zone selector's reserved layout tile even if its screen entry is absent.
    public HudRect UtilitySquare(LiveHudRole role)
    {
        float tile = ZoneSelector.Width, half = tile / 2f;
        float left = ZoneSelector.Left + (role is LiveHudRole.Crafting or LiveHudRole.AreaCreator ? half : 0f);
        float bottom = ZoneSelector.Top - FloorChanger.Height;
        float top = bottom - (role is LiveHudRole.Language or LiveHudRole.AreaCreator ? tile : half);
        return new HudRect(left - half, top - half, tile, tile);
    }

    /// <summary>
    /// DV793: tg's floor changer over the view: its wide piece (<c>floor_change</c>), as wide as the zone selector and half as tall, flush on the
    /// selector's top at its left; a theme without the wide piece gets a square one tile tall (<c>floor_change_v</c>). The utility squares stand above it.
    /// </summary>
    public HudRect FloorChanger { get; init; }

    public bool KeysFlat { get; init; }
    public float KeyGap { get; init; }

    /// <summary>DV790: the tabbed pane's tabs on its strip, in order (none without the pane).</summary>
    public IReadOnlyList<(HudModule Tab, HudRect Rect)> PaneTabs { get; init; } = Array.Empty<(HudModule, HudRect)>();

    /// <summary>DV790: the tab the pane shows (<see cref="HudModule.Chat"/>: no pane).</summary>
    public HudModule PaneShowing { get; init; } = HudModule.Chat;

    /// <summary>DV790: how much the map's square is cut so Chat keeps half the bar (0: whole).</summary>
    public float MapCut { get; init; }

    /// <summary>The module's place this frame; none (<see cref="DockModule.Body"/> empty) when it is not laid out (a closed container, no minimap).</summary>
    public DockModule Of(HudModule module) => Modules.FirstOrDefault(m => m.Module == module);
}

/// <summary>DV782: the docked HUD's layout (<see cref="DockedLayout"/>) for a screen; the upstream layout is none (every widget at its own place).</summary>
public static class HudFrame
{
    /// <summary>The bar's backing (opaque: the view is pushed, not drawn under it) and its edge on the view's side.</summary>
    public const uint PanelBack = 0x15191EFFu, PanelEdge = 0x3A4452FFu;

    /// <summary>The view keeps at least this share of the screen's width, and at least <see cref="MinWorldPixels"/>.</summary>
    public const float MinWorldShare = 0.45f, MinWorldPixels = 320f;

    /// <summary>The width rule: the bar is this many reference pixels wide (seven bar cells), within <see cref="Least"/> and <see cref="Most"/>.</summary>
    public const float BarWidth = 336f;

    /// <summary>
    /// Info's band in the Status pane folded and open, reference pixels: folded, the version line and the ping chip as the App draws them (upstream's
    /// top room for them less its screen margin); open, room for the dev readout (and the message of the day, not yet sent to the round).
    /// </summary>
    public const float InfoFolded = UiTokens.CardTopRoom - UiTokens.ScreenMargin, InfoOpen = 212f;

    private const int WornColumns = 3, WornRows = 4, ActionColumns = 5;

    /// <summary>DV784: a section's heading height, the padding between its frame and its content and its content's inset, reference pixels.</summary>
    public const float SectionHeading = 16f, SectionPad = 4f, SectionInset = 8f, SectionGap = 12f;

    /// <summary>The strip on the bar's inner edge the player drags to resize it, screen pixels wide: centred on the edge, half over the view.</summary>
    public const float GripPixels = 16f;

    /// <summary>The resize grip of <paramref name="dock"/>'s bar on <paramref name="side"/>: <see cref="GripPixels"/> wide, centred on the inner edge, the bar's height.</summary>
    public static HudRect DockGrip(DockedLayout dock, DockSide side)
        => new(MathF.Round((side == DockSide.Right ? dock.Bar.Left : dock.Bar.Right) - GripPixels / 2f), dock.Bar.Top, GripPixels, dock.Bar.Height);

    /// <summary>
    /// DV790: the Status row's whole-pixel scale for the body, health and mood icons at <paramref name="size"/>: a third, two thirds or all of
    /// upstream's scale for the health indicator and mood face at this unit (3 at 1080 lines and 125 %), rounded, at least 1.
    /// </summary>
    public static int VitalsScale(float u, VitalsSize size)
    {
        int upstream = Math.Max(1, (int)Math.Round(UiTokens.DollPixels * u, MidpointRounding.AwayFromZero) - 1);
        return size switch
        {
            VitalsSize.Compact => Math.Max(1, (int)MathF.Round(upstream / 3f)),
            VitalsSize.Normal => Math.Max(1, (int)MathF.Round(upstream * 2f / 3f)),
            _ => upstream,
        };
    }

    /// <summary>DV790: tg's combat toggle in the Status row at <paramref name="size"/>: an icon at the vitals' scale, a slot cell, or upstream's 84 reference pixels at 125 %.</summary>
    private static float CombatSide(float u, VitalsSize size) => size switch
    {
        VitalsSize.Compact => HudMetrics.IconPixels * VitalsScale(u, size),
        VitalsSize.Normal => MathF.Round(UiTokens.HotbarSlot * u),
        _ => MathF.Round(UiTokens.HotbarSlot * u * 1.4f),
    };

    /// <summary>
    /// DV790: the key buttons' line under the vitals: run or walk in a cell as big as the combat toggle, then three columns of two half-height
    /// cells as wide (the cells' side <see cref="CombatSide"/>).
    /// </summary>
    private static (float Width, float Height) KeySize(float u, VitalsSize size)
    {
        float cell = CombatSide(u, size);
        return (KeyColumns.Length * cell + (KeyColumns.Length - 1) * MathF.Round(UiTokens.ActionCellGap * u), cell);
    }

    /// <summary>The Status pane's padding round its row, reference pixels (7 at 125 %: the pane 82 tall at Normal).</summary>
    public const float StatusPad = 5.6f;

    /// <summary>
    /// The Status pane's least width: the four icons, sharing up to an eighth of their side each (tg's pictures carry transparent margins), and the
    /// combat toggle; the key buttons' line under them.
    /// </summary>
    private static float RowWidth(float u, VitalsSize size)
    {
        float side = HudMetrics.IconPixels * VitalsScale(u, size), icons = 4 * (side - MathF.Floor(side / 8f)) + CombatSide(u, size);
        return Math.Max(icons, KeySize(u, size).Width + CombatSide(u, size) + MathF.Round(UiTokens.ActionCellGap * u));
    }

    /// <summary>The least bar width on <paramref name="metrics"/>: the Status row and a chat window of <paramref name="chatWidth"/>, with their margins.</summary>
    public static float Least(in HudMetrics metrics, float chatWidth, VitalsSize size = VitalsSize.Normal)
    {
        float u = UiTokens.Unit(metrics), margin = MathF.Round(UiTokens.ScreenMargin * u);
        return MathF.Ceiling(Math.Max(RowWidth(u, size) + 2 * (margin + MathF.Round(SectionInset * u)), chatWidth + 2 * margin));
    }

    /// <summary>The most bar width on a screen <paramref name="width"/> pixels wide: the view beside it keeps its least share.</summary>
    public static float Most(float width) => MathF.Floor(Math.Max(0f, width - Math.Max(MinWorldPixels, width * MinWorldShare)));

    /// <summary>
    /// DV790: where Info's band stands in the Status pane: over the row of vitals and buttons (false) or under it. The developer readout's extra height
    /// comes out of the map above, so the pane's top rises and its bottom stays; with the band over the row, the row at the pane's bottom stays where
    /// it is on screen when F3 opens and the band grows upward. Under the row (true) the row would rise with the pane's top. Used once, where the
    /// band's and the row's tops are computed.
    /// </summary>
    public const bool InfoBelowVitals = false;

    /// <summary>DV787: a docked Container section's body, reference pixels high (one row of five cells and its header line).</summary>
    public const float ContainerBody = 113f;

    /// <summary>
    /// The docked layout on <paramref name="metrics"/>: a bar of <paramref name="preferred"/> pixels (0: the width rule's, <see cref="BarWidth"/> times
    /// the unit) kept from <see cref="Least"/> to <see cref="Most"/>, at <paramref name="side"/>; null where the least is more than the most (a
    /// narrow screen at a large HUD scale: the upstream layout then). The chat window is at least <paramref name="chatWidth"/> wide; the minimap at
    /// most <paramref name="minimapSide"/> floating (0: none). <paramref name="infoOpen"/>: the developer readout, which grows Info;
    /// <paramref name="wornOpen"/>: the Worn block shown. DV787: the modules as <paramref name="arrangement"/> has them (null: the defaults), the
    /// Container only while <paramref name="containerOpen"/>. DV790: the Status pane at <paramref name="vitals"/> with tg's key buttons in its row while
    /// <paramref name="keys"/>, with Info's band (the version line, the ping, the readout) in the same pane, the alert chips in a column at the bar's inner edge; DV791: the
    /// bottom row with the belt's cells while <paramref name="beltCells"/>.
    /// </summary>
    public static DockedLayout Docked(in HudMetrics metrics, float preferred, float chatWidth, float minimapSide, DockSide side = DockSide.Right,
        ViewCentring centring = ViewCentring.Free, bool infoOpen = false, int chips = 0, bool wornOpen = false, HudArrangement arrangement = null,
        bool containerOpen = false, bool keys = false, VitalsSize vitals = VitalsSize.Normal, bool beltCells = false,
        int mapHeightPercent = 0, int statusHeightPercent = 0, int chatHeightPercent = 0,
        IReadOnlySet<TgKeyButton> visibleKeys = null, IReadOnlySet<LiveHudRole> visibleVitals = null,
        HandsArrangement handsArrangement = HandsArrangement.Together, bool storageSlots = true, bool wornTab = true, bool floorSquare = false)
    {
        float u = UiTokens.Unit(metrics), margin = MathF.Round(UiTokens.ScreenMargin * u), gap = MathF.Round(SectionGap * u);
        float head = MathF.Round(SectionHeading * u), inset = MathF.Round(SectionInset * u), pad = MathF.Round(SectionPad * u), statusPad = MathF.Round(StatusPad * u);
        float least = Least(metrics, chatWidth, vitals), most = Most(metrics.Width);
        if (least > most)
            return null;
        arrangement ??= new HudArrangement();
        float w = MathF.Round(Math.Clamp(preferred > 0f ? preferred : Math.Max(MathF.Round(BarWidth * u), least), least, most));
        bool right = side == DockSide.Right;
        var bar = new HudRect(right ? metrics.Width - w : 0f, 0f, w, metrics.Height);
        var world = new HudRect(right ? 0f : w, 0f, metrics.Width - w, metrics.Height);
        // DV786: Free space centres the view in what the bar leaves; Screen middle keeps it on the screen's middle (no lens shift, more of the view
        // on the side away from the bar), the hands' row centred there in the widest span round it clear of the worn button at the view's left
        bool screenMiddle = centring == ViewCentring.Screen;
        float middleX = screenMiddle ? metrics.Width / 2f : world.Left + world.Width / 2f;
        float clearLeft = world.Left + margin + MathF.Round(UiTokens.HotbarSlot * u) + gap, reach = Math.Min(middleX - clearLeft, world.Right - middleX);
        var handsRoom = screenMiddle ? new HudRect(middleX - reach, 0f, 2f * reach, metrics.Height) : world;

        float left = bar.Left + margin, inner = w - 2 * margin;
        float cell = MathF.Round(UiTokens.HotbarSlot * u), vGap = MathF.Round(UiTokens.VitalsMargin * u), cellGap = MathF.Round(UiTokens.ActionCellGap * u);
        float chipCell = MathF.Round(UiTokens.AlertChip * u), chipGap = MathF.Round(UiTokens.AlertChipGap * u);
        // the Status pane: the four icons at the size's scale and tg's combat toggle in a row, the key buttons' line under them while shown
        int scale = VitalsScale(u, vitals);
        float iconSide = HudMetrics.IconPixels * scale, combatSide = CombatSide(u, vitals);
        (float keyWidth, float keyHeight) = KeySize(u, vitals);
        float iconAdvance = iconSide - MathF.Floor(iconSide / 8f) + cellGap;
        bool floorShown = visibleKeys?.Contains(TgKeyButton.FloorChanger) == true;
        if (visibleKeys != null)
        {
            keyWidth = Math.Max(0f, KeyColumns.Count(column => column.Any(visibleKeys.Contains)) * (combatSide + cellGap) - cellGap);
        }
        int vitalCount = visibleVitals?.Count ?? 4;
        bool combatShown = visibleVitals == null || visibleVitals.Contains(LiveHudRole.CombatToggle);
        if (visibleVitals != null && combatShown)
            vitalCount--;
        float vitalWidth = vitalCount == 0 ? 0f : (vitalCount - 1) * iconAdvance + iconSide;
        float combatWidth = combatShown ? combatSide + (keys ? cellGap : 0f) : 0f;
        bool flat = keys && arrangement.IsDocked(HudModule.Status)
            && inner - 2 * inset >= vitalWidth + (vitalCount > 0 ? cellGap : 0f) + combatWidth + keyWidth;
        float vitalBand = vitalCount > 0 ? iconSide : 0f;
        float actionBand = combatShown || keys ? combatSide : 0f;
        float band = Math.Max(vitalBand, actionBand);
        float actionOffset = vitalCount == 0 ? 0f : band + vGap;
        float rowHeight = keys && !flat ? actionOffset + keyHeight : band;
        float statusHeight = rowHeight > 0f ? rowHeight + 2 * statusPad : 0f; // the row's own block; a floating Status is this tall
        float metricsHeight = metrics.Height;
        float Requested(int percent) => MathF.Round(percent / 100f * metricsHeight);
        float rowWidth = Math.Max(RowWidth(u, vitals), keyWidth + combatWidth) + 2 * inset;
        // the map's square in the pane; Info's band under the Status row: two lines, or the developer readout (DV790). A floating Status keeps no band.
        float dockedMap = inner - 2 * pad, infoFloor = MathF.Ceiling(InfoFolded * u), infoHeight = MathF.Ceiling((infoOpen ? InfoOpen : InfoFolded) * u);
        float statusBand = statusHeight > 0f && arrangement.IsDocked(HudModule.Status) ? infoHeight : 0f, paneStatus = statusHeight + statusBand;
        float actionUnit = UiTokens.ActionsUnit(metrics), actionCell = MathF.Round(UiTokens.HotbarSlot * actionUnit);
        float actionGap = MathF.Round(UiTokens.ActionCellGap * actionUnit), pagerWidth = MathF.Round(actionCell / 2f);
        HudRect ActionArea(float available, int columns)
        {
            int across = Math.Clamp((int)MathF.Floor((available - pagerWidth) / (actionCell + actionGap)), 1, columns);
            float width = across * (actionCell + actionGap) - actionGap;
            float height = (int)Math.Ceiling((double)ActionSlots.Count / across) * (actionCell + actionGap) - actionGap;
            return new HudRect(0f, 0f, width, height);
        }
        HudRect dockedActions = ActionArea(inner - 2 * pad, ActionColumns);
        List<HudModule> tabs = arrangement.PaneTabs;
        if (minimapSide <= 0f)
            tabs.Remove(HudModule.Map);
        HudModule showing = tabs.FirstOrDefault(HudModule.Chat);
        bool Present(HudModule m) => m switch
        {
            HudModule.Map => false, // a tab of the pane, or floating
            HudModule.Container => containerOpen,
            HudModule.Info => false, // never a module: its band is part of Status
            HudModule.Pane => tabs.Count > 0,
            HudModule.Status => statusHeight > 0f,
            _ => true,
        };
        // with the map floating the Pane is gone and Status takes a heading of its own, for the strip's buttons
        bool statusHeaded = !Present(HudModule.Pane);
        float BodyHeight(HudModule m) => m switch
        {
            HudModule.Status => paneStatus,
            HudModule.Pane => dockedMap + 2 * pad,
            HudModule.Actions => dockedActions.Height + 2 * pad,
            _ => MathF.Round(ContainerBody * u),
        };

        // the docked panes, full-width rows top to bottom a gap apart: Status with no header, the tabbed pane under its tab strip, the others under
        // their headers; Chat last, with what the others leave; the map's square cut to leave Chat half the bar between its margins
        float chatBottom = metrics.Height - margin, halfBar = (metrics.Height - 2 * margin) / 2f;
        float minChat = Math.Min(halfBar, MathF.Round(ChatPlace.MinHeight * metrics.Height / 1080f));
        float chatReserve = chatHeightPercent == 0 ? halfBar : Math.Clamp(Requested(chatHeightPercent), minChat, 2 * halfBar);
        float fixedHeight = arrangement.Docked.Where(m => m != HudModule.Chat && Present(m))
            .Sum(m => (m == HudModule.Status && !statusHeaded ? 0f : head) + (m == HudModule.Pane ? 0f : BodyHeight(m)) + gap);
        float minMap = MinMapBody(u);
        float mapHeight = showing == HudModule.Map ? dockedMap + 2 * pad : 0f;
        if (mapHeight > 0f && mapHeightPercent != 0)
            mapHeight = Math.Max(minMap, Requested(mapHeightPercent));
        if (arrangement.IsDocked(HudModule.Status) && statusHeightPercent != 0)
        {
            float extra = Math.Clamp(Requested(statusHeightPercent) - paneStatus, 0f,
                Math.Max(0f, 2 * halfBar - fixedHeight - (mapHeight > 0f ? minMap : 0f) - (chatHeightPercent == 0 ? minChat : chatReserve)));
            paneStatus += extra;
            fixedHeight += extra;
            if (extra > 0f && chatHeightPercent == 0)
                chatReserve = minChat;
        }
        if (mapHeightPercent != 0 && chatHeightPercent == 0)
            chatReserve = minChat;
        float needed = fixedHeight + mapHeight + chatReserve - 2 * halfBar;
        float mapCut = Math.Clamp(needed, 0f, Math.Max(0f, mapHeight - minMap));
        // the map already at its least and Chat still under half: Info's band gives up the room left, never going under its folded height
        float bandCut = statusBand > infoFloor ? Math.Clamp(needed - mapCut, 0f, statusBand - infoFloor) : 0f;
        (statusBand, paneStatus, fixedHeight) = (statusBand - bandCut, paneStatus - bandCut, fixedHeight - bandCut);
        // With a fixed chat height, the visible map pane takes the remaining height.
        HudModule flexible = arrangement.IsDocked(HudModule.Pane) && Present(HudModule.Pane) ? HudModule.Pane : HudModule.Chat;
        float spare = chatHeightPercent == 0 ? 0f : Math.Max(0f, 2 * halfBar - fixedHeight - mapHeight + mapCut - chatReserve);
        var modules = new List<DockModule>(7);
        var paneTabs = new List<(HudModule Tab, HudRect Rect)>(2);
        float y = margin;
        HudRect chat = default, mapSquare = default;
        foreach (HudModule m in arrangement.Docked)
        {
            if (m == HudModule.Chat)
            {
                chat = new HudRect(left, y, inner, Math.Max(0f, chatBottom - y));
                modules.Add(new DockModule(m, true, chat, default));
                continue;
            }
            if (!Present(m))
                continue;
            bool headless = m == HudModule.Status && !statusHeaded;
            float top = headless ? y : y + head, height = m == HudModule.Pane && mapHeight > 0f ? mapHeight - mapCut : BodyHeight(m);
            if (m == flexible)
                height += spare;
            var body = new HudRect(left, top, inner, height);
            var heading = headless ? default : new HudRect(left, y, inner, head);
            modules.Add(new DockModule(m, true, body, heading));
            if (m == HudModule.Pane)
            {
                float tabWidth = MathF.Round(PaneTabWidth * u);
                for (int i = 0; i < tabs.Count; i++)
                    paneTabs.Add((tabs[i], new HudRect(left + i * (tabWidth + pad), y, tabWidth, head)));
                if (showing == HudModule.Map) // square at the pane's inner width, cut on a short screen (the map shows the band round the player)
                    mapSquare = new HudRect(left + pad, body.Top + pad, dockedMap, body.Height - 2 * pad);
            }
            y = body.Bottom + gap;
        }

        // the alert chips: a column over the view against the bar's inner edge, from the top down
        float chipLeft = right ? bar.Left - chipGap - chipCell : bar.Right + chipGap;
        var chipsAt = new HudRect(chipLeft, margin, chipCell, metrics.Height - 2 * margin);

        // the floating pieces at their saved places (kept on the screen and off the bar) or their defaults: the action slots in one row over the
        // view's top left; the map at the view's top right beside the alert column; the Status row at the view's bottom right over the hands and
        // their hint strip
        HandsLayout hands = LiveHud.Hands(metrics, true, false, LiveHud.Layout(metrics, human: true), 1f, arrangement: handsArrangement, storageEnds: storageSlots, within: handsRoom, beltCells: beltCells);
        HudRect span = LiveHud.HintSpan(metrics, hands);
        float actionsLeft = !right && chips > 0 ? chipLeft + chipCell + chipGap : world.Left + margin;
        float actionsRight = right && chips > 0 ? chipLeft - chipGap : world.Right - margin;
        HudRect actionsAt = ActionArea(actionsRight - actionsLeft, ActionSlots.Count) with { Left = actionsLeft, Top = margin };
        float mapSide = MathF.Floor(Math.Min(minimapSide, world.Width - 2 * margin));
        float mapRight = right ? chipLeft - MathF.Round(8f * u) : world.Right - margin;
        var mapAt = mapSide <= 0f ? default : new HudRect(mapRight - mapSide, margin, mapSide, mapSide);
        float statusBottom = (span.Right > world.Right - margin - rowWidth ? Math.Min(hands.Left.Top, span.Top) : hands.Left.Top) - margin;
        var statusAt = new HudRect((right ? chipLeft - chipGap : world.Right - margin) - rowWidth, statusBottom - statusHeight, rowWidth, statusHeight);
        HudMetrics screenMetrics = metrics;
        HudRect Place(HudModule m, HudRect fallback)
        {
            if (!arrangement.Floating.TryGetValue(m, out (int X, int Y) saved))
                return fallback;
            (float x, float top) = HudArrangement.FromReference(saved, fallback.Width, screenMetrics, side);
            return Clear(new HudRect(x, top, fallback.Width, fallback.Height), screenMetrics, bar);
        }
        foreach (HudModule m in new[] { HudModule.Status, HudModule.Map, HudModule.Actions, HudModule.Container })
        {
            bool docked = m == HudModule.Map ? tabs.Contains(HudModule.Map) : arrangement.IsDocked(m);
            if (docked || m == HudModule.Status && statusHeight <= 0f || m == HudModule.Container && !containerOpen || m == HudModule.Map && mapSide <= 0f)
                continue;
            HudRect body = m switch
            {
                HudModule.Status => Place(m, statusAt),
                HudModule.Map => Place(m, mapAt),
                HudModule.Actions => Place(m, actionsAt),
                _ => arrangement.Floating.ContainsKey(m) ? Place(m, default) : default, // the compact view's own place unless moved
            };
            modules.Add(new DockModule(m, false, body, body.Height > 0f || m == HudModule.Container ? new HudRect(body.Left, body.Top - head, body.Width, head) : default));
        }
        var layout = new DockedLayout(bar, world, default, default, chat, default, default, chipsAt, chipCell, chipGap, default, default, default, default, 0f,
            cellGap, modules) { PaneTabs = paneTabs, PaneShowing = showing, MapCut = mapCut };
        DockModule status = layout.Of(HudModule.Status), actions = layout.Of(HudModule.Actions);
        DockModule container = layout.Of(HudModule.Container), floatingMap = layout.Of(HudModule.Map);

        // the Status row in its body: the icons and the toggle left to right, centred on the band, squeezed together where the row is short (tg's
        // pictures carry transparent margins); the key buttons' line under them from the left
        // DV790: Info's band across the docked Status pane's inner width, over the row (or under it), the row at the pane's bottom (or its top)
        HudRect row = status.Body;
        HudRect infoBody = statusBand > 0f ? new HudRect(row.Left, InfoBelowVitals ? row.Top + statusHeight : row.Top, row.Width, statusBand) : default;
        float rowTop = statusBand > 0f && !InfoBelowVitals ? row.Bottom - statusHeight : row.Top;
        float x0 = row.Left + inset, top0 = rowTop + statusPad, middle = top0 + band / 2f;
        float iconGap = flat || visibleVitals != null ? iconAdvance - iconSide
            : Math.Clamp(MathF.Floor((row.Width - 2 * inset - combatSide - 4 * iconSide) / 4f), -MathF.Floor(iconSide / 8f), vGap);
        HudRect Square(float at, float s) => new(at, MathF.Round(middle - s / 2f), s, s);
        float nextIcon = x0;
        HudRect Vital(LiveHudRole kind)
        {
            if (visibleVitals != null && !visibleVitals.Contains(kind))
                return default;
            HudRect square = Square(nextIcon, iconSide);
            nextIcon = square.Right + iconGap;
            return square;
        }
        HudRect doll = Vital(LiveHudRole.Doll), health = Vital(LiveHudRole.Health), mood = Vital(LiveHudRole.Mood), stamina = Vital(LiveHudRole.Stamina);
        float actionX = keys && !flat || vitalCount == 0 ? x0 : nextIcon - iconGap + (flat ? cellGap : iconGap);
        float actionY = keys && !flat ? top0 + actionOffset : Square(actionX, combatSide).Top;
        var combat = combatShown ? new HudRect(actionX, actionY, combatSide, combatSide) : default;
        float availableKeys = Math.Max(0f, row.Right - inset - actionX - combatWidth);
        var keyPlace = keys ? new HudRect(actionX + combatWidth, actionY, Math.Min(availableKeys, keyWidth), keyHeight) : default;

        (HudRect tab, HudRect worn, _, _) = wornTab ? WornPlaces(metrics, world, wornOpen) : default;
        if (worn.Width > 0f && worn.Left < span.Right && span.Left < worn.Right && worn.Bottom > span.Top - gap) // above the hint strip's largest place too
            worn = worn with { Top = span.Top - gap - worn.Height };

        // DEVIATION(DV793): the zone selector stays beside the bar, clear of the hands, chips and worn slot panel.
        float tile = MathF.Round(metrics.Tile), zoneBottom = metrics.Height - MathF.Round(5f * tile / HudMetrics.IconPixels);
        float zoneTop = zoneBottom - tile, edge = right ? bar.Left : bar.Right, zoneLeft = 0f;
        // the floor changer stands flush on the selector and the utility squares on it, so the three move outward as one column
        float floorHeight = !floorShown ? 0f : floorSquare ? tile : MathF.Round(tile / 2f);
        float columnTop = zoneTop - tile - floorHeight - cellGap;
        List<HudRect> taken = ChipRow(layout, chips).Concat(new[] { tab, worn, status.Docked ? default : status.Body, hands.Left, hands.Right, hands.Hotbar, span })
            .Where(r => r.Width > 0f && r.Bottom > columnTop && r.Top < zoneBottom).ToList();
        for (bool moved = true; moved;)
        {
            zoneLeft = right ? edge - chipGap - tile : edge + chipGap;
            HudRect over = taken.FirstOrDefault(r => r.Left < zoneLeft + tile && zoneLeft < r.Right);
            if (moved = over.Width > 0f)
                edge = right ? over.Left : over.Right;
        }
        var zone = new HudRect(zoneLeft, zoneBottom - tile, tile, tile);
        // DEVIATION(DV793): the floor changer is Docked's own piece over the view, flush on top of the zone selector
        var floorChanger = floorShown ? new HudRect(zoneLeft, zoneTop - floorHeight, tile, floorHeight) : default;
        HudRect actionArea = actions.Docked ? dockedActions with { Left = actions.Body.Left + pad, Top = actions.Body.Top + pad } : actions.Body;
        return layout with
        {
            Info = infoBody, Status = status.Body, Vitals = new LiveHudLayout(doll, scale, true, health, mood, scale, stamina), Combat = combat,
            Actions = actionArea, Minimap = mapSquare.Width > 0f ? mapSquare : floatingMap.Body, Container = container.Body, WornTab = tab, Worn = worn,
            ViewMiddleX = middleX, HandsRoom = handsRoom, WornCell = wornOpen ? cell : 0f, Keys = keyPlace, KeyCell = keys ? combatSide : 0f, KeysFlat = flat,
            ZoneSelector = zone, FloorChanger = floorChanger, KeyGap = cellGap,
            Pager = new HudRect(actionArea.Left + Math.Min(ActionSlots.Count, MathF.Floor((actionArea.Width + actionGap) / (actionCell + actionGap))) * (actionCell + actionGap),
                actionArea.Top, pagerWidth, actionCell),
        };
    }

    /// <summary>
    /// DV782: the docked map's canvas, its own pixels, drawn at <paramref name="scale"/> (the floating map's, screen lines over 1080) to fill
    /// <paramref name="place"/> exactly: the minimap size setting is the floating map's and changes nothing in the pane.
    /// </summary>
    public static (float Width, float Height) DockedMapCanvas(HudRect place, float scale) => (place.Width / scale, place.Height / scale);

    private static float MinMapBody(float unit) => MathF.Round(48f * unit) + 2 * MathF.Round(SectionPad * unit);

    /// <summary>A Map grip drag adjusts its share of the space it shares with manually sized Chat.</summary>
    public static (int Map, int Chat) ResizeMapSplit(in HudMetrics metrics, float combinedHeight, float requestedMap)
    {
        float height = metrics.Height;
        float minMap = MinMapBody(UiTokens.Unit(metrics));
        float maxMap = Math.Max(minMap, combinedHeight - ChatPlace.MinHeight * height / HudArrangement.ReferenceHeight);
        float map = Math.Clamp(requestedMap, minMap, maxMap);
        return (Math.Clamp((int)MathF.Round(map * 100f / height), 1, 100),
            Math.Clamp((int)MathF.Round((combinedHeight - map) * 100f / height), 1, 100));
    }

    /// <summary>
    /// DV782: where the App's version line stands docked: Info's body while it shows, else the view's top right, so it never covers the bar's tab
    /// strip or panes.
    /// </summary>
    public static HudRect VersionRoom(DockedLayout dock) => dock.Info.Width > 0f ? dock.Info : dock.World with { Height = 0f };
    /// <summary>
    /// DV783, DV789: tg's inventory button (the worn tab) at its own place (tg's <c>ui_inventory</c>) on <paramref name="room"/> (the docked view; the
    /// screen in the upstream layout), a slot cell at its bottom left, and the Worn block above it, left-aligned with it, while
    /// <paramref name="open"/> (empty, with no cell, while closed): tg's clothing slots in cells of the bar's size a storage gap apart.
    /// </summary>
    private static (HudRect Tab, HudRect Block, float Cell, float Gap) WornPlaces(in HudMetrics metrics, HudRect room, bool open)
    {
        float u = UiTokens.Unit(metrics), cell = MathF.Round(UiTokens.HotbarSlot * u), gap = MathF.Round(UiTokens.ActionCellGap * u);
        float margin = MathF.Round(UiTokens.ScreenMargin * u);
        // DV792: docked, the view's bottom left corner at the screen margin; the upstream layout's at tg's own place
        var tab = new HudRect(room.Left + margin, room.Bottom - margin - cell, cell, cell);
        (float width, float height) = (WornColumns * cell + (WornColumns - 1) * gap, WornRows * cell + (WornRows - 1) * gap);
        var block = open ? new HudRect(tab.Left, tab.Top - MathF.Round(SectionGap * u) - height, width, height) : default;
        return (tab, block, open ? cell : 0f, gap);
    }

    /// <summary>DV788: which of tg's key buttons an icon state is (screen_objects.dm's states, either of a button's two); null for any other.</summary>
    public static TgKeyButton? KeyButtonOf(string state) => state switch
    {
        "pull" or "pull0" => TgKeyButton.Pull,
        "act_resist" => TgKeyButton.Resist,
        "act_rest" or "act_rest_on" => TgKeyButton.Rest,
        "act_throw" or "act_throw_on" => TgKeyButton.Throw,
        "running" or "walking" => TgKeyButton.Run,
        "floor_change" or "floor_change_v" => TgKeyButton.FloorChanger,
        "act_drop" => TgKeyButton.Drop,
        "act_swap" => TgKeyButton.Swap,
        _ => null,
    };

    // DV790: run or walk in a whole cell, then pull over throw, rest over resist and drop over swap. The floor changer is not in the row: it stands over the view above the zone selector.
    private static readonly TgKeyButton[][] KeyColumns =
    {
        new[] { TgKeyButton.Run }, new[] { TgKeyButton.Pull, TgKeyButton.Throw }, new[] { TgKeyButton.Rest, TgKeyButton.Resist },
        new[] { TgKeyButton.Drop, TgKeyButton.Swap },
    };


    /// <summary>
    /// DV788, DV790: where each shown key button's drawn part stands in the key buttons' line (<see cref="DockedLayout.Keys"/>), screen pixels: each
    /// column <see cref="DockedLayout.KeyCell"/> wide, a lone button a whole square cell, a pair half-height cells 2 px apart; each drawn part
    /// (<paramref name="art"/>, tg pixels: the state's own bounds in the theme's sheet) fitted to its cell and centred in it. A button not in
    /// <paramref name="art"/> leaves its cell empty.
    /// </summary>
    public static Dictionary<TgKeyButton, HudRect> KeyRowPlaces(DockedLayout dock, IReadOnlyDictionary<TgKeyButton, (float Width, float Height)> art)
    {
        var places = new Dictionary<TgKeyButton, HudRect>();
        float cell = dock.KeyCell, half = MathF.Floor(cell / 2f) - 1f;
        if (cell <= 0f)
            return places;
        TgKeyButton[][] columns = KeyColumns.Where(column => column.Any(art.ContainsKey)).ToArray();
        bool floor = dock.FloorChanger.Width > 0f && art.ContainsKey(TgKeyButton.FloorChanger);
        float total = columns.Length * cell + (columns.Length - 1) * dock.KeyGap;
        float scale = total > 0f ? Math.Min(1f, dock.Keys.Width / total) : 1f;
        float x = dock.Keys.Left, width = cell * scale;
        foreach (TgKeyButton[] column in columns)
        {
            for (int i = 0; i < column.Length; i++)
                if (art.TryGetValue(column[i], out var drawn))
                    places[column[i]] = FitArt(column.Length == 1 ? new HudRect(x, dock.Keys.Top, width, cell)
                        : new HudRect(x, i == 0 ? dock.Keys.Top : dock.Keys.Bottom - half, width, half), drawn);
            x += width + dock.KeyGap * scale;
        }
        if (floor)
            places[TgKeyButton.FloorChanger] = FitArt(dock.FloorChanger, art[TgKeyButton.FloorChanger]);
        return places;
    }

    /// <summary>DV790: a drawn part of <paramref name="art"/> (tg pixels) at the largest scale that fits <paramref name="cell"/>, centred in it.</summary>
    public static HudRect FitArt(HudRect cell, (float Width, float Height) art)
    {
        float k = Math.Min(cell.Width / art.Width, cell.Height / art.Height), w = MathF.Round(art.Width * k), h = MathF.Round(art.Height * k);
        return new HudRect(cell.Left + MathF.Round((cell.Width - w) / 2f), cell.Top + MathF.Round((cell.Height - h) / 2f), w, h);
    }

    /// <summary>
    /// DV788: where a key button's whole picture (<paramref name="pixelWidth"/> x <paramref name="pixelHeight"/> tg pixels, its icon square's lower
    /// left corner at (<paramref name="originX"/>, <paramref name="originY"/>)) is drawn so that its drawn part <paramref name="art"/> (tg pixels from
    /// its icon square's top left) lands on <paramref name="place"/>, at the scale that fits it there.
    /// </summary>
    public static HudRect KeyPicture(HudRect place, HudRect art, int pixelWidth, int pixelHeight, int originX, int originY)
    {
        float sx = place.Width / art.Width, sy = place.Height / art.Height;
        return new(place.Left - (art.Left + originX) * sx, place.Top - (art.Top + pixelHeight - originY - HudMetrics.IconPixels) * sy, pixelWidth * sx, pixelHeight * sy);
    }

    /// <summary>
    /// DV787: a floating piece kept on the screen and off the bar: moved in from the screen's edges, and one over the bar slid clear of it to the
    /// bar's inner edge.
    /// </summary>
    public static HudRect Clear(HudRect piece, in HudMetrics metrics, HudRect bar)
    {
        float x = Math.Clamp(piece.Left, 0f, Math.Max(0f, metrics.Width - piece.Width)), y = Math.Clamp(piece.Top, 0f, Math.Max(0f, metrics.Height - piece.Height));
        if (x < bar.Right && bar.Left < x + piece.Width)
            x = bar.Left > 0f ? bar.Left - piece.Width : bar.Right;
        return piece with { Left = x, Top = y };
    }

    /// <summary>
    /// DV787: where a module dropped at screen height <paramref name="y"/> on the bar lands among the docked modules: before the first whose
    /// header's middle is under it, never after Chat.
    /// </summary>
    public static int DropIndex(DockedLayout dock, float y)
    {
        int index = 0;
        foreach (DockModule m in dock.Modules.Where(m => m.Docked && m.Module != HudModule.Chat))
        {
            // the middle of its header; DV790: the Status pane has none, its top edge
            if (y < (m.Heading.Height > 0f ? m.Heading.Top + m.Heading.Height / 2f : m.Body.Top))
                return index;
            index++;
        }
        return index;
    }

    /// <summary>DV787: the line across the bar that shows where a drop at <paramref name="index"/> (<see cref="DropIndex"/>) lands: in the gap above that module, or above Chat.</summary>
    public static HudRect DropLine(DockedLayout dock, int index, float thickness, float gap)
    {
        DockModule[] docked = dock.Modules.Where(m => m.Docked).ToArray();
        DockModule at = docked[Math.Min(index, docked.Length - 1)];
        float top = at.Module == HudModule.Chat || at.Heading.Height <= 0f ? at.Body.Top : at.Heading.Top;
        return new HudRect(at.Body.Left, MathF.Round(top - gap / 2f - thickness / 2f), at.Body.Width, thickness);
    }

    /// <summary>
    /// DV787: why docking is refused in <paramref name="candidate"/> (the layout with the module docked), or null when it is allowed: Chat is never
    /// less than half the bar's height between its margins (the spec's 520 of 1040 at 1080 lines); DV790: nor is the map's square cut more than the
    /// default arrangement cuts it (<paramref name="defaultCut"/>: only a short screen cuts it) to make room for another piece.
    /// </summary>
    public static string DockRefusal(DockedLayout candidate, HudModule module, float defaultCut = 0f)
        => candidate == null || candidate.Chat.Height >= candidate.Bar.Height / 2f - (candidate.Bar.Bottom - candidate.Chat.Bottom)
            && (candidate.MapCut <= defaultCut + 0.5f || module == HudModule.Map) ? null
            : $"No room to dock the {Title(module).ToLowerInvariant()}: the chat would be under half the bar. Float another piece first.";

    /// <summary>A module's section title and name tab.</summary>
    public static string Title(HudModule module) => module switch
    {
        HudModule.Pane => string.Empty,
        _ => module.ToString(),
    };

    /// <summary>
    /// DV790: the alert chips: <paramref name="count"/> squares in tg's order in a column over the view against the bar's inner edge
    /// (<see cref="DockedLayout.ChipsAt"/>), from the top down, a chip gap apart; a further column beside it where one runs out of height.
    /// </summary>
    public static List<HudRect> ChipRow(DockedLayout dock, int count)
    {
        var chips = new List<HudRect>(Math.Max(0, count));
        float step = dock.ChipCell + dock.ChipGap;
        int perColumn = Math.Max(1, (int)MathF.Floor((dock.ChipsAt.Height + dock.ChipGap) / step));
        float away = dock.ChipsAt.Left < dock.Bar.Left ? -step : step; // further columns away from the bar
        for (int i = 0; i < count; i++)
            chips.Add(new HudRect(dock.ChipsAt.Left + i / perColumn * away, dock.ChipsAt.Top + i % perColumn * step, dock.ChipCell, dock.ChipCell));
        return chips;
    }

    /// <summary>
    /// DEVIATION(DV784): the docked bar's sections, each a frame round its body with its heading over it (<see cref="SectionHeading"/> high): every
    /// docked module but Chat, top to bottom (DV787). The chat window's own title bar is the Chat section's header.
    /// </summary>
    public static List<DockSection> Sections(DockedLayout dock)
    {
        var sections = new List<DockSection>(5);
        if (dock == null)
            return sections;
        foreach (DockModule m in dock.Modules.Where(m => m.Docked && m.Module != HudModule.Chat))
            sections.Add(new DockSection(Title(m.Module), m.Body, m.Heading));
        return sections;
    }

    /// <summary>
    /// The stat panel window's first place (before the player moves it): under the minimap's first place <paramref name="minimap"/>, or right of
    /// it when it does not fit under it, kept on the screen. tg opens the stat panel at login (D430), and the minimap shows from the join
    /// (D315): neither covers the other.
    /// </summary>
    public static HudRect StatPanelPlace(HudRect minimap, float screenWidth, float screenHeight, float width, float height, float gap)
    {
        float below = minimap.Bottom + gap;
        if (below + height <= screenHeight - gap)
            return new HudRect(minimap.Left, below, width, height);
        float right = Math.Max(0f, Math.Min(minimap.Right + gap, screenWidth - width));
        return new HudRect(right, minimap.Top, width, Math.Max(1f, Math.Min(height, screenHeight - gap - minimap.Top)));
    }

    /// <summary>DV785: where the command verbs' button (tg's stat panel tabs) stands in the docked layout: at the right end of the Info section's header <paramref name="heading"/>, centred on it.</summary>
    public static HudRect CommandsPlace(HudRect heading, float width, float height)
        => new(heading.Right - width, MathF.Round(heading.Top + (heading.Height - height) / 2f), width, height);

    /// <summary>
    /// DV790: the strip the Settings, lock and Commands buttons stand on: the Map pane's heading, else a docked Status pane's (the map floating); none
    /// (empty) while both float, since a floating Status's heading is its drag tab.
    /// </summary>
    public static HudRect Strip(DockedLayout dock)
        => dock == null ? default : dock.Of(HudModule.Pane).Heading.Width > 0f ? dock.Of(HudModule.Pane).Heading
            : dock.Of(HudModule.Status).Docked ? dock.Of(HudModule.Status).Heading : default;

    /// <summary>
    /// DV790: whether the panes are locked: the saved choice, unless there is no <see cref="Strip"/> to show the lock button on (the map and Status both
    /// floating), when it is ignored so a saved lock never leaves the panes undraggable with no way to unlock them there.
    /// </summary>
    public static bool PanesLocked(bool saved, DockedLayout dock) => saved && (dock == null || Strip(dock).Width > 0f);

    /// <summary>DV790: a pane tab's width, reference pixels: the tabs stand side by side from the strip's left, a section pad apart.</summary>
    public const float PaneTabWidth = 40f;

    /// <summary>DV790: the strip's buttons' (Settings, Commands) and tabs' text size at <paramref name="unit"/>.</summary>
    public static int StripFont(float unit) => Math.Max(8, (int)MathF.Round(SectionHeading * 0.75f * unit));

    /// <summary>
    /// DV790: a button <paramref name="width"/> pixels wide on the strip <paramref name="strip"/> with its right edge a section pad left of
    /// <paramref name="right"/> (the strip's right end, or the next button's left), as tall as the strip less the frame's line under it, so every
    /// button on the strip shares one baseline and stays off the pane's frame.
    /// </summary>
    public static HudRect StripButton(HudRect strip, float unit, float right, float width)
    {
        float pad = MathF.Round(SectionPad * unit), line = Math.Max(1f, MathF.Round(unit));
        return new HudRect(right - pad - width, strip.Top, width, strip.Height - line);
    }

    /// <summary>
    /// DV785: the font size a one-line text of <paramref name="width"/> pixels at <paramref name="size"/> is drawn at to fit <paramref name="room"/>
    /// pixels (the version tag in the docked Info section): its own size where it fits, else smaller by the share it overflows, at least 1.
    /// </summary>
    public static int FitFont(int size, float width, float room) => width <= room || width <= 0f ? size : Math.Max(1, (int)(size * room / width));

    /// <summary>The docked action slots: <see cref="ActionSlots.Count"/> cells of <paramref name="cell"/> in rows filling <paramref name="area"/>'s width, <see cref="UiTokens.ActionCellGap"/> apart.</summary>
    public static HudRect[] ActionGrid(HudRect area, float cell, float unit)
    {
        float gap = MathF.Round(UiTokens.ActionCellGap * unit);
        int perRow = Math.Max(1, (int)MathF.Floor((area.Width + gap) / (cell + gap)));
        var grid = new HudRect[ActionSlots.Count];
        for (int i = 0; i < grid.Length; i++)
            grid[i] = new HudRect(area.Left + i % perRow * (cell + gap), area.Top + i / perRow * (cell + gap), cell, cell);
        return grid;
    }
}

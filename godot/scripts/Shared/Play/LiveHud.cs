using Anomaly.Client.Shared.Icons;
using Anomaly.Core.DmShim;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Owner: ui-overhaul.md section 6 (package 2, slices B to E). Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// The server still computes tg's screen entries and a click still goes to them (D107 as revised by ui-overhaul.md section 1); the client
// re-places some of them. The doll only shows injuries: targeting is where the player looks, so tg's zone selector
// shows only while the cursor is free. Slice E: on the human HUD the vitals stand bare at the right edge, tg's combat toggle is in the corner
// and tg's buttons that a key does are neither drawn nor clicked.

/// <summary>What a screen entry is for the live HUD.</summary>
public enum LiveHudRole : byte
{
    /// <summary>Drawn at tg's <c>screen_loc</c> as before.</summary>
    Tg,

    /// <summary>tg's health doll (its appearance holds the doll's zone states, <see cref="HudReader"/>): re-placed (<see cref="LiveHud.Layout"/>).</summary>
    Doll,

    /// <summary>
    /// tg's target zone selector (icon state <c>zone_sel</c>): at tg's place in cursor mode only (<see cref="LiveHud.Shown"/>); in the captured view
    /// targeting is where the player looks.
    /// </summary>
    ZoneSelector,

    /// <summary>tg's combat toggle (icon state <c>combat</c> or <c>combat_off</c>): tg's own picture; slice E: on the human HUD at tg's zone selector's place (<see cref="LiveHud.HumanPlace"/>).</summary>
    CombatToggle,

    /// <summary>tg's first hand box (<see cref="ScreenEntry.HandIndex"/> 1, a left hand): drawn as the native left hand box (slice C).</summary>
    LeftHand,

    /// <summary>tg's second hand box (<see cref="ScreenEntry.HandIndex"/> 2, a right hand): drawn as the native right hand box.</summary>
    RightHand,

    /// <summary>
    /// One of tg's bottom-bar slots (an inventory box outside the toggled inventory with tg's <c>ITEM_SLOT_SUITSTORE</c>, <c>ITEM_SLOT_ID</c>,
    /// <c>ITEM_SLOT_BELT</c>, <c>ITEM_SLOT_BACK</c>, <c>ITEM_SLOT_LPOCKET</c> or <c>ITEM_SLOT_RPOCKET</c>): drawn as the bar's cell 1 to 6
    /// (<see cref="LiveHud.BarCellOfSlot"/>), still tg's slot for clicks and drags (ui-overhaul.md section 10).
    /// </summary>
    BarSlot,

    /// <summary>
    /// Any other of tg's inventory slots (an inventory box with a slot id: the worn slots of tg's toggled inventory): under Tab only, in the character panel's cell for its slot (<see cref="TabInventory.CellOf"/>; slice 4A).
    /// </summary>
    WornSlot,

    /// <summary>tg's inventory toggle (icon state <c>toggle</c> or <c>toggle_active</c>), which only the human HUD has: its presence marks the human HUD; slice E: not drawn there (the inventory key, I).</summary>
    InventoryToggle,

    /// <summary>
    /// One of tg's alerts (<c>/atom/movable/screen/alert</c>: in no HUD group, its icon tg's <c>screen_alert.dmi</c>, or the <c>template</c> state
    /// of the player's HUD style for an alert that takes it, or any picture at one of tg's five alert places): drawn as a chip by the vitals
    /// (slice D, <see cref="LiveHud.AlertStack"/>).
    /// </summary>
    Alert,

    /// <summary>tg's health indicator (<c>healths</c> at <c>ui_health</c>): under the doll in the full vitals stack (<see cref="LiveHud.VitalSquare"/>).</summary>
    Health,

    /// <summary>tg's mood face (<c>ui_mood</c>): under the health indicator, alone.</summary>
    Mood,

    /// <summary>tg's hunger bar (<c>ui_hunger</c>): slice E, the first status chip after the alerts while the full stack is shown and tg draws it.</summary>
    Hunger,

    /// <summary>tg's stamina indicator (<c>ui_stamina</c>): under the mood face in the full vitals stack, in every state tg draws.</summary>
    Stamina,

    /// <summary>tg's internals indicator (<c>ui_internal</c>): a chip after the stamina chip while the full stack is shown and tg draws it.</summary>
    Internals,

    /// <summary>tg's suit cell indicator (<c>ui_spacesuit</c>): a chip after the internals.</summary>
    SpaceSuit,

    /// <summary>
    /// Any other entry tg has put in its right status column (<see cref="LiveHud.InStatusColumn"/>), in tg's info group and neither a slot nor a hand:
    /// a chip after the suit cell while the full stack is shown and tg draws it, in tg's order top to bottom.
    /// </summary>
    StatusOther,

    /// <summary>
    /// Slice E: one of tg's buttons that a key does (resist, rest, throw, drop, swap, the floor changer; tg's icon states for them):
    /// neither drawn nor clicked on the human HUD (<see cref="LiveHud.Placed"/>), at tg's place on any other.
    /// </summary>
    KeyButton,

    /// <summary>tg's crafting button (<c>craft</c>): on the human HUD under Tab only, in the bottom-right Tab row; the crafting key sends its click too (<see cref="LiveHud.ButtonOf"/>).</summary>
    Crafting,

    /// <summary>tg's language menu button (<c>talk_wheel</c>): the same, for the language key.</summary>
    Language,

    /// <summary>Slice E: tg's navigate button (<c>navigate</c>): not drawn on the human HUD; the navigate key sends its click.</summary>
    Navigate,

    /// <summary>Slice E: tg's memories button (<c>memories</c>): on the human HUD under Tab only, at tg's combat toggle's place (<c>ui_acti</c>).</summary>
    Memories,

    /// <summary>Slice E: tg's area creator (<c>area_edit</c>): on the human HUD under Tab only, at tg's floor changer's place (<c>ui_human_floor_changer</c>).</summary>
    AreaCreator,

    /// <summary>Slice E: tg's sleep button (<c>act_sleep</c>), which no key does: the last status chip while the full stack is shown and tg draws it.</summary>
    Sleep,

    /// <summary>
    /// tg's run/walk toggle (<c>running</c> or <c>walking</c>): on the human HUD in the bottom-right group left of the combat toggle
    /// (<see cref="LiveHud.CornerSquare"/>), so the player sees which is on; a click is tg's toggle.
    /// </summary>
    MoveIntent,

    /// <summary>tg's pull button (<c>pull</c> while pulling, <c>pull0</c> otherwise): on the human HUD left of the run/walk toggle; a click is tg's stop pulling.</summary>
    Pull,

    /// <summary>tg's resist button (<c>act_resist</c>): on the human HUD in the bottom-right group left of the pull button; a click is tg's resist.</summary>
    Resist,

    /// <summary>tg's rest button (<c>act_rest</c>, <c>act_rest_on</c> while resting): left of the resist button; a click is tg's rest toggle.</summary>
    Rest,

    /// <summary>Slice E: what <see cref="LiveHud.Placed"/> makes of an entry the human HUD neither draws nor lets be clicked.</summary>
    Hidden,
}

/// <summary>Where the live HUD's vitals go, screen pixels (<see cref="LiveHud.Layout"/>).</summary>
/// <param name="Doll">The square the doll's 32 x 32 icon fills (<see cref="ScreenLoc.FitIcon"/>).</param>
/// <param name="DollScale">Screen pixels per tg pixel of the doll: a whole number.</param>
/// <param name="Vitals">The full stack at the screen's right edge: the doll, tg's health indicator and tg's mood face, no box (slice E); false:
/// the reduced arrangement, the doll alone left of tg's right column, which keeps tg's status icons.</param>
/// <param name="Health">The square tg's health indicator's 32 x 32 icon fills, under the doll.</param>
/// <param name="Mood">The square tg's mood face fills, under the health indicator.</param>
/// <param name="CellScale">Screen pixels per tg pixel of the health indicator, the mood face and the stamina indicator: the doll's less one, at least one.</param>
/// <param name="Stamina">The square tg's stamina indicator fills, under the mood face.</param>
public readonly record struct LiveHudLayout(HudRect Doll, int DollScale, bool Vitals = false, HudRect Health = default, HudRect Mood = default, int CellScale = 0,
    HudRect Stamina = default)
{
    /// <summary>The pictures together: the doll, and with the full stack the health indicator, the mood face and the stamina indicator under it.</summary>
    public HudRect Stack => Vitals ? new HudRect(Doll.Left, Doll.Top, Math.Max(Doll.Right, Stamina.Right) - Doll.Left, Stamina.Bottom - Doll.Top) : Doll;

    /// <summary>The stack's left edge (the doll's, the widest picture): whatever stands left of it (the zone labels, the prompts) ends a gap before it.</summary>
    public float Left => Doll.Left;
}

/// <summary>Where the hands and the hotbar go, screen pixels (<see cref="LiveHud.Hands"/>).</summary>
/// <param name="Left">The left hand's box, in the middle of the bar.</param>
/// <param name="Right">The right hand's box, right of it.</param>
/// <param name="Hotbar">The bar of the six slot cells, from the first cell left of the hands to the last right of them (<see cref="LiveHud.BarCell"/>).</param>
/// <param name="Unit">Screen pixels per reference pixel in the row (<see cref="UiTokens.Unit"/>, less when the row is made smaller to fit).</param>
/// <param name="Hint">Slice D: the held-item hint strip over the row (<see cref="LiveHud.HintBy"/>); empty where it is left out.</param>
/// <param name="HintShare">The share of its natural size the hint strip is drawn at.</param>
/// <param name="HintName">Package 3: the width the held item's name has in the strip, screen pixels at its natural size (cut to fit the row); 0: no name.</param>
/// <param name="SplitAt">The bar's cells left of the boxes (<see cref="LiveHud.BarLeftCells"/>; the rest stand right of them); 0: the bar is whole.</param>
/// <param name="SplitShift">How far the cells right of the boxes stand past their places in a whole bar, screen pixels.</param>
/// <param name="Together">DV780: the hands option is together (the other box only a little smaller, the swap cap at its bottom corner).</param>
/// <param name="StorageEnds">DV780, the belt hotbar's mode: the row shows tg's worn backpack, belt and suit storage slots at its ends (<see cref="LiveHud.RowStorageCell"/>).</param>
/// <param name="Belt">The belt hotbar's row (<see cref="HudMetrics.BeltHotbar"/>): its ten cells between the hands, else the six slots round them.</param>
/// <param name="Condensed">DV791: the docked row without the belt cells (<see cref="LiveHud.CondensedRow"/>).</param>
public readonly record struct HandsLayout(HudRect Left, HudRect Right, HudRect Hotbar, float Unit, HudRect Hint = default, float HintShare = 0f, float HintName = 0f,
    int SplitAt = 0, float SplitShift = 0f, bool Together = false, bool StorageEnds = false, bool Belt = false, bool Condensed = false,
    HudRect ExtraLeft = default, HudRect ExtraRight = default)
{
    public HudRect AdditionalHand(int index) => index == 3 ? ExtraLeft : index == 4 ? ExtraRight : default;
}

/// <summary>What a cell (the bottom bar's, a storage panel's) shows at a given time (<see cref="LiveHud.SlotLook"/>).</summary>
/// <param name="Alpha">The whole cell's opacity (tg's slot picture, the rim, the cap and the item's picture).</param>
/// <param name="Picture">The item's picture where the cell draws one of its own (a storage panel's cell; none for a slot, whose items are its entry's).</param>
/// <param name="PictureAlpha">The picture's opacity within the cell.</param>
/// <param name="Cap">The key cap's label: the first key bound to the slot (null: unbound, no cap).</param>
/// <param name="CapAlpha">The cap's opacity within the cell: dim on an empty slot.</param>
/// <param name="Rim">The colour of a rim over tg's slot picture (<c>0xRRGGBBAA</c>): red while a refused move blinks; 0, no rim, otherwise.</param>
public readonly record struct HotbarCellLook(float Alpha, TableRef Picture, float PictureAlpha, string Cap, float CapAlpha, uint Rim);

/// <summary>The live HUD's reading of tg's screen entries and its layout (ui-overhaul.md section 6, wireframes Mockup 1).</summary>
public static class LiveHud
{
    /// <summary>
    /// What <paramref name="entry"/> is, by its hand index, slot id, icon state and group, never by where it is drawn (only tg's own alert places
    /// say an entry is an alert): an entry of a storage's native window or an action button is always <see cref="LiveHudRole.Tg"/>. The hands and
    /// the slots are re-placed only on the human HUD (<see cref="Placed"/>); a slot (of the bottom row or of tg's toggled inventory) is a cell of
    /// the bar or a worn slot by its slot id (<see cref="BarCellOfSlot"/>: with the belt hotbar, <paramref name="belt"/>, only the pockets and the ID slot
    /// are bar cells).
    /// </summary>
    public static LiveHudRole RoleOf(ReplicaWorld replica, ScreenEntry entry, bool belt = false)
    {
        if (entry.Group == HudGroup.Storage || entry.ActionTarget > 0)
            return LiveHudRole.Tg;
        // slice 4A: tg's toggled inventory holds only its worn slots, the character panel's; anything else there is never re-placed
        if (entry.Group == HudGroup.ToggleableInventory)
            return entry.SlotId != 0 && entry.HandIndex == 0 && BarCellOfSlot(entry.SlotId, belt) == 0 ? LiveHudRole.WornSlot : LiveHudRole.Tg;
        if (entry.HandIndex is 1 or 2) // additional hands keep tg's drawing and pick path
            return entry.HandIndex == 1 ? LiveHudRole.LeftHand : LiveHudRole.RightHand;
        if (entry.SlotId != 0 && entry.HandIndex == 0)
            return BarCellOfSlot(entry.SlotId, belt) > 0 ? LiveHudRole.BarSlot : LiveHudRole.WornSlot;
        // tg's own place for an alert (ui_alert1 to ui_alert5), whatever its picture: an alert from another icon file (the tracker, the blood
        // worm's) is not left behind in tg's column
        bool placed = ScreenLoc.TryParse(entry.ScreenLoc, out ScreenLocSpec at);
        if (entry.Group == HudGroup.None && entry.HandIndex == 0 && placed && ScreenLoc.AlertSlot(at) > 0)
            return LiveHudRole.Alert;
        // tg's right-column indicators, by tg's own place for each (hud.dm), which no other screen object of the human HUD takes
        if (placed && entry.HandIndex == 0)
        {
            foreach ((ScreenLocSpec spec, LiveHudRole role) in VitalLocs)
            {
                if (at == spec)
                    return role;
            }
        }
        if (!replica.TryGetAppearance(entry.Appearance, out AppearanceEntry app))
            return LiveHudRole.Tg;
        string state = replica.ResolveString(app.IconState);
        if (state == "zone_sel")
            return LiveHudRole.ZoneSelector;
        if (state is "combat" or "combat_off")
            return LiveHudRole.CombatToggle;
        if (state is "toggle" or "toggle_active")
            return LiveHudRole.InventoryToggle;
        // slice E: tg's buttons of the human HUD (hud/human.dm, screen_objects.dm), by tg's icon states for them, only in one of its HUD groups (an
        // alert, in none, keeps its role whatever its picture)
        if (entry.Group != HudGroup.None && ButtonRole(state) is LiveHudRole button)
            return button;
        // tg's alert (alert.dm): its own icon file, or with USER_HUD_STYLE_INHERIT (weightless, the gravity alerts, succumb) the HUD style's
        // "template" state with the alert's picture as an overlay; a full inventory slot also shows "template" but has a slot id (above)
        if (entry.Group == HudGroup.None && ((replica.ResolveResource(app.Icon) ?? replica.ResolveString(app.Icon)) == AlertIcon || state == "template"))
            return LiveHudRole.Alert;
        var zones = new List<FoundZone>();
        HudReader.Collect(replica, entry.Appearance, zones);
        if (zones.Count > 0)
            return LiveHudRole.Doll;
        // anything else of tg's info group in its right status column (a status display of another body: the alien plasma display on a human)
        return entry.Group == HudGroup.Info && entry.HandIndex == 0 && placed && InStatusColumn(at) ? LiveHudRole.StatusOther : LiveHudRole.Tg;
    }

    // tg's icon states of the human HUD's buttons (screen_objects.dm: pull, resist, rest, throw_catch, mov_intent, drop, swap_hand, floor_changer,
    // craft, language_menu, navigate, memories, area_creator, sleep; their update_icon_state's states too)
    private static LiveHudRole? ButtonRole(string state) => state switch
    {
        "act_resist" => LiveHudRole.Resist,
        "act_rest" or "act_rest_on" => LiveHudRole.Rest,
        "act_throw" or "act_throw_on" or "act_drop" or "act_swap" or "floor_change" or "floor_change_v"
            => LiveHudRole.KeyButton,
        "running" or "walking" => LiveHudRole.MoveIntent,
        "pull" or "pull0" => LiveHudRole.Pull,
        "craft" => LiveHudRole.Crafting,
        "talk_wheel" => LiveHudRole.Language,
        "navigate" => LiveHudRole.Navigate,
        "memories" => LiveHudRole.Memories,
        "area_edit" => LiveHudRole.AreaCreator,
        "act_sleep" or "act_sleep_on" => LiveHudRole.Sleep,
        _ => null,
    };

    /// <summary>
    /// Whether an entry drawn in the role <paramref name="placed"/> (<see cref="Placed"/>) is drawn and takes clicks now: tg's zone selector only while
    /// the cursor is free (cursor mode, Tab), where any zone, the eyes, mouth and groin included (tg's surgeries, a ctrl-click on the doll), is still
    /// chosen on it (looking aims at them too since package T, slice T4a, and the selector shows the zone the server selected); slice E: on the human
    /// HUD tg's memories button and area creator only then too, and a hidden entry never (no picture, no pick, no tooltip); slice 4A: tg's worn slots
    /// (the character panel) only then; every other entry always.
    /// </summary>
    public static bool Shown(LiveHudRole placed, bool cursorMode, bool docked = false) => placed switch
    {
        LiveHudRole.ZoneSelector or LiveHudRole.Memories or LiveHudRole.Crafting or LiveHudRole.Language => docked || cursorMode,
        LiveHudRole.AreaCreator or LiveHudRole.WornSlot => cursorMode,
        LiveHudRole.Hidden => false,
        _ => true,
    };

    /// <summary>
    /// The role an entry is drawn in: the hands, the bar's and the worn slots and the alerts only on the human HUD (<paramref name="humanHud"/>: its inventory
    /// toggle is on the screen); the alien's, a basic mob's and the other HUDs keep tg's places, the alerts tg's column (ui-overhaul.md section 6).
    /// Slice D: tg's health and mood indicators are re-placed into the vitals stack, and slice E's status chips (hunger, stamina, internals, suit
    /// cell, another status display, sleep) are chips, only with the full stack (<paramref name="vitals"/>, <see cref="LiveHudLayout.Vitals"/>);
    /// with the reduced one they stay at tg's places. Slice E: on the human HUD tg's buttons that a key does and its inventory toggle are hidden.
    /// </summary>
    public static LiveHudRole Placed(LiveHudRole role, bool humanHud, bool vitals = false) => role switch
    {
        LiveHudRole.LeftHand or LiveHudRole.RightHand or LiveHudRole.BarSlot or LiveHudRole.WornSlot or LiveHudRole.Alert when !humanHud => LiveHudRole.Tg,
        LiveHudRole.Health or LiveHudRole.Mood or LiveHudRole.Stamina when !humanHud || !vitals => LiveHudRole.Tg,
        LiveHudRole.Hunger or LiveHudRole.Internals or LiveHudRole.SpaceSuit or LiveHudRole.StatusOther or LiveHudRole.Sleep
            => humanHud && vitals ? LiveHudRole.Alert : LiveHudRole.Tg,
        LiveHudRole.KeyButton or LiveHudRole.Navigate => humanHud ? LiveHudRole.Hidden : LiveHudRole.Tg,
        LiveHudRole.InventoryToggle when humanHud => LiveHudRole.Hidden,
        LiveHudRole.Memories or LiveHudRole.AreaCreator or LiveHudRole.Crafting or LiveHudRole.Language or LiveHudRole.MoveIntent or LiveHudRole.Pull
            or LiveHudRole.Resist or LiveHudRole.Rest when !humanHud => LiveHudRole.Tg,
        _ => role,
    };

    // tg's bottom-right places (__DEFINES/hud.dm): the zone selector's corner, the move intent's and the combat toggle's
    private static readonly ScreenLocSpec ZoneselLoc = Loc("EAST-1:28,SOUTH:5"), MoviLoc = Loc("EAST-2:26,SOUTH:5"), ActiLoc = Loc("EAST-3:24,SOUTH:5");

    /// <summary>Whether an entry drawn in the role <paramref name="placed"/> stands in the human HUD's bottom-right group (<see cref="CornerSquare"/>).</summary>
    public static bool InCorner(LiveHudRole placed) => placed is LiveHudRole.CombatToggle or LiveHudRole.MoveIntent or LiveHudRole.Pull
        or LiveHudRole.Resist or LiveHudRole.Rest or LiveHudRole.ZoneSelector or LiveHudRole.Memories or LiveHudRole.AreaCreator or LiveHudRole.Crafting
        or LiveHudRole.Language;

    /// <summary>
    /// The screen the human HUD's bottom-right group is placed on with tg's places: the same screen with a scale that makes tg's tile
    /// <see cref="UiTokens.CornerTile"/> at the bottom row's unit (<see cref="BandUnit"/>), so the group keeps its size beside the bar at every
    /// screen height and grows and shrinks with it. tg's places measure from the right and bottom edges, so the group stays in the corner.
    /// </summary>
    public static HudMetrics CornerMetrics(in HudMetrics metrics) => CornerAt(metrics, GroupUnit(metrics));

    // the screen with tg's tile at CornerTile times `unit`
    private static HudMetrics CornerAt(in HudMetrics metrics, float unit)
        => metrics with { Scale = UiTokens.CornerTile * unit * HudMetrics.GridTiles / Math.Max(1f, metrics.Height) };

    /// <summary>
    /// The 32 x 32 icon square, on the human HUD, of an entry drawn in the role <paramref name="placed"/> in the bottom-right group (null for any other
    /// role), on the screen <paramref name="metrics"/> with the vitals <paramref name="vitals"/> (<see cref="Layout"/>). One row at tg's own places on
    /// <see cref="CornerMetrics"/>: tg's combat toggle in the corner (<c>ui_zonesel</c>) and tg's run/walk toggle left of it (<c>ui_movi</c>); a second row over
    /// it, never wider, so the bar keeps its size: tg's resist button over the combat toggle, the rest button over the run/walk toggle; and tg's pull
    /// button over the resist button (ui-overhaul.md section 12; <see cref="CornerTop"/>, the vitals stand on it). Under Tab only, on the
    /// group's bottom line ending a gap left of the rest and run/walk buttons where that keeps a gap from the bottom bar's right end and the
    /// vitals, else over the hands' row and that row, ending a gap left of the vitals' widest picture: tg's zone selector, and left of it, touching, the memories, crafting,
    /// language buttons and the area creator as a 2 x 2 grid of quarter tiles (<see cref="QuarterButton"/>), as tall as the zone selector.
    /// </summary>
    public static HudRect? CornerSquare(LiveHudRole placed, in HudMetrics metrics, in LiveHudLayout vitals)
    {
        ScreenLocSpec? first = placed switch
        {
            LiveHudRole.CombatToggle => ZoneselLoc,
            LiveHudRole.MoveIntent => MoviLoc,
            LiveHudRole.Pull => ZoneselLoc,
            LiveHudRole.Resist => ZoneselLoc,
            LiveHudRole.Rest => MoviLoc,
            _ => null,
        };
        if (first is ScreenLocSpec spec)
        {
            HudRect at = ScreenLoc.Place(spec, CornerMetrics(metrics), 32, 32, 0, 0, out _);
            // the second row over the first; tg's pull button over the resist button (ui-overhaul.md section 12), the group two columns wide:
            // its drawn rows (LowButton) right on the resist button's, as the resist button's stand on the combat toggle
            HudRect over = placed is LiveHudRole.Resist or LiveHudRole.Rest or LiveHudRole.Pull ? at with { Top = at.Top - at.Height } : at;
            if (placed != LiveHudRole.Pull)
                return over;
            // never a float's hair over the resist button's drawn top, so the two only touch
            float resistTop = DrawnPart(LiveHudRole.Resist, over).Top, top = over.Top - over.Height * (32 - LowButtonTop) / 32f;
            while (DrawnPart(LiveHudRole.Pull, over with { Top = top }).Bottom > resistTop)
                top = MathF.BitDecrement(top);
            return over with { Top = top };
        }
        int index = placed switch
        {
            LiveHudRole.ZoneSelector => 0,
            LiveHudRole.Memories => 1,
            LiveHudRole.Crafting => 2,
            LiveHudRole.Language => 3,
            LiveHudRole.AreaCreator => 4,
            _ => -1,
        };
        if (index < 0)
            return null;
        HudMetrics corner = CornerMetrics(metrics);
        // whole pixels and an even side, so the squares and their quarters only touch
        float k = GroupUnit(metrics), gap = MathF.Round(UiTokens.VitalsMargin * k), side = 2f * MathF.Max(1f, MathF.Round(corner.Tile / 2f)), half = side / 2f;
        // a gap left of the rest and run/walk buttons' column, on the group's bottom line (the zone selector and the quarters as wide as two tiles), where
        // that keeps a gap from the bottom row's right end (the right pocket, or the belt hotbar's right hand) and the vitals; else over the hands' row and
        // the group, left of the vitals
        HandsLayout bar = Row(metrics, true, true, HandsArrangement.Split);
        float bottom = MathF.Floor(ScreenLoc.Place(ZoneselLoc, corner, 32, 32, 0, 0, out _).Bottom);
        float right = MathF.Floor(ScreenLoc.Place(MoviLoc, corner, 32, 32, 0, 0, out _).Left - gap);
        var low = new HudRect(right - 2f * side, bottom - side, 2f * side, side);
        if (low.Left < Math.Max(bar.Hotbar.Right, bar.Right.Right) + gap || Over(low with { Left = low.Left - gap, Top = low.Top - gap, Width = low.Width + 2f * gap, Height = low.Height + 2f * gap }, vitals.Stack))
        {
            bottom = MathF.Floor(Math.Min(CornerTop(metrics), bar.Right.Top) - gap);
            right = MathF.Floor(vitals.Doll.Left - gap);
        }
        var zone = new HudRect(right - side, bottom - side, side, side);
        if (index == 0)
            return zone;
        // the four small buttons draw in their icon's bottom-right quarter (tg packs four to a tile): a 2 x 2 grid of quarters left of the zone
        // selector, its bottom row the memories and crafting buttons, over them the language button and the area creator
        int column = (index - 1) % 2, row = (index - 1) / 2;
        float quarterLeft = zone.Left - (column + 1) * half, quarterTop = zone.Bottom - (row + 1) * half;
        return new HudRect(quarterLeft - half, quarterTop - half, side, side);
    }

    // the first of the rows tg draws its pull, resist and rest buttons in (rows 17 to 31 of their 32 in every HUD style but the detective's, whose
    // rows 18 to 30 lie inside them): the top of their icon is empty
    private const int LowButtonTop = 17;

    /// <summary>Whether tg draws an entry of <paramref name="placed"/> in its icon's bottom-right quarter only (the memories, crafting and language buttons, the area creator).</summary>
    public static bool QuarterButton(LiveHudRole placed) => placed is LiveHudRole.Memories or LiveHudRole.Crafting or LiveHudRole.Language or LiveHudRole.AreaCreator;

    /// <summary>
    /// The part of an entry's icon square <paramref name="square"/> that tg draws in: its bottom-right quarter for a <see cref="QuarterButton"/>,
    /// its rows from <see cref="LowButtonTop"/> down for tg's pull, resist and rest buttons, the whole square for any other role. What keeps clear of the
    /// HUD's entries keeps clear of this.
    /// </summary>
    public static HudRect DrawnPart(LiveHudRole placed, HudRect square) => QuarterButton(placed)
        ? new HudRect(square.Left + square.Width / 2f, square.Top + square.Height / 2f, square.Width / 2f, square.Height / 2f)
        : placed is LiveHudRole.Pull or LiveHudRole.Resist or LiveHudRole.Rest
            ? square with { Top = square.Top + square.Height * LowButtonTop / 32f, Height = square.Height * (32 - LowButtonTop) / 32f }
            : square;

    /// <summary>The top of the bottom-right group (the drawn top of tg's pull button over the resist button), screen pixels: the full vitals stand on it.</summary>
    public static float CornerTop(in HudMetrics metrics) => DrawnPart(LiveHudRole.Pull, CornerSquare(LiveHudRole.Pull, metrics, default).Value).Top;

    /// <summary>The role of tg's button whose click the key <paramref name="action"/> sends (slice E: crafting, the language menu, navigate); null for any other action.</summary>
    public static LiveHudRole? ButtonOf(PlayAction action) => action switch
    {
        PlayAction.CraftingMenu => LiveHudRole.Crafting,
        PlayAction.LanguageMenu => LiveHudRole.Language,
        PlayAction.Navigate => LiveHudRole.Navigate,
        _ => null,
    };

    /// <summary>
    /// The screen entry the key <paramref name="action"/> clicks (<see cref="ButtonOf"/>; DV918: <see cref="BlobButtonOf"/>): the first of the player's entries in that role, by
    /// <see cref="RoleOf"/>, whether drawn or not; 0 when the HUD has none (another mob's) or the action clicks no button.
    /// </summary>
    public static long ButtonEntry(ReplicaWorld replica, PlayAction action)
    {
        if (BlobButtonOf(action) is (string icon, string state))
            return EntryOf(replica, icon, state);
        if (ButtonOf(action) is not LiveHudRole role)
            return 0;
        long found = 0;
        foreach (ScreenEntry entry in replica.Screen.Values)
        {
            if ((found == 0 || entry.Id < found) && RoleOf(replica, entry) == role)
                found = entry.Id;
        }
        return found;
    }

    /// <summary>
    /// DEVIATION(DV918): the button of the overmind's HUD a blob key presses, by tg's icon and icon state for it (<c>screen_objects/blob.dm</c>; the
    /// client knows a screen object by its picture, not its type): node, factory and resource blob, blobbernaut, readapt strain, relocate core, jump to
    /// core and to node; Place Blob Core is the jump-to-core button (tg names it so before the core is placed, and its click places the core); the
    /// help is the "Open Blob Information" action button (<c>antag_datum.dm:151</c>). Null for any other action.
    /// </summary>
    public static (string Icon, string State)? BlobButtonOf(PlayAction action) => action switch
    {
        PlayAction.BlobNode => (BlobIcon, "ui_node"),
        PlayAction.BlobFactory => (BlobIcon, "ui_factory"),
        PlayAction.BlobResource => (BlobIcon, "ui_resource"),
        PlayAction.BlobBlobbernaut => (BlobIcon, "ui_blobbernaut"),
        PlayAction.BlobReadaptStrain => (BlobIcon, "ui_chemswap"),
        PlayAction.BlobRelocateCore => (BlobIcon, "ui_swap"),
        PlayAction.BlobJumpToCore or PlayAction.BlobPlaceCore => (BlobIcon, "ui_tocore"),
        PlayAction.BlobJumpToNode => (BlobIcon, "ui_tonode"),
        PlayAction.BlobHelp => ("icons/hud/actions.dmi", "round_end"),
        _ => null,
    };

    private const string BlobIcon = "icons/hud/blob.dmi";

    // The player's first screen entry (the lowest id) with tg's icon and icon state, 0 for none
    private static long EntryOf(ReplicaWorld replica, string icon, string state)
    {
        long found = 0;
        foreach (ScreenEntry entry in replica.Screen.Values)
        {
            if ((found == 0 || entry.Id < found) && replica.TryGetAppearance(entry.Appearance, out AppearanceEntry app)
                && replica.ResolveString(app.IconState) == state && (replica.ResolveResource(app.Icon) ?? replica.ResolveString(app.Icon)) == icon)
                found = entry.Id;
        }
        return found;
    }

    /// <summary>
    /// DV918: the key cap of an overmind's HUD button (as the action slots and the belt bar show theirs): the label of the first bound blob key that
    /// presses <paramref name="entry"/>; null for an entry no blob key presses, one whose keys are unbound, or any entry when the own mob is not the
    /// <paramref name="overmind"/> (every antagonist has the information button the help key presses, and only the overmind has that key).
    /// </summary>
    public static string BlobCap(ReplicaWorld replica, ScreenEntry entry, KeyBindings bindings, bool overmind)
    {
        if (!overmind || !replica.TryGetAppearance(entry.Appearance, out AppearanceEntry app))
            return null;
        (string, string) button = (replica.ResolveResource(app.Icon) ?? replica.ResolveString(app.Icon), replica.ResolveString(app.IconState));
        for (PlayAction action = PlayAction.BlobBlobbernaut; action <= PlayAction.BlobHelp; action++)
        {
            if (BlobButtonOf(action) == button && KeyChips.KeyOf(bindings, action) is string key)
                return key;
        }
        return null;
    }

    /// <summary>
    /// DV918: a blob key's cap on a tg action button (the help key's on the information button): <see cref="CellCap"/> in the top right corner, since
    /// the action slot's own key is in the top left one.
    /// </summary>
    public static HudRect RightCap(HudRect cell, float unit, float width)
    {
        HudRect left = CellCap(cell, unit, width);
        return left.Width <= 0f ? left : new HudRect(cell.Right - (left.Left - cell.Left) - left.Width, left.Top, left.Width, left.Height);
    }

    // tg's places of its right-column indicators (__DEFINES/hud.dm)
    private static ScreenLocSpec Loc(string text) => ScreenLoc.TryParse(text, out ScreenLocSpec spec) ? spec : default;
    private static readonly ScreenLocSpec HealthLoc = Loc("EAST-1:28,CENTER-1:19"), MoodLoc = Loc("EAST-1:28,CENTER:21"), HungerLoc = Loc("EAST-1:2,CENTER:21");
    private static readonly (ScreenLocSpec Spec, LiveHudRole Role)[] VitalLocs =
    {
        (HealthLoc, LiveHudRole.Health), (MoodLoc, LiveHudRole.Mood), (HungerLoc, LiveHudRole.Hunger), (Loc("EAST-1:28,CENTER-3:14"), LiveHudRole.Stamina),
        (Loc("EAST-1:28,CENTER+1:21"), LiveHudRole.Internals), (Loc("EAST-1:28,CENTER-4:14"), LiveHudRole.SpaceSuit),
    };

    /// <summary>
    /// Whether <paramref name="spec"/> is in tg's right status column: the screen's last column or the one before it (<c>EAST</c> or <c>EAST-1</c>, any
    /// pixel offset), counted from the screen's middle (<c>CENTER</c>), as all of hud.dm's places there are (ui_healthdoll, ui_health, ui_mood,
    /// ui_hunger, ui_stamina, ui_internal, ui_spacesuit, ui_alienplasmadisplay_human and the others); none of its bottom or left places is.
    /// </summary>
    public static bool InStatusColumn(in ScreenLocSpec spec)
        => !spec.HasRange && spec.X.Anchor == ScreenAnchor.High && spec.X.Tile is 0 or -1 && spec.Y.Anchor == ScreenAnchor.Center;

    /// <summary>
    /// The order of the chips (slices D and E): tg's alerts in tg's order (<see cref="AlertOrder"/>), then the hunger, stamina, internals and suit
    /// cell indicators, then any other entry of tg's right status column, tg's top to bottom, then the sleep button.
    /// </summary>
    public static int ChipOrder(LiveHudRole role, in ScreenLocSpec spec) => role switch
    {
        LiveHudRole.Hunger => 1000,
        LiveHudRole.Stamina => 1001,
        LiveHudRole.Internals => 1002,
        LiveHudRole.SpaceSuit => 1003,
        LiveHudRole.StatusOther => 3000 - (spec.Y.Tile * (int)HudMetrics.IconPixels + spec.Y.Pixels), // higher on the screen first
        LiveHudRole.Sleep => 10000,
        _ => AlertOrder(spec),
    };

    // tg's alert icon file (alert.dm, /atom/movable/screen/alert)
    private const string AlertIcon = "icons/hud/screen_alert.dmi";

    /// <summary>Whether the hand box <paramref name="hand"/> is the active hand: tg's <c>lhandactive</c> or <c>rhandactive</c> overlay on it.</summary>
    public static bool IsActiveHand(ReplicaWorld replica, ScreenEntry hand)
    {
        if (!replica.TryGetAppearance(hand.Appearance, out AppearanceEntry app) || app.OverlayCount == 0)
            return false;
        foreach (TableRef overlay in app.Overlays)
        {
            if (replica.TryGetAppearance(overlay, out AppearanceEntry o) && (replica.ResolveString(o.IconState) ?? string.Empty).EndsWith("handactive", StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    /// <summary>
    /// What a hand box draws of tg's hand box <paramref name="hand"/> over the held items it draws on their own (its vis_contents children):
    /// the overlays the server put on the box's appearance but the active hand's mark and those items, i.e. tg's <c>handcuff_overlay</c> and
    /// <c>blocked_overlay</c> (screen_objects.dm, inventory/hand update_overlays) and a held item the box does not list as a child. The box's own
    /// picture (tg's <c>hand_l</c> or <c>hand_r</c>, <see cref="SlotArt"/>) and its active mark are drawn under the items. Bottom to top, as the server sends them.
    /// </summary>
    public static List<TableRef> HandOverlays(ReplicaWorld replica, ScreenEntry hand)
    {
        var shown = new List<TableRef>();
        if (!replica.TryGetAppearance(hand.Appearance, out AppearanceEntry app) || app.OverlayCount == 0)
            return shown;
        ScreenChild[] items = hand.VisChildren?.Items;
        foreach (TableRef overlay in app.Overlays)
        {
            if (items != null && Array.Exists(items, c => c.Appearance.Equals(overlay)))
                continue;
            if (replica.TryGetAppearance(overlay, out AppearanceEntry o) && (replica.ResolveString(o.IconState) ?? string.Empty).EndsWith("handactive", StringComparison.Ordinal))
                continue;
            shown.Add(overlay);
        }
        return shown;
    }

    /// <summary>
    /// Whether tg marks the hand box <paramref name="hand"/> as unusable: one of <see cref="HandOverlays"/> is tg's <c>handcuff_overlay</c>
    /// (screen_gen.dmi <c>markus</c> on a right hand, <c>gabrielle</c> on a left one) or its <c>blocked_overlay</c> (<c>blocked</c>: the arm is
    /// missing or disabled). The box then has a red border over tg's mark (<see cref="HandFrame"/>).
    /// </summary>
    public static bool HandMarked(ReplicaWorld replica, ScreenEntry hand)
        => HandOverlays(replica, hand).Exists(o => IsSlotMark(replica, o));

    // ---- section 16: tg's own slot pictures on the bottom row and in the character panel ----

    /// <summary>
    /// tg's blank slot state that a bar cell whose slot entry the HUD lacks takes from the player's HUD style: <c>template_small</c>, the picture tg's
    /// belt, pocket and ID slots show while they hold an item (human.dm icon_full), the same size as the other cells' art beside it; every human HUD
    /// style has it.
    /// </summary>
    public const string BlankSlotState = "template_small";

    /// <summary>
    /// The picture of tg's slot entry <paramref name="slot"/> (a hand, a pocket, the ID slot, a worn slot) that its box or cell is drawn with: the
    /// entry's own icon file and icon state as the server sends them (tg's <c>hand_l</c> or <c>hand_r</c>; an empty slot's own picture such as
    /// <c>pocket</c> or <c>uniform</c>, a full one's <c>template</c> or <c>template_small</c>), without its overlays, which are drawn on their own: the
    /// active mark (<see cref="ActiveMark"/>) with the picture, the held items in the box's picture square, the marks (<see cref="HandOverlays"/>) over
    /// them. Null when the entry has no readable icon and state.
    /// </summary>
    public static (string Icon, string State)? SlotArt(ReplicaWorld replica, ScreenEntry slot)
    {
        if (!replica.TryGetAppearance(slot.Appearance, out AppearanceEntry app))
            return null;
        string icon = replica.ResolveResource(app.Icon) ?? replica.ResolveString(app.Icon), state = replica.ResolveString(app.IconState);
        return string.IsNullOrEmpty(icon) || string.IsNullOrEmpty(state) ? null : (icon, state);
    }

    /// <summary>
    /// The picture of a bar cell without its slot entry: <see cref="BlankSlotState"/> of the icon file the first of <paramref name="styled"/> (the
    /// player's own slot entries: the bar's slots, then the hands) is drawn from, so another HUD style is followed; null when none of them has one.
    /// </summary>
    public static (string Icon, string State)? BlankSlotArt(ReplicaWorld replica, IEnumerable<ScreenEntry> styled)
    {
        foreach (ScreenEntry entry in styled)
        {
            if (SlotArt(replica, entry) is (string icon, _))
                return (icon, BlankSlotState);
        }
        return null;
    }

    /// <summary>tg's active hand mark on the hand box <paramref name="hand"/> (its <c>lhandactive</c> or <c>rhandactive</c> overlay), drawn with the box's picture under the held items; none on the other hand.</summary>
    public static TableRef ActiveMark(ReplicaWorld replica, ScreenEntry hand)
    {
        if (replica.TryGetAppearance(hand.Appearance, out AppearanceEntry app) && app.OverlayCount > 0)
        {
            foreach (TableRef overlay in app.Overlays)
            {
                if (replica.TryGetAppearance(overlay, out AppearanceEntry o) && (replica.ResolveString(o.IconState) ?? string.Empty).EndsWith("handactive", StringComparison.Ordinal))
                    return overlay;
            }
        }
        return TableRef.None;
    }

    /// <summary>
    /// The picture of tg's active mark on <paramref name="hand"/> (<see cref="ActiveMark"/>), drawn as the slot's picture is: the overlay's own icon
    /// file, or, for an overlay that carries none (BYOND's text overlay, which takes its atom's icon), the hand's; null on the other hand.
    /// </summary>
    public static (string Icon, string State)? ActiveMarkArt(ReplicaWorld replica, ScreenEntry hand)
    {
        if (!replica.TryGetAppearance(ActiveMark(replica, hand), out AppearanceEntry mark) || SlotArt(replica, hand) is not (string handIcon, _))
            return null;
        string icon = mark.Icon.IsNone ? handIcon : replica.ResolveResource(mark.Icon) ?? replica.ResolveString(mark.Icon) ?? handIcon;
        return (icon, replica.ResolveString(mark.IconState));
    }

    /// <summary>
    /// The tint (<c>0xRRGGBBAA</c>) tg's slot picture of <paramref name="slot"/> is drawn with: the entry's own colour and alpha as the server sends them
    /// (tg dims a slot that cannot be used now to alpha 128, human.dm update_locked_slots), times the cell's own opacity <paramref name="cellAlpha"/>
    /// . A missing entry is drawn white at the cell's opacity. A colour matrix is not followed.
    /// </summary>
    public static uint SlotTint(ReplicaWorld replica, ScreenEntry? slot, float cellAlpha = 1f)
    {
        uint rgba = 0xFFFFFFFFu;
        float alpha = cellAlpha;
        if (slot is ScreenEntry entry && replica.TryGetAppearance(entry.Appearance, out AppearanceEntry app))
        {
            rgba = app.Rgba;
            alpha *= app.Alpha / 255f * (app.Rgba & 0xFF) / 255f;
        }
        return (rgba & 0xFFFFFF00u) | (uint)Math.Clamp(MathF.Round(alpha * 255f), 0f, 255f);
    }

    /// <summary>
    /// Whether the overlay <paramref name="overlay"/> of a slot is one of tg's slot-level marks (the handcuffs, <c>markus</c> or <c>gabrielle</c>, and
    /// <c>blocked</c>), drawn over the slot's whole picture (<see cref="SlotArtSquare"/>); any other overlay (a held item the box does not list as a
    /// child) is drawn in the box's picture square, as the items are.
    /// </summary>
    public static bool IsSlotMark(ReplicaWorld replica, TableRef overlay)
        => replica.TryGetAppearance(overlay, out AppearanceEntry e) && replica.ResolveString(e.IconState) is "markus" or "gabrielle" or "blocked";

    /// <summary>
    /// Where a box's or cell's slot picture (tg's 32 x 32 square) is drawn in <paramref name="box"/>: the largest square of whole pixels centred in it,
    /// so it fills a square box; the picture is scaled by whatever factor that takes and sampled nearest-neighbour, as the chips' pictures are.
    /// </summary>
    public static HudRect SlotArtSquare(HudRect box)
    {
        float side = MathF.Floor(Math.Max(0f, Math.Min(box.Width, box.Height)));
        return new HudRect(MathF.Round(box.Left + (box.Width - side) / 2f), MathF.Round(box.Top + (box.Height - side) / 2f), side, side);
    }

    /// <summary>
    /// The border drawn over a hand box's picture (<c>0xRRGGBBAA</c>; 0: none): red on a cuffed or missing hand (<paramref name="marked"/>), over tg's
    /// mark; none otherwise, the active hand included, which tg's own active mark shows.
    /// </summary>
    public static uint HandFrame(bool marked) => marked ? UiTokens.HandMarkedBorder : 0u;

    /// <summary>
    /// Whether one of tg's status indicators <paramref name="entry"/> (stamina, internals, suit cell, another of its right column, or the hunger bar)
    /// draws something visible now (a chip): tg hides one by clearing its icon state (screen_objects.dm update_spacesuit_hud_icon:
    /// SPACESUIT_NO_ICON), by a state its icon file does not have ("spacesuit_0", which BYOND draws as nothing) or by making it transparent (the
    /// hunger bar keeps "hungerbar" at alpha 0 while fed). <paramref name="stateExists"/> says whether an icon file (its resource path) has a state.
    /// </summary>
    public static bool IndicatorShown(ReplicaWorld replica, ScreenEntry entry, Func<string, string, bool> stateExists)
    {
        if (!replica.TryGetAppearance(entry.Appearance, out AppearanceEntry app) || app.Alpha == 0 || replica.ResolveString(app.IconState) is not { Length: > 0 } state)
            return false;
        return (replica.ResolveResource(app.Icon) ?? replica.ResolveString(app.Icon)) is not string icon || stateExists(icon, state);
    }

    /// <summary>
    /// Whether an entry of <paramref name="role"/> drawn as a chip (<see cref="Placed"/> gave <see cref="LiveHudRole.Alert"/>) gets one now: tg's
    /// alerts always; the status indicators while tg draws something (<see cref="IndicatorShown"/>), and the stamina indicator only while stamina
    /// is down (slice E): not at tg's <c>stamina_full</c> (living.dm:1458-1470, which tg sets after its first update with
    /// nothing lost), only at <c>stamina_1</c> to <c>stamina_5</c>, <c>stamina_crit</c> and <c>stamina_dead</c>. At tg's places (another HUD, the
    /// reduced arrangement) tg's entry is drawn in every state, as tg draws it.
    /// </summary>
    public static bool ChipShown(LiveHudRole role, ReplicaWorld replica, ScreenEntry entry, Func<string, string, bool> stateExists)
    {
        if (role == LiveHudRole.Alert)
            return true;
        if (!IndicatorShown(replica, entry, stateExists))
            return false;
        return true;
    }

    /// <summary>The swap-hands key cap's label: the first key bound to swapping hands; null while it is unbound.</summary>
    public static string SwapKey(KeyBindings bindings) => KeyChips.KeyOf(bindings, PlayAction.SwapHand);

    /// <summary>
    /// The swap-hands key cap, <paramref name="width"/> screen pixels wide at most (its label's measure), in the top outer corner of the inactive
    /// hand's box (the right box's top right when the left hand is active, the left box's top left when the right one is), wholly inside it and
    /// sized with it; empty when neither of the two is active (a third or fourth hand is). Drawn only: a click there is on the hand's box.
    /// </summary>
    public static HudRect SwapCap(in HandsLayout hands, bool leftActive, bool rightActive, float width)
    {
        if (leftActive == rightActive)
            return default;
        HudRect box = leftActive ? hands.Right : hands.Left;
        float k = hands.Unit, inset = Math.Max(1f, MathF.Round(UiTokens.SwapCapInset * k));
        float height = Math.Min(MathF.Round(UiTokens.SwapCapHeight * k), box.Height - 2 * inset), w = Math.Min(MathF.Ceiling(width), box.Width - 2 * inset);
        if (height <= 0f || w <= 0f)
            return default;
        if (hands.Together) // DEVIATION(DV780): with the hands together, the bottom corner facing the other hand (tg's L or R letter is at the top corner there)
            return new HudRect(leftActive ? box.Left + inset : box.Right - inset - w, box.Bottom - inset - height, w, height);
        return new HudRect(leftActive ? box.Right - inset - w : box.Left + inset, box.Top + inset, w, height);
    }

    /// <summary>
    /// The hint strip's entries for the held item (ui-overhaul.md section 12, "The hints, improved"), each with the first key bound to it, an unbound one
    /// left out: activate in hand with the server's label for it and tg's alt-click on it where the server's newest answer (<paramref name="held"/>,
    /// null: none yet) names one, drop always, quick equip where the server says it would go somewhere. Swapping hands is the cap on the other hand.
    /// With <paramref name="turns"/> (the held tool shows its next build as a ghost, DV352) Shift with the wheel, which turns that build, leads.
    /// </summary>
    public static List<PromptLine> HintLines(KeyBindings bindings, ContextHintsMessage held = null, bool turns = false)
    {
        var lines = new List<PromptLine>(5);
        void Add(PlayAction action, string text)
        {
            if (!string.IsNullOrEmpty(text) && KeyChips.KeyOf(bindings, action) is string key)
                lines.Add(new PromptLine(key, text));
        }
        if (turns) // the wheel is not a rebindable action, so its chip is fixed
            lines.Add(new PromptLine(I18n.T("Shift+Wheel"), I18n.T("Turn")));
        Add(PlayAction.ActivateInHand, held?.HeldUse);
        Add(PlayAction.AltUseInHand, held?.HeldAlt);
        Add(PlayAction.DropItem, I18n.T("Drop"));
        if (held?.HeldEquips == true)
            Add(PlayAction.QuickEquip, I18n.T("Equip"));
        return lines;
    }

    /// <summary>
    /// The hands' row at the bottom centre, as tg lays its bottom bar out round the hands (__DEFINES/hud.dm:219-226; ui-overhaul.md section 10): the
    /// two hand boxes side by side on the screen's middle, facing each other a hand gap apart, the bar's first <see cref="BarLeftCells"/> slot cells
    /// (suit storage, the ID, the belt, the back) left of them and the last two (the left and the right pocket) right of them, a hand gap from the
    /// boxes' places at the active size. A box is <see cref="UiTokens.HandActive"/> when it is the active hand (tg's overlay on it:
    /// <paramref name="leftActive"/>, <paramref name="rightActive"/>; neither when a third or fourth hand is active) and <see cref="UiTokens.HandInactive"/>
    /// otherwise (DV780: with <paramref name="arrangement"/> <see cref="HandsArrangement.Together"/> only <see cref="TogetherEmphasis"/> of that step
    /// smaller); each keeps the place of one at the active size, so a swap moves neither the cells nor the boxes' facing edges. All on one bottom line,
    /// at the bottom row's unit (<see cref="BandUnit"/>); the row is made smaller, never moved, where it would reach the bottom-right group. It does
    /// not move for the chat window: a window over it covers it as a window covers tg's HUD (D282).
    /// Slice D: with the human HUD's vitals <paramref name="column"/> (<see cref="Layout"/>) the held-item hint strip's place over the row for a
    /// strip of natural width <paramref name="hint"/> (<see cref="HintBy"/>), which never moves the row; the held item's name (natural width
    /// <paramref name="name"/>) leads the strip, cut to the room the row's width leaves it (<see cref="HintNameWidth"/>); under Tab
    /// (<paramref name="tab"/>) there is no strip.
    /// </summary>
    public static HandsLayout Hands(in HudMetrics metrics, bool leftActive, bool rightActive, LiveHudLayout column = default, float hint = 0f,
        float name = 0f, bool tab = false, HandsArrangement arrangement = HandsArrangement.Split, bool storageEnds = false, HudRect within = default, bool beltCells = true,
        bool thirdHand = false, bool fourthHand = false)
    {
        // DV782: the docked layout centres the row in the room beside the bar (within); DV791: without the belt cells it is the condensed row
        HudMetrics space = within.Width > 0f ? metrics with { Width = within.Width } : metrics;
        HandsLayout row = beltCells ? Row(space, leftActive, rightActive, arrangement, storageEnds) : CondensedRow(space, leftActive, rightActive, storageEnds);
        if (within.Left != 0f)
            row = row with { Left = row.Left with { Left = row.Left.Left + within.Left }, Right = row.Right with { Left = row.Right.Left + within.Left },
                Hotbar = row.Hotbar with { Left = row.Hotbar.Left + within.Left } };
        // DEVIATION(DV1013): the additional pair follows the primary hand columns on the native human HUD.
        if (thirdHand || fourthHand)
        {
            float side = MathF.Min(MathF.Min(row.Left.Width, row.Right.Width), MathF.Round(UiTokens.HandInactive * row.Unit));
            float top = MathF.Min(row.Left.Top, row.Right.Top) - MathF.Max(1f, MathF.Round(2f * row.Unit)) - side;
            HudRect Above(HudRect anchor) => new(MathF.Round(anchor.Left + (anchor.Width - side) / 2f), top, side, side);
            row = row with { ExtraLeft = thirdHand ? Above(row.Left) : default, ExtraRight = fourthHand ? Above(row.Right) : default };
        }
        // slice D: the held-item hint strip over the row, with the vitals given (the human HUD); package 3: none under Tab, where the pointer has
        // tooltips
        if (column.Doll.Width <= 0f || tab)
            return row;
        float named = hint > 0f ? HintNameWidth(metrics, row, hint, name) : 0f;
        HudRect strip = HintBy(metrics, row, column, named > 0f ? hint + UiTokens.HintGap * UiTokens.BarUnit(metrics) + named : hint, out float share);
        return row with { Hint = strip, HintShare = share, HintName = strip.Width > 0f ? named : 0f };
    }

    // the room the hint strip may take over the hands' row, centred on its middle: twice the row's longer side (the four cells left of the hands); with
    // the belt hotbar the split row's width with both boxes at the active size (the together row's too)
    private static float RowWidth(in HandsLayout row) => row.Condensed ? row.Hotbar.Width : !row.Belt ? 2f * (RowMiddle(row) - row.Hotbar.Left)
        : MathF.Round(UiTokens.HotbarWidth * row.Unit) + 2 * (MathF.Round(UiTokens.HandGap * row.Unit) + MathF.Round(UiTokens.HandActive * row.Unit));

    // the middle of the hands' row, which a swap never moves: the middle between the two boxes (the belt hotbar's split row: the bar's middle)
    private static float RowMiddle(in HandsLayout row)
        => !row.Belt || row.SplitAt > 0 || row.Condensed ? (row.Left.Right + row.Right.Left) / 2f : row.Hotbar.Left + row.Hotbar.Width / 2f;

    /// <summary>The bar's slot cells: suit storage, the ID, the belt and the back left of the hands, the two pockets right of them (tg's order).</summary>
    public const int BarCells = SlotKeys.Count;

    /// <summary>The bar's cells left of the hand boxes (tg's suit storage, ID, belt and back); the rest stand right of them.</summary>
    public const int BarLeftCells = 4;

    /// <summary>
    /// DV780: the share of upstream's step from the other hand's box size (<see cref="UiTokens.HandInactive"/>) to the active one's
    /// (<see cref="UiTokens.HandActive"/>) the together arrangement keeps: the active box is as large as upstream's, the other a little smaller.
    /// </summary>
    public const float TogetherEmphasis = 0.4f;

    /// <summary>
    /// Package 3: the width the held item's name (natural width <paramref name="name"/>, measured at the strip's compact text size) has at the head of
    /// a hint strip of natural width <paramref name="hint"/> without it: the whole name while the strip with it is no wider than the row (both boxes
    /// at the active size), else cut to the room the row leaves it, whole pixels; 0 where there is none (the strip alone already fills the row), so a
    /// name never makes the strip smaller or leaves it out.
    /// </summary>
    public static float HintNameWidth(in HudMetrics metrics, in HandsLayout row, float hint, float name)
    {
        if (name <= 0f)
            return 0f;
        float room = MathF.Floor(RowWidth(row) - hint - UiTokens.HintGap * UiTokens.BarUnit(metrics));
        return room <= 0f ? 0f : Math.Min(MathF.Ceiling(name), room);
    }

    /// <summary>
    /// Package 3: the held item's name as the hint strip shows it: the server's name with its first letter capitalised (tg's names are lower case:
    /// "welding tool" reads "Welding tool"), cut to <paramref name="width"/> pixels by <paramref name="measure"/> with an ellipsis at the end; null
    /// for no name, an empty string where not even the ellipsis fits.
    /// </summary>
    public static string HintName(string name, float width, Func<string, float> measure)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        return Cut(char.ToUpperInvariant(name[0]) + name[1..], width, measure);
    }

    // `text` whole where it fits `width`, else its longest head that fits with an ellipsis after it; an empty string where not even that fits
    private static string Cut(string text, float width, Func<string, float> measure)
    {
        if (measure(text) <= width)
            return text;
        for (int length = text.Length - 1; length > 0; length--)
        {
            string cut = text[..length].TrimEnd() + "…";
            if (measure(cut) <= width)
                return cut;
        }
        return measure("…") <= width ? "…" : string.Empty;
    }

    /// <summary>
    /// A key cap's label as drawn (a bar cell's, the swap-hands cap's, an action button's): the whole <paramref name="label"/> at the largest
    /// font size from <paramref name="size"/> down to <see cref="UiTokens.CapLeastShare"/> of it at which it fits the cap's inner width
    /// <paramref name="inner"/> (<paramref name="measure"/>: a text's width at a size); at that least size and still too wide, cut with an
    /// ellipsis to fit.
    /// </summary>
    public static (string Text, int Size) CapLabel(string label, float inner, int size, Func<string, int, float> measure)
    {
        int least = Math.Max(1, (int)MathF.Ceiling(size * UiTokens.CapLeastShare));
        for (int s = size; s >= least; s--)
        {
            if (measure(label, s) <= inner)
                return (label, s);
        }
        return (Cut(label, inner, text => measure(text, least)), least);
    }

    /// <summary>
    /// The icon square the maptexts of an entry drawn in <paramref name="placed"/> stand on, which they scale with: a hand box's picture square, a
    /// worn slot's in the character panel (<paramref name="panel"/>, its cell number <paramref name="cell"/>: the square its picture fills, as a bar
    /// cell's item, <see cref="HandPicture"/>), a bar slot's in its cell; null for an entry at its own place (its screen_loc's square at the HUD's
    /// pixel scale) or a worn slot without a cell.
    /// </summary>
    public static HudRect? MaptextSquare(LiveHudRole placed, in HandsLayout hands, in TabInventoryLayout panel = default, int cell = -1) => placed switch
    {
        LiveHudRole.LeftHand => HandPicture(hands.Left, hands.Unit),
        LiveHudRole.RightHand => HandPicture(hands.Right, hands.Unit),
        LiveHudRole.WornSlot when panel.CellAt(cell).Width > 0f => HandPicture(panel.CellAt(cell), panel.CellUnit),
        LiveHudRole.BarSlot when !hands.Belt && cell is >= 1 and <= BarCells => HandPicture(BarCell(hands, cell), hands.Unit), // the belt hotbar's cells draw their own texts
        _ => null,
    };

    // the room the bottom row keeps on each side of the screen's middle when it decides whether to shrink: the half of the row before ui-overhaul.md
    // section 10 (ten cells of 48 with a gap of 16 between two groups, a hand gap and an active box: 336), so the row shrinks at the same sizes as
    // before and the corner group, the chat and the bottom-left worn tab (DV789) keep their room; tg's six slots and the hands reach 288 to the left
    // and 192 to the right of it, within that; and the row's height with the room under it, reference pixels
    private const float RowHalf = (10 * UiTokens.HotbarSlot + UiTokens.HotbarGroupGap) / 2f + UiTokens.HandGap + UiTokens.HandActive,
        RowHeight = UiTokens.HotbarMargin + UiTokens.HandActive;

    /// <summary>
    /// Screen pixels per reference pixel of the bottom row (the hands' row and the bottom-right group, <see cref="CornerMetrics"/>): the HUD's unit
    /// (<see cref="UiTokens.Unit"/>), less where the row centred on the screen would reach the group (the row and the group then shrink together,
    /// so the row always fits centred between the group and the same room at the left edge), and no taller than a fifth of the screen's height.
    /// It never falls as the HUD scale rises.
    /// </summary>
    public static float BandUnit(in HudMetrics metrics) => UiTokens.BarUnit(metrics) * BandShrink(metrics);

    // the bottom-right buttons' unit: their own scale, shrunk with the row
    private static float GroupUnit(in HudMetrics metrics) => UiTokens.CornerUnit(metrics) * BandShrink(metrics);

    // the share both the row (at the bar's scale) and the group (at the buttons' scale) are drawn at: less than one where the row centred on
    // the screen would reach the group or be taller than a fifth of the screen, never less than a tenth
    private static float BandShrink(in HudMetrics metrics)
    {
        float bar = UiTokens.BarUnit(metrics), group = UiTokens.CornerUnit(metrics);
        // the room the group and a gap take from the right edge, reference pixels: to tg's pull button's own place (ui_acti), kept for the Tab row's
        // zone selector (the pull button stands over the resist button)
        float reach = metrics.Width - ScreenLoc.Place(ActiLoc, CornerAt(metrics, 1f), 32, 32, 0, 0, out _).Left + UiTokens.DollPanelGap;
        float fit = Math.Min(metrics.Width / (2f * (RowHalf * bar + reach * group)), metrics.Height * 0.2f / (RowHeight * bar));
        return Math.Clamp(fit, 0.1f, 1f);
    }

    // The row at the bottom at the bottom row's unit: the belt hotbar's (BeltRow) or the slot keys' (SlotRow).
    private static HandsLayout Row(in HudMetrics metrics, bool leftActive, bool rightActive, HandsArrangement arrangement, bool storageEnds = false)
        => metrics.BeltHotbar ? BeltRow(metrics, leftActive, rightActive, arrangement, storageEnds) : SlotRow(metrics, leftActive, rightActive, arrangement);

    // The slot keys' row: the hand boxes facing each other on the screen's middle, the slot cells round them.
    private static HandsLayout SlotRow(in HudMetrics metrics, bool leftActive, bool rightActive, HandsArrangement arrangement)
    {
        float k = BandUnit(metrics);
        float bottom = MathF.Round(metrics.Height - UiTokens.HotbarMargin * k);
        float slot = MathF.Round(UiTokens.HotbarSlot * k);
        float active = MathF.Round(UiTokens.HandActive * k), handGap = MathF.Round(UiTokens.HandGap * k);
        // DEVIATION(DV780): together, the other hand's box is smaller by only TogetherEmphasis of upstream's step
        float other = arrangement == HandsArrangement.Together
            ? MathF.Round((UiTokens.HandActive - (UiTokens.HandActive - UiTokens.HandInactive) * TogetherEmphasis) * k)
            : MathF.Round(UiTokens.HandInactive * k);
        float near = leftActive ? active : other, far = rightActive ? active : other;
        float facing = MathF.Round(metrics.Width / 2f - handGap / 2f), pairLeft = facing - active, pairRight = facing + handGap + active;
        float barLeft = pairLeft - handGap - MathF.Round((CellOffset(BarLeftCells) + UiTokens.HotbarSlot) * k);
        float shift = pairRight + handGap - (barLeft + MathF.Round(CellOffset(BarLeftCells + 1) * k));
        float barRight = barLeft + MathF.Round((CellOffset(BarCells) + UiTokens.HotbarSlot) * k) + shift;
        return new HandsLayout(new HudRect(facing - near, bottom - near, near, near), new HudRect(facing + handGap, bottom - far, far, far),
            new HudRect(barLeft, bottom - slot, barRight - barLeft, slot), k, SplitAt: BarLeftCells, SplitShift: shift, Together: arrangement == HandsArrangement.Together);
    }


    // ---- the belt hotbar's row (its mode, ui-overhaul.md section 10: the ten cells between the hands) ----

    /// <summary>DV780: with the hands together, the belt hotbar's cells left of the boxes (the belt's first five); the rest stand right of them.</summary>
    public const int TogetherCellsLeft = 5;

    // tg's slot ids (__DEFINES/inventory.dm ITEM_SLOT_BELT, ITEM_SLOT_BACK, ITEM_SLOT_SUITSTORE)
    private const uint BeltSlot = 1u << 9, BackSlot = 1u << 10, SuitStorageSlot = 1u << 14;

    /// <summary>
    /// DV780, the belt hotbar's mode: the worn slots the row shows at its ends, the bar's cell size, a group gap apart: tg's backpack and belt slots
    /// at the left end (the belt nearer the bar's belt cells), its suit storage at the right end. The pockets and the ID are the bar's own cells.
    /// </summary>
    public static readonly uint[] StorageLeft = { BackSlot, BeltSlot }, StorageRight = { SuitStorageSlot };

    /// <summary>
    /// DV780: where the belt hotbar's row shows tg's worn slot <paramref name="slotId"/> (<see cref="StorageLeft"/>, <see cref="StorageRight"/>): beyond
    /// the bar's ends with the hands together, beyond the boxes' places at the active size with them split; empty for another slot or without the
    /// storage ends.
    /// </summary>
    public static HudRect RowStorageCell(in HandsLayout hands, uint slotId)
    {
        if (!hands.StorageEnds || !hands.Belt)
            return default;
        if (hands.Condensed)
            return CondensedCell(hands, slotId switch { SuitStorageSlot => 0, BeltSlot => 2, BackSlot => 3, _ => -1 });
        float k = hands.Unit, side = BarCell(hands, 1).Width, gap = MathF.Round(UiTokens.HotbarGroupGap * k);
        float reach = hands.SplitAt > 0 ? 0f : MathF.Round(UiTokens.HandGap * k) + MathF.Round(UiTokens.HandActive * k);
        int left = Array.IndexOf(StorageLeft, slotId), right = Array.IndexOf(StorageRight, slotId);
        if (left < 0 && right < 0)
            return default;
        float x = left >= 0 ? hands.Hotbar.Left - reach - (StorageLeft.Length - left) * (side + gap) : hands.Hotbar.Right + reach + gap + right * (side + gap);
        return new HudRect(x, hands.Hotbar.Bottom - side, side, side);
    }

    // DV780: how far one side of the belt hotbar's row reaches from its middle, reference pixels: the split row's half, or the together row's boxes
    // and cells on that side, with the storage slots beyond them
    private static float SideReach(bool together, bool storageEnds, bool left)
    {
        const float pair = UiTokens.HandActive + UiTokens.HandGap / 2f + UiTokens.HandGap, cell = UiTokens.HotbarSlot + UiTokens.HotbarGroupGap;
        float reach = !together ? RowHalf
            : left ? pair + BeltCellOffset(TogetherCellsLeft) + UiTokens.HotbarSlot
            : pair + BeltCellOffset(HotbarMessage.CellCount) + UiTokens.HotbarSlot - BeltCellOffset(TogetherCellsLeft + 1);
        return reach + (storageEnds ? (left ? StorageLeft.Length : StorageRight.Length) * cell : 0f);
    }

    // The belt hotbar's row centred at the bottom at the bottom row's unit: the bar between the hand boxes (DV780: with the hands together both boxes
    // in the middle, the bar split round them; with the storage ends tg's backpack, belt and suit storage beyond them).
    private static HandsLayout BeltRow(in HudMetrics metrics, bool leftActive, bool rightActive, HandsArrangement arrangement, bool storageEnds)
    {
        bool together = arrangement == HandsArrangement.Together;
        float k = BandUnit(metrics);
        // DEVIATION(DV780): a row that reaches further than the split one on either side is drawn smaller to reach no further, so nothing around it
        // moves (4 pixels kept for its pieces' rounding to whole pixels)
        if (together || storageEnds)
            k = Math.Min(k, (RowHalf * k - 4f) / Math.Max(SideReach(together, storageEnds, left: true), SideReach(together, storageEnds, left: false)));
        float bottom = MathF.Round(metrics.Height - UiTokens.HotbarMargin * k);
        float slot = MathF.Round(UiTokens.HotbarSlot * k), width = MathF.Round(UiTokens.HotbarWidth * k);
        float active = MathF.Round(UiTokens.HandActive * k), other = MathF.Round(UiTokens.HandInactive * k), handGap = MathF.Round(UiTokens.HandGap * k);
        if (together)
        {
            // DEVIATION(DV780): the two boxes side by side, facing each other a hand gap apart on the screen's middle, so a swap moves neither; the
            // other hand's box smaller by TogetherEmphasis of upstream's step; the bar's first TogetherCellsLeft cells left of them and the rest right
            // of them, a hand gap from the boxes' places at the active size
            other = MathF.Round((UiTokens.HandActive - (UiTokens.HandActive - UiTokens.HandInactive) * TogetherEmphasis) * k);
            float near = leftActive ? active : other, far = rightActive ? active : other;
            float facing = MathF.Round(metrics.Width / 2f - handGap / 2f), pairLeft = facing - active, pairRight = facing + handGap + active;
            float barLeft = pairLeft - handGap - MathF.Round((BeltCellOffset(TogetherCellsLeft) + UiTokens.HotbarSlot) * k);
            float shift = pairRight + handGap - (barLeft + MathF.Round(BeltCellOffset(TogetherCellsLeft + 1) * k));
            float barRight = barLeft + MathF.Round((BeltCellOffset(HotbarMessage.CellCount) + UiTokens.HotbarSlot) * k) + shift;
            return new HandsLayout(new HudRect(facing - near, bottom - near, near, near), new HudRect(facing + handGap, bottom - far, far, far),
                new HudRect(barLeft, bottom - slot, barRight - barLeft, slot), k, SplitAt: TogetherCellsLeft, SplitShift: shift, Together: true,
                StorageEnds: storageEnds, Belt: true);
        }
        var hotbar = new HudRect(MathF.Round((metrics.Width - width) / 2f), bottom - slot, width, slot);
        float leftSide = leftActive ? active : other, rightSide = rightActive ? active : other;
        var leftBox = new HudRect(hotbar.Left - handGap - leftSide, bottom - leftSide, leftSide, leftSide);
        var rightBox = new HudRect(hotbar.Right + handGap, bottom - rightSide, rightSide, rightSide);
        return new HandsLayout(leftBox, rightBox, hotbar, k, StorageEnds: storageEnds, Belt: true);
    }

    // where the belt hotbar's cell `cell` (1 to 10) starts in its bar, reference pixels from its left: the belt's seven, then the pockets' two and the
    // ID slot's one as one group, the cells a slot gap apart within a group and a group gap apart between the groups
    private static float BeltCellOffset(int cell)
    {
        float offset = (cell - 1) * (UiTokens.HotbarSlot + UiTokens.HotbarSlotGap);
        if (cell > HotbarMessage.BeltCells)
            offset += UiTokens.HotbarGroupGap - UiTokens.HotbarSlotGap;
        return offset;
    }

    /// <summary>
    /// The belt hotbar's mode: the screen entry id the HUD pick reports for the belt's cell <paramref name="cell"/> (1 to 7), which is ours, not a tg
    /// entry: below zero, where no screen entry of the server's is (<see cref="BeltCellOf"/>).
    /// </summary>
    public static long BeltCellId(int cell) => -cell;

    /// <summary>The belt's cell (1 to 7) a HUD pick's <paramref name="target"/> names (<see cref="BeltCellId"/>); 0 for anything else.</summary>
    public static int BeltCellOf(in ClickTarget target)
        => target.Kind == TargetKind.Screen && target.Id is <= -1 and >= -HotbarMessage.BeltCells ? (int)-target.Id : 0;

    /// <summary>
    /// What the HUD pick gets for the belt hotbar's belt cells on the bar (<paramref name="hands"/>): each whole cell under its <see cref="BeltCellId"/>,
    /// so a click on it under Tab is that cell's press (<see cref="PlaySession.Click(in ClickTarget, ClickButton, ClickModifiers, ShotAim?)"/>); none
    /// while the interface is hidden (<paramref name="hidden"/>: the cells are not drawn, so not clickable) or on the slot keys' row.
    /// </summary>
    public static void BeltDrawn(in HandsLayout hands, List<HudDrawn> into, bool hidden = false)
    {
        if (hidden || !hands.Belt || hands.Condensed)
            return;
        for (int cell = 1; cell <= HotbarMessage.BeltCells; cell++)
            into.Add(new HudDrawn(BeltCellId(cell), BarCell(hands, cell), null, 0, 0));
    }

    /// <summary>
    /// The belt hotbar's mode: what cell <paramref name="cell"/> (1 to 10) of the bar <paramref name="bar"/> shows at <paramref name="now"/> (the clock of
    /// <see cref="HotbarModel.Apply"/>), its key cap from <paramref name="bindings"/>, over tg's slot picture of the cell. Empty: a dim cap only;
    /// holding: the item's picture; out (its item in one of the player's hands): the picture at <see cref="UiTokens.HotbarOutAlpha"/>; refused: a red
    /// rim for <see cref="UiTokens.HotbarRefusedSeconds"/> from <see cref="HotbarModel.RefusedAt"/>. With no belt worn the belt's cells are empty cells
    /// at <see cref="UiTokens.HotbarNoBeltAlpha"/>.
    /// </summary>
    public static HotbarCellLook CellLook(HotbarModel bar, int cell, KeyBindings bindings, double now)
    {
        bool belt = cell <= HotbarMessage.BeltCells;
        HotbarCell shown = belt && !bar.BeltWorn ? HotbarCell.Empty : bar.Cells[cell - 1];
        float alpha = belt && !bar.BeltWorn ? UiTokens.HotbarNoBeltAlpha : 1f;
        string cap = KeyChips.KeyOf(bindings, PlayAction.Hotbar1 + (byte)(cell - 1));
        bool refused = bar.RefusedCell == cell && now >= bar.RefusedAt && now - bar.RefusedAt < UiTokens.HotbarRefusedSeconds;
        uint rim = refused ? UiTokens.HotbarRefusedRim : 0u;
        return shown.State switch
        {
            HotbarCellState.Holding => new HotbarCellLook(alpha, shown.Appearance, 1f, cap, 1f, rim),
            HotbarCellState.Out => new HotbarCellLook(alpha, shown.Appearance, UiTokens.HotbarOutAlpha, cap, 1f, rim),
            _ => new HotbarCellLook(alpha, TableRef.None, 0f, cap, UiTokens.HotbarEmptyCapAlpha, rim),
        };
    }

    // Two rectangles share some area (an empty one shares none).
    private static bool Over(HudRect a, HudRect b)
        => a.Width > 0 && a.Height > 0 && b.Width > 0 && b.Height > 0 && a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    // ---- the bottom bar's slots (ui-overhaul.md section 10, DV693) ----

    /// <summary>
    /// The bar's cell tg's slot <paramref name="slotId"/> is drawn as, 0 for any other slot: 1 suit storage, 2 the ID, 3 the belt, 4 the back, 5 the left
    /// pocket, 6 the right one; with the belt hotbar (<paramref name="belt"/>) 8 the left pocket, 9 the right one, 10 the ID slot.
    /// </summary>
    public static int BarCellOfSlot(uint slotId, bool belt = false) => !belt ? SlotKeys.CellOfSlot(slotId) : slotId switch
    {
        LeftPocketSlot => HotbarMessage.BeltCells + 1,
        RightPocketSlot => HotbarMessage.BeltCells + 2,
        IdSlot => HotbarMessage.CellCount,
        _ => 0,
    };

    // tg's slot ids of the pockets and the ID slot (__DEFINES/inventory.dm ITEM_SLOT_LPOCKET, ITEM_SLOT_RPOCKET, ITEM_SLOT_ID)
    private const uint LeftPocketSlot = 1u << 15, RightPocketSlot = 1u << 16, IdSlot = 1u << 8;

    // where cell `cell` (1 to 6) starts in the bar, reference pixels from its left before the cells right of the hands are moved past them: the
    // cells a slot gap apart
    private static float CellOffset(int cell) => (cell - 1) * (UiTokens.HotbarSlot + UiTokens.HotbarSlotGap);

    /// <summary>
    /// Where the bar's cell <paramref name="cell"/> (1 to <see cref="BarCells"/>) is: a square of <see cref="UiTokens.HotbarSlot"/> on the bar's
    /// bottom line, <see cref="UiTokens.HotbarSlotGap"/> from its neighbour on its side of the hands, the cells right of the hands moved past them by
    /// <see cref="HandsLayout.SplitShift"/>, the last one ending at the bar's right end. Both edges are rounded on their own, so the cells stand at whole
    /// pixels and never over each other.
    /// </summary>
    public static HudRect BarCell(in HandsLayout hands, int cell)
    {
        if (hands.Condensed)
            return hands.Belt ? CondensedCell(hands, cell switch { 8 => 4, 9 => 5, 10 => 1, _ => -1 }) : default;
        float k = hands.Unit, offset = hands.Belt ? BeltCellOffset(cell) : CellOffset(cell); // the belt hotbar's ten cells, or the six slots
        float shift = hands.SplitAt > 0 && cell > hands.SplitAt ? hands.SplitShift : 0f;
        float left = hands.Hotbar.Left + MathF.Round(offset * k) + shift, right = hands.Hotbar.Left + MathF.Round((offset + UiTokens.HotbarSlot) * k) + shift;
        float side = Math.Min(right - left, hands.Hotbar.Height); // no taller than the bar (its height was rounded on its own): kept at its right edge
        return new HudRect(right - side, hands.Hotbar.Bottom - side, side, side);
    }

    /// <summary>The side of the row's cells, screen pixels (the belt's first cell's, which a condensed row leaves out).</summary>
    public static float CellSide(in HandsLayout hands) => hands.Condensed ? MathF.Round(UiTokens.HotbarSlot * hands.Unit) : BarCell(hands, 1).Width;

    // DV791: the condensed belt hotbar row's cell `index`: 0 to 3 left of the hands from the row's left (suit storage, the ID slot, the belt, the backpack),
    // 4 and 5 right of them (the pockets); none for -1
    private static HudRect CondensedCell(in HandsLayout hands, int index)
    {
        if (index < 0)
            return default;
        float side = MathF.Round(UiTokens.HotbarSlot * hands.Unit), gap = MathF.Round(UiTokens.HotbarSlotGap * hands.Unit);
        float left = index < 4 ? hands.Hotbar.Left + index * (side + gap) : hands.Hotbar.Right - (6 - index) * side - (5 - index) * gap;
        return new HudRect(left, hands.Hotbar.Bottom - side, side, side);
    }

    // DEVIATION(DV791): the bottom row without the belt cells: the pair of boxes in the middle as the together row has them (the view's or the screen's
    // middle). With the belt hotbar the ID, the pockets and the worn slots stay round them (four cells left, two right, a slot gap apart and a hand gap
    // from the boxes' places at the active size); with the slot keys the six slot cells go too, and the keys work as before. Made smaller to fit
    // between tg's inventory toggle, its bottom-right menu and `within`, as the other rows are.
    private static HandsLayout CondensedRow(in HudMetrics metrics, bool leftActive, bool rightActive, bool storageEnds)
    {
        bool cells = metrics.BeltHotbar;
        float centre = metrics.Width / 2f, u = UiTokens.BarUnit(metrics);
        float cellsSpan = cells ? UiTokens.HandGap + 4 * UiTokens.HotbarSlot + 3 * UiTokens.HotbarSlotGap : 0f;
        float k = Math.Max(0.1f, Math.Min(BandUnit(metrics), (centre - UiTokens.ScreenMargin * u) / (UiTokens.HandActive + 1.5f * UiTokens.HandGap + cellsSpan)));
        float bottom = MathF.Round(metrics.Height - UiTokens.HotbarMargin * k);
        float slot = MathF.Round(UiTokens.HotbarSlot * k), slotGap = MathF.Round(UiTokens.HotbarSlotGap * k), handGap = MathF.Round(UiTokens.HandGap * k);
        float active = MathF.Round(UiTokens.HandActive * k), other = MathF.Round((UiTokens.HandActive - (UiTokens.HandActive - UiTokens.HandInactive) * TogetherEmphasis) * k);
        float leftSide = leftActive ? active : other, rightSide = rightActive ? active : other;
        float facing = MathF.Round(centre - handGap / 2f), pairLeft = facing - active, pairRight = facing + handGap + active;
        float rowLeft = cells ? pairLeft - handGap - 4 * slot - 3 * slotGap : pairLeft, rowRight = cells ? pairRight + handGap + 2 * slot + slotGap : pairRight;
        return new HandsLayout(new HudRect(facing - leftSide, bottom - leftSide, leftSide, leftSide), new HudRect(facing + handGap, bottom - rightSide, rightSide, rightSide),
            new HudRect(rowLeft, bottom - slot, rowRight - rowLeft, slot), k, Together: true, StorageEnds: storageEnds, Belt: cells, Condensed: true);
    }

    /// <summary>
    /// Whether a HUD pick's <paramref name="target"/> is one of ours, not a screen entry of the server's (slice 4A's own sprite, the storage panels'
    /// cells): its id is below zero. The server is never told of one.
    /// </summary>
    public static bool IsOurs(in ClickTarget target) => target.Kind == TargetKind.Screen && target.Id < 0;

    /// <summary>
    /// What the HUD pick gets for tg's slot <paramref name="entryId"/> drawn as the bar's cell <paramref name="cell"/> (1 to 6): the whole cell under the
    /// slot's id, and over it the cell's picture square (<see cref="HandPicture"/>) with the slot's items (<paramref name="children"/>, its
    /// vis_contents), so a click on the item's pixels is the item's and anywhere else on the cell tg's slot's, as on a hand box.
    /// </summary>
    public static void BarSlotDrawn(in HandsLayout hands, long entryId, int cell, IReadOnlyList<HudChildDrawn> children, List<HudDrawn> into)
        => SlotCellDrawn(BarCell(hands, cell), hands.Unit, entryId, children, into);

    /// <summary>
    /// What the HUD pick gets for tg's slot <paramref name="entryId"/> drawn in the cell <paramref name="rect"/> (a bar cell, or slice 4A's character
    /// panel's at <paramref name="unit"/>): the whole cell under the slot's id, and over it the cell's picture square with the slot's items
    /// (<paramref name="children"/>), so a click on an item's pixels is the item's and anywhere else on the cell tg's slot's.
    /// </summary>
    public static void SlotCellDrawn(HudRect rect, float unit, long entryId, IReadOnlyList<HudChildDrawn> children, List<HudDrawn> into)
    {
        into.Add(new HudDrawn(entryId, rect, null, 0, 0));
        into.Add(new HudDrawn(entryId, HandPicture(rect, unit), null, 0, 0, children));
    }

    /// <summary>
    /// A key cap (a bar cell's, a tg action button's), <paramref name="width"/> screen pixels wide at most (its label's measure), in the top left corner of <paramref name="cell"/>
    /// at <paramref name="unit"/> screen pixels per reference pixel: the swap-hands cap's size, inset and look, wholly inside it; its label as <see cref="CapLabel"/> fits it.
    /// </summary>
    public static HudRect CellCap(HudRect cell, float unit, float width)
    {
        float inset = Math.Max(1f, MathF.Round(UiTokens.SwapCapInset * unit));
        float height = Math.Min(MathF.Round(UiTokens.SwapCapHeight * unit), cell.Height - 2 * inset), w = Math.Min(MathF.Ceiling(width), cell.Width - 2 * inset);
        return height <= 0f || w <= 0f ? default : new HudRect(cell.Left + inset, cell.Top + inset, w, height);
    }

    /// <summary>
    /// What bar cell <paramref name="cell"/> (1 to 6) draws over tg's slot picture and the slot's own items: its key cap, the first key bound to that
    /// slot's key action in <paramref name="bindings"/> (no cap while it is unbound), dim while the slot is empty (<paramref name="empty"/>), and the rim
    /// <paramref name="rim"/> (a refused move's blink, a drag's mark; 0 for none).
    /// </summary>
    public static HotbarCellLook SlotLook(int cell, KeyBindings bindings, bool empty, uint rim = 0u)
        => new(1f, TableRef.None, 1f, KeyChips.KeyOf(bindings, SlotKeys.ActionOf(cell)), empty ? UiTokens.HotbarEmptyCapAlpha : 1f, rim);

    /// <summary>The square inside a hand box that the held item's 32 x 32 icon square fills.</summary>
    public static HudRect HandPicture(HudRect box, float unit)
    {
        float inset = MathF.Round(UiTokens.HandInset * unit);
        return new HudRect(box.Left + inset, box.Top + inset, Math.Max(1f, box.Width - 2 * inset), Math.Max(1f, box.Height - 2 * inset));
    }

    /// <summary>
    /// Where a held item's own picture (<paramref name="width"/> x <paramref name="height"/> pixels, its icon square at <paramref name="originX"/>,
    /// <paramref name="originY"/> from the lower left) is drawn when its holder's 32 x 32 icon square is <paramref name="square"/> and the holder's
    /// pixel offset is (<paramref name="shiftX"/>, <paramref name="shiftY"/>): the same pixels <see cref="HudPicker"/> hits for that child
    /// (<see cref="HudChildDrawn"/>), a picture too big for the square fitted into it (DV575).
    /// </summary>
    public static HudRect ChildPicture(HudRect square, int width, int height, int originX, int originY, int shiftX = 0, int shiftY = 0)
    {
        float k = square.Width / 32f, fit = HudChildDrawn.FitOf(width, height);
        if (fit > 0f)
        {
            float w = width * fit, h = height * fit;
            return new HudRect(square.Left + (shiftX + (32 - w) / 2f) * k, square.Bottom - (shiftY + (32 - h) / 2f + h) * k, w * k, h * k);
        }
        return new HudRect(square.Left + (shiftX - originX) * k, square.Bottom - (shiftY - originY + height) * k, width * k, height * k);
    }

    /// <summary>
    /// What the HUD pick gets for the doll entry <paramref name="id"/>: the doll's own 32 x 32 icon square in its box, with no picture, so a point
    /// on it is tg's icon pixel whatever size its zones' pictures are (a wound outline grows them).
    /// </summary>
    public static HudDrawn DollDrawn(long id, in LiveHudLayout layout) => new(id, ScreenLoc.FitIcon(layout.Doll, 32, 32, 0, 0), null, 0, 0);

    /// <summary>Where a column of text left of the vitals (the zone labels, the prompts) ends, screen pixels from the left.</summary>
    public static float LeftOfVitals(in LiveHudLayout layout, in HudMetrics metrics) => layout.Left - UiTokens.DollPanelGap * UiTokens.Unit(metrics);

    // tg's lowest row of the bottom-right buttons that stand under the reduced doll's column (ui_above_movement_top, ui_human_area): it stays above it
    private static readonly ScreenLocSpec BottomRow = ScreenLoc.TryParse("EAST-2:26,SOUTH+1:24", out ScreenLocSpec spec) ? spec : default;

    /// <summary>
    /// The vitals. On the human HUD (<paramref name="human"/>; slice E): the full stack (<see cref="VitalsColumn"/>: the
    /// doll, tg's health indicator and mood face, bare against the screen's right edge over tg's combat toggle) wherever it fits at this screen and
    /// scale; else the reduced arrangement, the doll alone, its right edge <see cref="UiTokens.DollPanelGap"/> left of tg's right-hand column (the
    /// tiles at <c>EAST-1</c>, where tg's status indicators then stay), centred vertically and kept above tg's bottom-right buttons and under the
    /// version tag and the ping chip (<see cref="UiTokens.CardTopRoom"/>), the doll made smaller as far as needed. On the other HUDs the same
    /// reduced arrangement, free of the top room. The doll is a whole multiple of tg's pixels (<see cref="UiTokens.DollPixels"/> at the reference
    /// size); everything else scales with <see cref="UiTokens.Unit"/> (the options' HUD scale).
    /// </summary>
    public static LiveHudLayout Layout(in HudMetrics metrics, bool human = false)
    {
        if (human && VitalsColumn(metrics) is LiveHudLayout vitals)
            return vitals;
        float u = UiTokens.VitalsUnit(metrics);
        float right = metrics.Width - 2 * metrics.Tile - UiTokens.DollPanelGap * u; // EAST-1's tile starts two tiles from the right edge
        float floor = ScreenLoc.Place(BottomRow, metrics, 32, 32, 0, 0, out _).Top - UiTokens.DollPanelGap * u;
        float ceiling = human ? UiTokens.TopRoom(metrics) : 0f; // where the doll may start from the top
        int k = DollScaleAt(u);
        while (k > 1 && HudMetrics.IconPixels * k > floor - ceiling)
            k--;
        // never past the screen's left edge (a portrait screen at a large scale), on the human HUD with room for a column of the smallest chips left of it
        float a = UiTokens.AlertsUnit(metrics);
        float room = MathF.Max(1f, MathF.Floor(right - (human ? MathF.Round(UiTokens.AlertStackGap * a) + Math.Min(MathF.Round(UiTokens.AlertChip * a), UiTokens.AlertChipMinPixels) : 0f)));
        while (k > 1 && HudMetrics.IconPixels * k > room)
            k--;
        float side = Math.Min(HudMetrics.IconPixels * k, room);
        float top = MathF.Round(Math.Max(Math.Min(ceiling, Math.Max(0f, floor - side)), Math.Min((metrics.Height - side) / 2f, floor - side)));
        return new LiveHudLayout(new HudRect(MathF.Floor(right - side), top, side, side), k);
    }

    // the doll's whole tg pixels per screen pixel at the reference unit's size (3 at 1080 lines and 100 %)
    private static int DollScaleAt(float u) => Math.Max(1, (int)Math.Round(UiTokens.DollPixels * u, MidpointRounding.AwayFromZero));

    // tg's sleep button (ui_above_throw), at tg's place with the reduced arrangement
    private static readonly ScreenLocSpec SleepLoc = Loc("EAST-1:28,SOUTH+1:41");

    /// <summary>
    /// The full vitals stack (slice E), or null where it does not fit: three pictures, no box, centred on one vertical axis
    /// (<see cref="Axis"/>) placed so that the widest, the doll's square, touches the screen's right edge (tg's pictures carry their own transparent
    /// margin), the others centred on it at whole pixels, <see cref="UiTokens.VitalsMargin"/> apart, top to bottom the doll at
    /// its whole-pixel scale S and tg's health indicator and mood face at S - 1 (at least 1), anchored at the bottom: the mood face's bottom
    /// <see cref="UiTokens.VitalsMargin"/> over the top of the bottom-right group (<see cref="CornerTop"/>: tg's pull button over the resist button over
    /// the combat toggle, ui-overhaul.md section 12). It keeps under the version tag and the
    /// ping and FPS chip (<see cref="UiTokens.CardTopRoom"/>): S steps down while it does not fit, never for the chips; null when even S = 1 does not.
    /// It depends on the screen and the scale alone.
    /// </summary>
    public static LiveHudLayout? VitalsColumn(in HudMetrics metrics)
    {
        float u = UiTokens.VitalsUnit(metrics), gap = MathF.Round(UiTokens.VitalsMargin * u);
        float width = metrics.Width;
        // whole pixels (tg's combat toggle can stand at a fraction of one), so every square of the stack is whole
        float floor = MathF.Floor(CornerTop(metrics) - gap);
        float ceiling = MathF.Ceiling(UiTokens.TopRoom(metrics));
        const float icon = HudMetrics.IconPixels;
        for (int s = DollScaleAt(u); s >= 1; s--)
        {
            int cell = Math.Max(1, s - 1);
            if (floor - icon * (s + 3 * cell) - 3 * gap < ceiling)
                continue;
            // the doll's square (the widest) against the edge, the axis its middle; the others centred on it (a square of 32 tg pixels at a whole
            // scale is an even number of screen pixels, so their halves are whole)
            float axis = MathF.Floor(width) - icon * s / 2f;
            var stamina = new HudRect(axis - icon * cell / 2f, floor - icon * cell, icon * cell, icon * cell);
            var mood = stamina with { Top = stamina.Top - gap - icon * cell };
            var health = mood with { Top = mood.Top - gap - icon * cell };
            var doll = new HudRect(axis - icon * s / 2f, health.Top - gap - icon * s, icon * s, icon * s);
            return new LiveHudLayout(doll, s, true, health, mood, cell, stamina);
        }
        return null;
    }

    /// <summary>The vertical axis the full stack's pictures and the chips above them are centred on: the doll's middle, screen pixels from the left.</summary>
    public static float Axis(in LiveHudLayout layout) => layout.Doll.Left + layout.Doll.Width / 2f;

    /// <summary>
    /// The square that the 32 x 32 icon of the re-placed vitals entry of <paramref name="role"/> fills (null for any other role or without the full
    /// stack): tg's health indicator's or tg's mood face's.
    /// </summary>
    public static HudRect? VitalSquare(LiveHudRole role, in LiveHudLayout layout) => !layout.Vitals ? null : role switch
    {
        LiveHudRole.Health => layout.Health,
        LiveHudRole.Mood => layout.Mood,
        LiveHudRole.Stamina => layout.Stamina,
        _ => null,
    };

    // ---- the held-item hint strip above the hands ----

    /// <summary>
    /// The side of the hint strip's item picture at a strip <paramref name="height"/> screen pixels high: the held item's 32 x 32 icon at the
    /// largest whole number of screen pixels per tg pixel that fits; a strip lower than 32 fits it smaller.
    /// </summary>
    public static float HintPicture(float height) => height >= HudMetrics.IconPixels ? HudMetrics.IconPixels * MathF.Floor(height / HudMetrics.IconPixels) : Math.Max(1f, height);

    /// <summary>
    /// The hint strip's natural width at <paramref name="unit"/> screen pixels per reference pixel: <see cref="UiTokens.HintPad"/> at each end, the
    /// item's picture, then each entry (its key cap's and its verb's widths at the compact size, <paramref name="entries"/>, measured by the caller)
    /// <see cref="UiTokens.HintGap"/> after the one before, its cap <see cref="UiTokens.HintCapGap"/> before its verb.
    /// </summary>
    public static float HintWidth(float unit, IReadOnlyList<(float Cap, float Verb)> entries)
    {
        float width = 2 * UiTokens.HintPad * unit + HintPicture(MathF.Round(UiTokens.HintHeight * unit));
        foreach ((float cap, float verb) in entries)
            width += UiTokens.HintGap * unit + cap + UiTokens.HintCapGap * unit + verb;
        return width;
    }

    // the right column's status icons, which stay at tg's places with the reduced arrangement, the sleep button among them: the hint strip keeps
    // clear of them, and of the bottom-right group's first row (CornerSquare; the Tab row has no strip under it)
    private static readonly ScreenLocSpec[] HintClear =
    {
        SleepLoc, HealthLoc, MoodLoc, HungerLoc, Loc("EAST-1:28,CENTER-3:14"), Loc("EAST-1:28,CENTER+1:21"), Loc("EAST-1:28,CENTER-4:14"),
    };

    // the bottom-right group's first row, drawn under Tab and in first person
    private static readonly LiveHudRole[] CornerRow = { LiveHudRole.CombatToggle, LiveHudRole.MoveIntent, LiveHudRole.Pull, LiveHudRole.Resist, LiveHudRole.Rest };

    /// <summary>
    /// Where the held-item hint strip goes over the hands' row <paramref name="row"/>, and the share of its size it is drawn at (<paramref name="share"/>;
    /// an empty rectangle where it is left out): its natural width <paramref name="natural"/> (<see cref="HintWidth"/>; 0: none), centred on the
    /// hotbar, its bottom <see cref="UiTokens.HintRise"/> over the row's top line (the taller, active box; slice E). One wider than the row
    /// (both boxes at the active size) is made smaller as one to the row's width, its text to no less than
    /// <see cref="UiTokens.HintLeastShare"/> of the prompts' size; below that it is left out. It is shown only where it is wholly on the screen and
    /// clear of tg's entries still drawn, the vitals
    /// (<paramref name="column"/>), every chip it can show (<see cref="MaxChips"/>) and the widest prompt block beside the crosshair. It never moves
    /// the row and does not change with a swap: it depends on the screen, the scale and the row's place alone (and the bound keys it names).
    /// </summary>
    public static HudRect HintBy(in HudMetrics metrics, in HandsLayout row, in LiveHudLayout column, float natural, out float share)
    {
        share = 0f;
        if (natural <= 0f)
            return default;
        float u = UiTokens.BarUnit(metrics), rowWidth = RowWidth(row);
        float fit = natural > rowWidth ? rowWidth / natural : 1f;
        if (fit * UiTokens.HintShare < UiTokens.HintLeastShare - 0.0001f)
            return default;
        float width = MathF.Floor(natural * fit), height = MathF.Round(UiTokens.HintHeight * u * fit);
        float bottom = HintBottom(metrics, row);
        var hint = new HudRect(MathF.Round(RowMiddle(row) - width / 2f), bottom - height, width, height);
        if (Over(hint, row.ExtraLeft) || Over(hint, row.ExtraRight))
        {
            float pairTop = row.ExtraLeft.Width > 0f ? row.ExtraLeft.Top : row.ExtraRight.Top;
            hint = hint with { Top = pairTop - MathF.Round(UiTokens.HintRise * u) - height };
        }
        if (hint.Left < 0f || hint.Top < 0f || hint.Right > metrics.Width || hint.Bottom > metrics.Height)
            return default;
        foreach (ScreenLocSpec spec in HintClear)
        {
            if (Over(hint, ScreenLoc.Place(spec, metrics, 32, 32, 0, 0, out _)))
                return default;
        }
        foreach (LiveHudRole role in CornerRow)
        {
            if (Over(hint, CornerSquare(role, metrics, column).Value))
                return default;
        }
        List<HudRect> chips = AlertStack(metrics, MaxChips, column);
        foreach (HudRect ours in new List<HudRect>(chips) { column.Doll, column.Health, column.Mood, column.Stamina })
        {
            if (Over(hint, ours))
                return default;
        }
        float edge = Math.Min(LeftOfVitals(column, metrics), LeftOfAlerts(chips, metrics));
        HudRect prompt = KeyChips.PromptBlock(metrics, metrics.PromptLines, UiTokens.PromptMaxWidth * UiTokens.TipUnit(metrics), metrics.Width / 2f, metrics.Height / 2f,
            KeyChips.SightReach(false, 0f, 70f, metrics.Height, 1f), edge);
        if (Over(hint, prompt))
            return default;
        share = fit;
        return hint;
    }

    // the hint strip's bottom: at the whole pixel above the active box (the row's place can end at a fraction of one), so the strip and its picture
    // stand at whole pixels
    private static float HintBottom(in HudMetrics metrics, in HandsLayout row)
        => MathF.Floor(row.Hotbar.Bottom - MathF.Round(UiTokens.HandActive * row.Unit)) - MathF.Round(UiTokens.HintRise * UiTokens.BarUnit(metrics));

    /// <summary>
    /// The largest place the hint strip can take over the hands' row <paramref name="row"/> (<see cref="HintBy"/>): as wide as the row with both boxes
    /// at the active size, at its full height, whatever item and keys it names (the chat keeps clear of it, <see cref="ChatPlace"/>).
    /// </summary>
    public static HudRect HintSpan(in HudMetrics metrics, in HandsLayout row)
    {
        float width = RowWidth(row), height = MathF.Round(UiTokens.HintHeight * UiTokens.BarUnit(metrics)), bottom = HintBottom(metrics, row);
        return new HudRect(MathF.Round(RowMiddle(row) - width / 2f), bottom - height, width, height);
    }

    /// <summary>
    /// The square the held item's 32 x 32 icon fills at the hint strip's left: <see cref="HintPicture"/> of the strip's height, after its end padding
    /// (at <paramref name="share"/> of its size), centred in its height; empty without a strip.
    /// </summary>
    public static HudRect HintPictureSquare(HudRect hint, float unit, float share)
    {
        if (hint.Width <= 0f)
            return default;
        float side = HintPicture(hint.Height);
        return new HudRect(hint.Left + MathF.Round(UiTokens.HintPad * unit * share), hint.Top + MathF.Floor((hint.Height - side) / 2f), side, side);
    }

    /// <summary>
    /// The most chips the layouts make room for: tg's five alerts and slice E's status chips (hunger, stamina, internals, suit cell, sleep) with two
    /// more status displays of another body.
    /// </summary>
    public const int MaxChips = 12;

    // ---- slice D: tg's alerts as chips by the vitals, above them or left of them ----

    /// <summary>
    /// Where an alert stands in tg's order: its index in tg's column (alert.dm get_ui_alert_placement, read from the screen_loc tg gave it; alert 1
    /// first), the alerts without one last.
    /// </summary>
    public static int AlertOrder(in ScreenLocSpec spec) => ScreenLoc.AlertSlot(spec) is int slot and > 0 ? slot : int.MaxValue;

    /// <summary>
    /// Whether the alert chips stand above the doll at this screen and scale: when five chips at full size (<see cref="UiTokens.AlertChip"/>,
    /// <see cref="UiTokens.AlertChipGap"/> apart, <see cref="UiTokens.AlertStackGap"/> over the doll) fit between the doll's top and the version
    /// tag and the ping and FPS chip (<see cref="UiTokens.CardTopRoom"/>); else they stand left of the vitals. It never depends on how
    /// many alerts show, so no chip moves to the other place when one comes or goes.
    /// </summary>
    public static bool AlertsAbove(in HudMetrics metrics, in LiveHudLayout layout)
    {
        float u = UiTokens.AlertsUnit(metrics), side = MathF.Round(UiTokens.AlertChip * u), gap = MathF.Round(UiTokens.AlertChipGap * u);
        return layout.Stack.Top - MathF.Round(UiTokens.AlertStackGap * u) - (MaxAlerts * side + (MaxAlerts - 1) * gap) >= MathF.Ceiling(UiTokens.TopRoom(metrics));
    }

    // tg shows five alerts at most (alert.dm get_ui_alert_placement)
    private const int MaxAlerts = 5;

    /// <summary>The chips of one column (tg's five alerts): the least room the Tab inventory keeps for them.</summary>
    public const int ChipColumn = MaxAlerts;

    /// <summary>
    /// The chips of <paramref name="count"/> alerts, square, in tg's order from top to bottom (alert 1 at the top), by the vitals
    /// (<paramref name="layout"/>). Above the doll (<see cref="AlertsAbove"/>): one column at full size, centred on the full stack's <see cref="Axis"/> (right-aligned with the reduced doll), the lowest
    /// <see cref="UiTokens.AlertStackGap"/> over the doll's top, holding the first chips (as many as fit), and the chips after them (the status
    /// chips, say) in further columns to the left, each read top down and standing on the doll. Else left of the pictures: a column whose right edge
    /// is that gap left of the doll (the widest picture), its first chip level with the doll's top (or under the top room), running down beside
    /// them, above tg's bottom-right row and the hands' row, and above the widest prompt block where that stands under it; when five full-size
    /// chips do not fit there they are all made smaller, down to <see cref="UiTokens.AlertChipMinPixels"/> (or their full size when that is
    /// smaller), and when they still do not fit the column goes on in further columns to the left, top down again. The size and the places there
    /// are those of five chips whatever the count, so a chip never moves when another comes or goes. Empty without the vitals.
    /// </summary>
    public static List<HudRect> AlertStack(in HudMetrics metrics, int count, in LiveHudLayout layout)
    {
        var chips = new List<HudRect>(Math.Max(0, count));
        if (count <= 0 || layout.Doll.Width <= 0f)
            return chips;
        float u = UiTokens.AlertsUnit(metrics), stackGap = MathF.Round(UiTokens.AlertStackGap * u), top0 = MathF.Ceiling(UiTokens.TopRoom(metrics));
        float full = MathF.Round(UiTokens.AlertChip * u), fullGap = MathF.Round(UiTokens.AlertChipGap * u);
        HudRect stack = layout.Stack;
        if (AlertsAbove(metrics, layout))
        {
            float bottom = stack.Top - stackGap;
            // the first chips in the column at the edge, as many as fit (five at least); the chips after them go on in the next column to the left
            int above = Math.Max(MaxAlerts, (int)MathF.Floor((bottom - top0 + fullGap) / (full + fullGap)));
            for (int i = 0; i < count; i++)
            {
                int column = i / above, row = i % above, inColumn = Math.Min(above, count - column * above);
                float columnTop = bottom - inColumn * full - (inColumn - 1) * fullGap; // each column stands on the doll
                // slice E: the first column centred on the full stack's axis (at a whole pixel); with the reduced doll right-aligned with it
                float first = layout.Vitals ? MathF.Round(Axis(layout) - full / 2f) : stack.Right - full;
                chips.Add(new HudRect(first - column * (full + fullGap), columnTop + row * (full + fullGap), full, full));
            }
            return chips;
        }
        float top = Math.Max(stack.Top, top0);
        float right = stack.Left - stackGap; // the doll is the widest picture
        float handsRow = metrics.Height - (UiTokens.HotbarMargin + UiTokens.HandActive) * UiTokens.BarUnit(metrics); // the hands' row at its full size: it is only ever smaller
        // above the bottom-right group (its Tab row stands over its first row and the hands' row, left of the vitals); with the reduced arrangement
        // above tg's rows of buttons at their places as before
        float buttons = layout.Vitals
            ? Math.Min(CornerSquare(LiveHudRole.ZoneSelector, metrics, layout).Value.Top, CornerTop(metrics)) // the Tab row, or the group where the row stands in it
            : ScreenLoc.Place(BottomRow, metrics, 32, 32, 0, 0, out _).Top;
        float floor = Math.Min(buttons, handsRow) - stackGap;
        HudRect sleep = ScreenLoc.Place(SleepLoc, metrics, 32, 32, 0, 0, out _);
        if (!layout.Vitals && sleep.Left < right) // tg's sleep button at its place, higher than that row, reaches under the column where tg's tiles are wide (a 4K screen at a large scale)
            floor = Math.Min(floor, sleep.Top - stackGap);
        // the widest prompt block beside the crosshair, which ends before the column: where there is no room for it right of the crosshair it
        // stands left of it, under the column on a narrow screen at a large scale, and the column then ends above it
        HudRect prompt = KeyChips.PromptBlock(metrics, metrics.PromptLines, UiTokens.PromptMaxWidth * UiTokens.TipUnit(metrics), metrics.Width / 2f, metrics.Height / 2f,
            KeyChips.SightReach(false, 0f, 70f, metrics.Height, 1f), right - full - UiTokens.DollPanelGap * u);
        if (prompt.Right > right - full && prompt.Left < right)
            floor = Math.Min(floor, prompt.Top - stackGap);
        float room = floor - top;
        float side = MathF.Floor(Math.Min(full, room / (MaxAlerts + (MaxAlerts - 1) * UiTokens.AlertChipGap / UiTokens.AlertChip)));
        float least = Math.Min(full, UiTokens.AlertChipMinPixels);
        int rows = MaxAlerts;
        if (side < least)
        {
            side = least;
            float smallGap = MathF.Round(UiTokens.AlertChipGap * side / UiTokens.AlertChip);
            rows = Math.Max(1, (int)MathF.Floor((room + smallGap) / (side + smallGap)));
        }
        float gap = side == full ? fullGap : MathF.Round(UiTokens.AlertChipGap * side / UiTokens.AlertChip);
        // never past the screen's left edge (a portrait screen at a large scale): smaller still while the columns of the most chips would reach it
        int Columns() => (Math.Max(count, MaxChips) + rows - 1) / rows;
        while (side > 1f && right - Columns() * (side + gap) + gap < 0f)
        {
            side--;
            gap = MathF.Round(UiTokens.AlertChipGap * side / UiTokens.AlertChip);
            rows = Math.Max(1, (int)MathF.Floor((room + gap) / (side + gap)));
        }
        for (int i = 0; i < count; i++)
        {
            int column = i / rows, row = i % rows;
            chips.Add(new HudRect(right - (column + 1) * side - column * gap, top + row * (side + gap), side, side));
        }
        return chips;
    }

    /// <summary>Where what stands left of the alert chips (the prompts, the zone labels) ends, a gap before the leftmost chip; infinity without chips.</summary>
    public static float LeftOfAlerts(List<HudRect> chips, in HudMetrics metrics)
    {
        float left = float.PositiveInfinity;
        foreach (HudRect chip in chips)
            left = Math.Min(left, chip.Left - UiTokens.DollPanelGap * UiTokens.Unit(metrics));
        return left;
    }

    /// <summary>The square inside an alert chip that the alert's 32 x 32 icon square fills (<see cref="ScreenLoc.FitIcon"/>).</summary>
    public static HudRect AlertPicture(HudRect chip)
    {
        float inset = MathF.Round(UiTokens.AlertChipInset * chip.Width / UiTokens.AlertChip);
        return new HudRect(chip.Left + inset, chip.Top + inset, Math.Max(1f, chip.Width - 2 * inset), Math.Max(1f, chip.Height - 2 * inset));
    }

    /// <summary>
    /// Section 11: how a chip shows the visible art <paramref name="art"/> (tg pixels, its left
    /// and top from the top left corner of tg's 32 x 32 icon square): scaled uniformly, by any factor, so that its larger side fills the chip
    /// less <see cref="UiTokens.AlertChipArtMargin"/> on each side exactly, and centred in the chip both ways. <c>Picture</c> is where the art
    /// lands on the screen: at whole pixels, its smaller side rounded (the aspect kept within a pixel), always inside the chip.
    /// </summary>
    public static (float Scale, HudRect Picture) ChipArt(HudRect chip, HudRect art)
    {
        float margin = MathF.Round(UiTokens.AlertChipArtMargin * chip.Width / UiTokens.AlertChip), room = Math.Max(1f, chip.Width - 2 * margin);
        float scale = room / Math.Max(art.Width, art.Height);
        float width = Math.Max(1f, MathF.Round(art.Width * scale)), height = Math.Max(1f, MathF.Round(art.Height * scale));
        return (scale, new HudRect(chip.Left + MathF.Floor((chip.Width - width) / 2f), chip.Top + MathF.Floor((chip.Height - height) / 2f), width, height));
    }

    /// <summary>
    /// Where a chip's composed picture (<paramref name="pixelWidth"/> x <paramref name="pixelHeight"/> tg pixels, tg's icon square's lower left
    /// corner at (<paramref name="originX"/>, <paramref name="originY"/>), as for <see cref="ScreenLoc.FitIcon"/>) is drawn so that its visible
    /// art <paramref name="art"/> lands exactly on <see cref="ChipArt"/>'s picture; without art (nothing opaque, or the icon could not be read)
    /// tg's whole square fitted in the chip as before (<see cref="AlertPicture"/>).
    /// </summary>
    public static HudRect ChipPicture(HudRect chip, HudRect? art, int pixelWidth, int pixelHeight, int originX, int originY)
    {
        if (art is not HudRect a || a.Width <= 0f || a.Height <= 0f)
            return ScreenLoc.FitIcon(AlertPicture(chip), pixelWidth, pixelHeight, originX, originY);
        HudRect picture = ChipArt(chip, a).Picture;
        float kx = picture.Width / a.Width, ky = picture.Height / a.Height;
        float artX = a.Left + originX, artY = a.Top + (pixelHeight - originY - HudMetrics.IconPixels); // the art's corner in the composed picture
        return new HudRect(picture.Left - artX * kx, picture.Top - artY * ky, pixelWidth * kx, pixelHeight * ky);
    }

    /// <summary>How far tg's outline filters on <paramref name="look"/> reach out of its art (the starving hunger bar's pulsing outline), 0 without one.</summary>
    public static float OutlineReach(AppearanceEntry look)
    {
        float reach = 0f;
        if (look?.Filters != null)
            foreach (FilterEntry f in look.Filters)
                if (f.Kind == FilterKind.Outline)
                    reach = Math.Max(reach, f.Size);
        return reach;
    }

    /// <summary>
    /// The visible art of the screen appearance <paramref name="appearance"/> as the HUD composes it (facing south, its own pixel offset kept):
    /// the smallest rectangle holding every pixel with alpha above zero over every picture of its animation, its icon state's frames with its
    /// overlays' and underlays', in tg pixels from the top left corner of its 32 x 32 icon square (<see cref="ChipArt"/>). The entry is composed
    /// opaque (a hunger bar fading in counts whole), and tg's outline filters on it at their full strength (the starving hunger bar's outline
    /// pulses from alpha 0 to 200: counted at its full reach, so the picture does not move as it pulses). Null when nothing is drawn or nothing
    /// could be composed. False while an icon is still loading: nothing is known yet, ask again on a later frame.
    /// </summary>
    public static bool TryChipArtBounds(AppearanceCompositor compositor, IAppearanceSource tables, TableRef appearance, out HudRect? art)
    {
        art = null;
        int misses = compositor.Library.PendingMisses;
        Dictionary<AppearanceEntry, IReadOnlyList<FilterEntry>> outlines = null;
        if (tables.TryGetAppearance(appearance, out AppearanceEntry root) && OutlineReach(root) > 0f)
        {
            var full = root.Filters.ConvertAll(f =>
            {
                if (f.Kind != FilterKind.Outline)
                    return f;
                FilterEntry strong = f.Copy();
                strong.Alpha = 255f;
                return strong;
            });
            outlines = new Dictionary<AppearanceEntry, IReadOnlyList<FilterEntry>>(ReferenceEqualityComparer.Instance) { [root] = full };
        }
        AnimationTimeline timeline = AnimationTimeline.Of(compositor.AnimatedStates(tables, appearance, ByondDir.South, rootOffset: true), once: false);
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        for (int i = 0; i < (timeline?.Count ?? 1); i++)
        {
            if (!compositor.TryCompose(tables, appearance, ByondDir.South, timeline?.SampleAt(i) ?? 0, out ComposedRaster picture, rootOffset: true, rootOpaque: true, outlines))
                continue;
            Raster image = picture.Image;
            int squareTop = image.Height - picture.OriginY - AppearanceCompositor.DefaultIconSize;
            for (int y = 0; y < image.Height; y++)
            {
                for (int x = 0; x < image.Width; x++)
                {
                    if (image.Pixels[(y * image.Width + x) * 4 + 3] == 0)
                        continue;
                    left = Math.Min(left, x - picture.OriginX);
                    right = Math.Max(right, x - picture.OriginX);
                    top = Math.Min(top, y - squareTop);
                    bottom = Math.Max(bottom, y - squareTop);
                }
            }
        }
        if (compositor.Library.PendingMisses != misses)
            return false;
        if (left <= right)
            art = new HudRect(left, top, right - left + 1, bottom - top + 1);
        return true;
    }

    /// <summary>
    /// The look a screen entry drawn in the role <paramref name="placed"/> (<see cref="Placed"/>) shows of its animate() chain: in a chip
    /// (<see cref="LiveHudRole.Alert"/>: tg's alerts and the status indicators on the human HUD) without moving, so its picture always stays in
    /// <see cref="AlertPicture"/> (tg throws a new alert in 32 pixels to the right, alert.dm:65-66, which would draw it over the doll beside the
    /// empty chip); nothing replaces that slide. Slice E: the hunger bar's chip (<paramref name="role"/>
    /// <see cref="LiveHudRole.Hunger"/>) is drawn at full opacity, not with tg's fade (screen_objects.dm:1237-1247, a second): the chip comes and
    /// goes with the fade's target, which is the entry's own alpha (animate() sets it at once, as BYOND does; <see cref="ChipShown"/>). At tg's
    /// places the look is tg's.
    /// </summary>
    public static HudLook ChipLook(LiveHudRole placed, in HudLook look, LiveHudRole role = LiveHudRole.Alert) => placed != LiveHudRole.Alert ? look
        : role == LiveHudRole.Hunger ? look with { MoveX = 0f, MoveY = 0f, Alpha = 1f } : look with { MoveX = 0f, MoveY = 0f };

    /// <summary>What the HUD pick gets for the alert <paramref name="id"/> drawn in <paramref name="chip"/>: the whole chip, with no picture, so a click anywhere on it is tg's alert.</summary>
    public static HudDrawn AlertDrawn(long id, HudRect chip) => new(id, chip, null, 0, 0);
}

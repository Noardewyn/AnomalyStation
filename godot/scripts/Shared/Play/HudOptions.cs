using System.Linq;
using System.Text;

namespace Anomaly.Client.Shared;

/// <summary>
/// How the two hand boxes are sized on the hands' row (<see cref="LiveHud.Hands"/>), which stand side by side in its middle with the bottom slots round
/// them either way (ui-overhaul.md section 10). The file's words (<c>hud.hands=split</c>, <c>together</c>) are kept from when they placed the boxes.
/// </summary>
public enum HandsArrangement : byte
{
    /// <summary>The other hand's box upstream's size, clearly smaller than the active one.</summary>
    Split,

    /// <summary>DEVIATION(DV780): the other hand's box only a little smaller (<see cref="LiveHud.TogetherEmphasis"/>), the swap cap at its bottom corner.</summary>
    Together,
}

/// <summary>Where a container the player opens shows its cells.</summary>
public enum ContainerView : byte
{
    /// <summary>In the inventory overlay's storage column (upstream's).</summary>
    Inventory,

    /// <summary>DEVIATION(DV809): in a compact panel over the hands' row, the world still in view (<see cref="CompactContainer"/>).</summary>
    Compact,
}

/// <summary>Which layout the HUD's widgets are placed by.</summary>
public enum HudLayoutKind : byte
{
    /// <summary>Upstream's: every widget at its own place over the view.</summary>
    Upstream,

    /// <summary>DEVIATION(DV782): one bar beside the view holds the widgets (<see cref="HudFrame"/>).</summary>
    Docked,
}

/// <summary>DV782: the screen edge the docked bar stands at.</summary>
public enum DockSide : byte
{
    Left,
    Right,
}

/// <summary>DEVIATION(DV788): tg's buttons that a key does on the human HUD, which the docked bar can show in a row under the chat.</summary>
public enum TgKeyButton : byte
{
    Pull,
    Resist,
    Rest,
    Throw,
    Run,
    FloorChanger,
    Drop,
    Swap,
}

/// <summary>DEVIATION(DV790): the docked Status row's size: a third, two thirds or all of upstream's scale for the vitals.</summary>
public enum VitalsSize : byte
{
    Compact,
    Normal,
    Large,
}

/// <summary>DEVIATION(DV794): where a strip of another mob shows on the human HUD.</summary>
public enum StripMenuView : byte
{
    /// <summary>Upstream's strip view in the Tab inventory (tg's window withheld).</summary>
    Inventory,

    /// <summary>tg's own strip menu window.</summary>
    Tg,
}

/// <summary>DEVIATION(DV786): where the docked layout centres the 3D view.</summary>
public enum ViewCentring : byte
{
    /// <summary>In the free space beside the bar: the view is everything the bar leaves (the default).</summary>
    Free,

    /// <summary>Screen middle: the view everything beside the bar as well, its middle (the crosshair, the camera's forward) the screen's.</summary>
    Screen,
}

/// <summary>
/// The HUD's own options, in the options file as <c>hud.NAME=VALUE</c> lines (<see cref="PlayOptions"/>). Every default draws the HUD as it is
/// without them and writes no line, so a file that never set one saves as before; each is read every frame, so a change shows at once.
/// </summary>
public sealed class HudOptions
{
    /// <summary>DV780: where the hands sit with the belt hotbar. Existing saves also supply the slot-key emphasis until it is set separately.</summary>
    public HandsArrangement Hands { get; set; } = HandsArrangement.Split;

    public HandsArrangement? SlotHandSize { get; set; }

    public HandsArrangement HandBoxSize(bool beltHotbar) => beltHotbar ? Hands : SlotHandSize ?? Hands;

    public void SetBeltHandPlacement(HandsArrangement placement)
    {
        if (Hands == placement)
            return;
        SlotHandSize ??= Hands;
        Hands = placement;
    }

    /// <summary>DV780: tg's worn backpack, belt and suit storage slots at the hands' row's ends (<c>hud.storage_slots</c>), off by default; with the belt hotbar only (the slot keys' bar has them).</summary>
    public bool StorageSlots { get; set; }

    /// <summary>DV789: tg's inventory button at the bottom left, opening the worn clothing slots above it (<c>hud.worn_tab</c>), off by default.</summary>
    public bool WornTab { get; set; }

    /// <summary>DV789: the worn tab's block is open (<c>hud.worn_open</c>, saved only while <see cref="WornTab"/> is on), kept across rounds.</summary>
    public bool WornOpen { get; set; }

    /// <summary>DV795: the top-left action row shows all nine slots, the empty ones too (<c>hud.action_row=all</c>); off, only the slots holding an action.</summary>
    public bool ActionRow { get; set; }

    /// <summary>DV809: where an opened container shows (<c>hud.containers</c>), in the inventory by default.</summary>
    public ContainerView Containers { get; set; } = ContainerView.Inventory;

    /// <summary>The layout a new options file starts with: the original HUD.</summary>
    public const HudLayoutKind DefaultLayout = HudLayoutKind.Upstream;

    public HudLayoutKind Layout { get; set; } = DefaultLayout;

    /// <summary>The docked bar's width the player dragged it to, screen pixels; 0 for the width rule's (<see cref="HudFrame.Docked"/>).</summary>
    public int PanelWidth { get; set; }

    // Heights are percentages of the window. Zero keeps automatic sizing.
    public int MapHeightPercent { get; set; }
    public int StatusHeightPercent { get; set; }
    public int ChatHeightPercent { get; set; }
    public bool PanesLocked { get; set; }

    /// <summary>Set Map's height while preserving Automatic and, for a manual split, updating Chat's complementary share.</summary>
    public void ResizeMap(in HudMetrics metrics, int percent, float? mapAndChat)
    {
        if (percent == 0 || ChatHeightPercent == 0 || mapAndChat == null)
            MapHeightPercent = percent;
        else
            (MapHeightPercent, ChatHeightPercent) = HudFrame.ResizeMapSplit(metrics, mapAndChat.Value, metrics.Height * percent / 100f);
    }

    /// <summary>DV782: the screen edge the docked bar stands at; everything mirrors on the left.</summary>
    public DockSide BarSide { get; set; } = DockSide.Right;

    /// <summary>DV786: where the docked layout centres the 3D view: in the free space beside the bar by default (no strip).</summary>
    public ViewCentring ViewCentre { get; set; } = ViewCentring.Free;

    /// <summary>DV790: the docked Status row's size (<c>hud.vitals_size</c>).</summary>
    public VitalsSize VitalsSize { get; set; } = VitalsSize.Normal;

    /// <summary>
    /// DV791: the bottom row's belt cells (<c>hud.belt_cells</c>): null for the default, shown in both layouts. With the belt hotbar they are its seven
    /// belt cells, with the slot keys the bar's six slot cells; hidden, the docked row keeps the hands only.
    /// </summary>
    public bool? BeltCells { get; set; }

    /// <summary>DV794: where a strip shows (<c>hud.strip_menu</c>): null for the layout's default, <see cref="DockedStripMenu"/> docked and upstream's otherwise.</summary>
    public StripMenuView? StripMenu { get; set; }

    /// <summary>DV794: the docked layout's default strip menu: tg's own window.</summary>
    public const StripMenuView DockedStripMenu = StripMenuView.Tg;

    /// <summary>DV794: where a strip shows now.</summary>
    public StripMenuView StripMenuShown => StripMenu ?? (Layout == HudLayoutKind.Docked ? DockedStripMenu : StripMenuView.Inventory);

    /// <summary>DV791: whether the bottom row shows the belt cells now.</summary>
    public bool BeltCellsShown => Layout != HudLayoutKind.Docked || (BeltCells ?? true);

    /// <summary>DV782: the docked bar's chat text, pixels at 1080 lines and 125 % (scaling with the screen's height and the HUD scale), <see cref="MinChatText"/> to <see cref="MaxChatText"/>.</summary>
    public int ChatText { get; set; } = DefaultChatText;

    public const int DefaultChatText = 16, MinChatText = 12, MaxChatText = 24;

    /// <summary>The dock starts with the original 180 px chat floor and allows a wider minimum for larger Docked text.</summary>
    public float DockedChatMinimumWidth => ChatPlace.MinWidth / 2f * Math.Max(1f, (float)ChatText / DefaultChatText);

    /// <summary>
    /// DV782: the chat window's scale in the docked bar, so its log's text (<paramref name="logFont"/> pixels unscaled) is drawn at <see cref="ChatText"/>
    /// on a 1080-line screen at 125 % and keeps that share at another height and HUD scale (the tabs and the entry line with it).
    /// </summary>
    public float DockedChatScale(float logFont, float screenHeight, float hudScale) => ChatText / logFont * screenHeight / 1080f * hudScale / 1.25f;

    /// <summary>Whether the selected layout shows tg's inventory button.</summary>
    public bool WornTabShown => Layout == HudLayoutKind.Docked ? DockWornTab : WornTab;

    /// <summary>DV788, DV790: the docked Status row shows tg's key buttons (<c>hud.key_buttons</c>), on by default; the upstream layout never does.</summary>
    public bool KeyButtons { get; set; } = true;

    /// <summary>DV788: the key buttons left out of the row (<c>hud.key_buttons.hide=drop,swap</c>).</summary>
    public HashSet<TgKeyButton> KeyButtonsHidden { get; } = new();

    private static string KeyName(TgKeyButton button) => button == TgKeyButton.FloorChanger ? "floor" : button.ToString().ToLowerInvariant();

    private readonly HudArrangement _free = new(), _screen = new();

    /// <summary>DV787: each centring mode's own arrangement of the docked modules.</summary>
    public HudArrangement ArrangementFor(ViewCentring centring) => centring == ViewCentring.Screen ? _screen : _free;

    /// <summary>DV787: the current centring mode's arrangement.</summary>
    public HudArrangement Arrangement => ArrangementFor(ViewCentre);

    private static string ModeName(ViewCentring centring) => centring == ViewCentring.Screen ? "screen" : "free";

    /// <summary>The condensed docked row keeps the hands together while its belt cells are hidden.</summary>
    public HandsArrangement HandsShown => Layout == HudLayoutKind.Docked ? (BeltCellsShown ? DockHands : HandsArrangement.Together) : Hands;

    public HandsArrangement DockHands { get; set; } = HandsArrangement.Together;
    public bool DockStorageSlots { get; set; } = true;
    public bool DockWornTab { get; set; } = true;

    /// <summary>DV809: where an opened container shows in the docked layout (<c>hud.dock_containers</c>): the compact panel by default.</summary>
    public ContainerView DockContainers { get; set; } = ContainerView.Compact;

    /// <summary>Where an opened container shows: the layout's own option (<see cref="Containers"/> upstream, <see cref="DockContainers"/> docked).</summary>
    public ContainerView ContainersShown => Layout == HudLayoutKind.Docked ? DockContainers : Containers;

    public void AppendTo(StringBuilder sb)
    {
        if (DockHands == HandsArrangement.Split)
            sb.Append("hud.dock_hands=split\n");
        if (!DockStorageSlots)
            sb.Append("hud.dock_storage_slots=off\n");
        if (!DockWornTab)
            sb.Append("hud.dock_worn_tab=off\n");
        if (DockContainers == ContainerView.Inventory)
            sb.Append("hud.dock_containers=inventory\n");
        if (SlotHandSize is HandsArrangement size)
            sb.Append(size == HandsArrangement.Together ? "hud.slot_hand_size=nearly_even\n" : "hud.slot_hand_size=active_larger\n");
        if (Hands == HandsArrangement.Together)
            sb.Append("hud.hands=together\n");
        if (StorageSlots)
            sb.Append("hud.storage_slots=on\n");
        if (WornTab)
            sb.Append("hud.worn_tab=on\n");
        if (WornTabShown && WornOpen) // the block's state means nothing without the tab, so the tab off writes no line
            sb.Append("hud.worn_open=on\n");
        if (ActionRow)
            sb.Append("hud.action_row=all\n");
        if (Containers == ContainerView.Compact)
            sb.Append("hud.containers=compact\n");
        if (Layout == HudLayoutKind.Docked)
            sb.Append("hud.layout=docked\n");
        if (PanelWidth != 0)
            sb.Append("hud.panel_width=").Append(PanelWidth.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
        foreach ((string key, int height) in new[] { ("map", MapHeightPercent), ("status", StatusHeightPercent), ("chat", ChatHeightPercent) })
            if (height > 0)
                sb.Append("hud.").Append(key).Append("_height=").Append(height.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
        if (PanesLocked)
            sb.Append("hud.panes_locked=on\n");
        if (BarSide == DockSide.Left)
            sb.Append("hud.bar_side=left\n");
        if (ViewCentre == ViewCentring.Screen)
            sb.Append("hud.view_centre=screen\n");
        if (ChatText != DefaultChatText)
            sb.Append("hud.chat_text=").Append(ChatText.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
        if (!KeyButtons)
            sb.Append("hud.key_buttons=off\n");
        if (KeyButtonsHidden.Count > 0)
            sb.Append("hud.key_buttons.hide=").Append(string.Join(",", KeyButtonsHidden.OrderBy(b => b).Select(KeyName))).Append('\n');
        if (VitalsSize != VitalsSize.Normal)
            sb.Append("hud.vitals_size=").Append(VitalsSize.ToString().ToLowerInvariant()).Append('\n');
        if (BeltCells is bool belt)
            sb.Append("hud.belt_cells=").Append(belt ? "shown" : "hidden").Append('\n');
        if (StripMenu is StripMenuView strip)
            sb.Append("hud.strip_menu=").Append(strip == StripMenuView.Tg ? "tg" : "inventory").Append('\n');
        foreach (ViewCentring centring in Enum.GetValues<ViewCentring>())
            ArrangementFor(centring).AppendTo(sb, ModeName(centring));
    }

    /// <summary>Sets one option by its name after <c>hud.</c>; false with the problem when the name or value is wrong.</summary>
    public bool TrySet(string name, string value, out string problem)
    {
        problem = null;
        if (name.StartsWith("dock_height.", StringComparison.Ordinal) || name.StartsWith("dock_float.", StringComparison.Ordinal))
            return true; // the retired public dock's lines, read and dropped
        // DV787: hud.dock.MODE and hud.float.MODE.MODULE
        foreach (ViewCentring centring in new[] { ViewCentring.Free, ViewCentring.Screen })
        {
            string mode = ModeName(centring);
            if (name == "dock." + mode)
                return ArrangementFor(centring).TrySet("dock", value, out problem);
            if (name.StartsWith("float." + mode + ".", StringComparison.Ordinal))
                return ArrangementFor(centring).TrySet("float." + name[(mode.Length + 7)..], value, out problem);
        }
        switch (name)
        {
            case "dock_hands" when value is "split" or "together":
                DockHands = value == "split" ? HandsArrangement.Split : HandsArrangement.Together;
                return true;
            case "dock_storage_slots" when value is "on" or "off":
                DockStorageSlots = value == "on";
                return true;
            case "dock_worn_tab" when value is "on" or "off":
                DockWornTab = value == "on";
                return true;
            case "dock_containers" when value is "inventory" or "compact":
                DockContainers = value == "compact" ? ContainerView.Compact : ContainerView.Inventory;
                return true;
            case "dock_containers":
                problem = "expected inventory or compact";
                return false;
            case "slot_hand_size" when value is "active_larger" or "nearly_even":
                SlotHandSize = value == "nearly_even" ? HandsArrangement.Together : HandsArrangement.Split;
                return true;
            case "slot_hand_size":
                problem = "expected active_larger or nearly_even";
                return false;
            case "hands" when value is "split" or "together":
                Hands = value == "together" ? HandsArrangement.Together : HandsArrangement.Split;
                return true;
            case "hands":
                problem = "expected split or together";
                return false;
            case "storage_slots" when value is "on" or "off":
                StorageSlots = value == "on";
                return true;
            case "storage_slots":
                problem = "expected on or off";
                return false;
            case "worn_tab" when value is "on" or "off":
                WornTab = value == "on";
                return true;
            case "worn_open" when value is "on" or "off" or "true" or "false":
                WornOpen = value is "on" or "true";
                return true;
            case "worn_tab" or "worn_open":
                problem = "expected on or off";
                return false;
            case "action_row" when value is "all" or "filled":
                ActionRow = value == "all";
                return true;
            case "action_row":
                problem = "expected all or filled";
                return false;
            case "containers" when value is "inventory" or "compact":
                Containers = value == "compact" ? ContainerView.Compact : ContainerView.Inventory;
                return true;
            case "containers":
                problem = "expected inventory or compact";
                return false;
            case "layout":
                if (value is "upstream" or "current" or "docked") // "current": the retired public dock's word for upstream's
                {
                    Layout = value == "docked" ? HudLayoutKind.Docked : HudLayoutKind.Upstream;
                    return true;
                }
                problem = "expected upstream or docked";
                return false;
            case "panel_width":
                if (int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int width) && width <= 20000)
                {
                    PanelWidth = width;
                    return true;
                }
                problem = "expected pixels, 0 for the least";
                return false;
            case "bar_side":
                if (value is "left" or "right")
                {
                    BarSide = value == "left" ? DockSide.Left : DockSide.Right;
                    return true;
                }
                problem = "expected left or right";
                return false;
            case "map_height" or "status_height" or "chat_height":
                if (int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int height) && height <= 100)
                {
                    if (name == "map_height")
                        MapHeightPercent = height;
                    else if (name == "status_height")
                        StatusHeightPercent = height;
                    else
                        ChatHeightPercent = height;
                    return true;
                }
                problem = "expected a percentage from 0 to 100";
                return false;
            case "panes_locked":
                if (value is "on" or "off")
                {
                    PanesLocked = value == "on";
                    return true;
                }
                problem = "expected on or off";
                return false;
            case "view_centre":
                // "screen" was Whole screen (a strip opposite the bar) and loads as Screen middle: both keep the crosshair on the screen's middle
                if (value is "free" or "screen")
                {
                    ViewCentre = value == "screen" ? ViewCentring.Screen : ViewCentring.Free;
                    return true;
                }
                problem = "expected free or screen";
                return false;
            case "worn_side" or "status_side" or "ability_shape": // the two-bar layout's and the strip's lines: read and dropped, so an older options file loads clean
                return true;
            case "dock_width" or "dock_order" or "dock_locked" or "dock_vitals" or "pane_tab": // the retired public dock's lines, and the tab choice (Info has no tab): the same
                return true;
            case "vitals_size":
                if (value is "compact" or "normal" or "large")
                {
                    VitalsSize = Enum.Parse<VitalsSize>(value, ignoreCase: true);
                    return true;
                }
                problem = "expected compact, normal or large";
                return false;

            case "belt_cells":
                if (value is "shown" or "hidden")
                {
                    BeltCells = value == "shown";
                    return true;
                }
                problem = "expected shown or hidden";
                return false;
            case "strip_menu":
                if (value is "inventory" or "tg")
                {
                    StripMenu = value == "tg" ? StripMenuView.Tg : StripMenuView.Inventory;
                    return true;
                }
                problem = "expected inventory or tg";
                return false;
            case "chat_text":
                if (int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int text) && text is >= MinChatText and <= MaxChatText)
                {
                    ChatText = text;
                    return true;
                }
                problem = $"expected pixels from {MinChatText} to {MaxChatText}";
                return false;
            case "key_buttons":
                if (value is "on" or "off")
                {
                    KeyButtons = value == "on";
                    return true;
                }
                problem = "expected on or off";
                return false;
            case "key_buttons.hide":
                var hidden = new List<TgKeyButton>();
                foreach (string part in value.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!Enum.GetValues<TgKeyButton>().Any(b => KeyName(b) == part))
                    {
                        problem = "expected a list of pull, resist, rest, throw, run, floor, drop, swap";
                        return false;
                    }
                    hidden.Add(Enum.GetValues<TgKeyButton>().First(b => KeyName(b) == part));
                }
                KeyButtonsHidden.Clear();
                KeyButtonsHidden.UnionWith(hidden);
                return true;
            default:
                problem = "unknown HUD option";
                return false;
        }
    }
}

using System.Linq;
using System.Globalization;
using System.Text;
using Anomaly.Client.Shared.World;

namespace Anomaly.Client.Shared;

// Owner: M2 P8 (client play). Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>What a key or a mouse button can be bound to (D53, D70: every key is remappable).</summary>
/// <summary>D308: tg's sound_tts_radio choices.</summary>
public enum RadioSpeech : byte
{
    All,
    Departmental,
    Off,
}

public enum PlayAction : ushort // D430: tg's keybinding datums are actions past the named ones (TgKeybindings.FirstAction)
{
    MoveForward,
    MoveBack,
    MoveLeft,
    MoveRight,

    /// <summary>tg's <c>/datum/keybinding/living/rest</c> (<c>U</c> in tg): lie down, or get up [C, SS14's ToggleKnockdown].</summary>
    Rest,

    /// <summary>
    /// tg's <c>toggle_move_intent_alternative</c>: press to switch between walking and running [Shift, ui-overhaul.md section 3; C before]. On Shift
    /// alone it acts when Shift is let go with nothing else pressed meanwhile (<see cref="ModifierTap"/>), so Shift+left click and the Shift pairs
    /// do not switch it.
    /// </summary>
    ToggleMoveIntent,

    /// <summary>tg's <c>/datum/keybinding/living/toggle_combat_mode</c> (<c>F</c>).</summary>
    ToggleCombatMode,

    /// <summary>M4a (D124; was <c>Help</c> in M2): tg's left click on whatever is under the crosshair (<c>ClickOn</c>: an empty hand's help on a mob, take, use, open).</summary>
    PrimaryClick,

    /// <summary>M4a (D124; was <c>Shove</c> in M2): tg's right click. A tap sends it (the shove on a mob with an empty hand, weld shut, open a bag); a hold opens the radial.</summary>
    SecondaryClick,

    /// <summary>Opens and closes the dev console (D73).</summary>
    Console,

    /// <summary>Opens and closes the options panel (D70).</summary>
    Options,

    /// <summary>M4b slice 3 (the owner, 2026-10-13): opens and closes the ImGui dev menu (the gas overlay, view switches) [\, the | key; F8 before D137].</summary>
    DevMenu,

    /// <summary>F1: first person, free fly, orbit.</summary>
    CameraMode,

    /// <summary>F5: the first person and the third person's free look (the mob walks apart from the camera).</summary>
    ThirdPersonView,

    /// <summary>F2: the ceiling.</summary>
    Ceiling,

    /// <summary>F3: the names overlay.</summary>
    Names,

    /// <summary>F4: the FPS and the connection's numbers at the top right (D138; the debug HUD's numbers are the dev menu's Stats tab, D137).</summary>
    DebugHud,

    /// <summary>M3: the camera flashlight, a client-side dev toggle until the flashlight item (M4a).</summary>
    Flashlight,

    /// <summary>M4a (D124): tg's middle click, <c>MiddleClickOn</c>: swap hands.</summary>
    MiddleClick,

    /// <summary>M4a (D124): tg's <c>/datum/keybinding/mob/drop_item</c> [Q].</summary>
    DropItem,

    /// <summary>
    /// [Ctrl+Q, SS14's ThrowItemInHand; R before] D328: throws the held thing at once where the crosshair points (tg's hold throw mode for that one click). It
    /// was tg's <c>/datum/keybinding/living/toggle_throw_mode</c> (M4a, D124); the HUD's throw button and the held <see cref="HoldThrow"/> still turn
    /// throw mode on. The name stays, so saved key layouts keep their key.
    /// </summary>
    ThrowMode,

    /// <summary>M4a (D124): tg's <c>/datum/keybinding/mob/swap_hands</c> [X].</summary>
    SwapHand,

    /// <summary>M4a (D124): tg's <c>/datum/keybinding/mob/activate_inhand</c> [Z].</summary>
    ActivateInHand,

    /// <summary>M4a (D124): tg's <c>/datum/keybinding/human/quick_equip</c> [E].</summary>
    QuickEquip,

    /// <summary>M4a (D124): tg's <c>/datum/keybinding/living/hold_throw_mode</c> [unbound since DV422: Space is it for a mob that cannot change level].</summary>
    HoldThrow,

    /// <summary>M4a (D70, interaction.md 4.4): cursor mode, the mouse over the HUD and the windows [Tab].</summary>
    CursorMode,

    /// <summary>
    /// M4a: examine what is under the crosshair: tg's shift-click (<c>ShiftClickOn</c>, examinate) [Shift+left click,
    /// SS14's ExamineEntity; V before]. Bound to a mouse button, it is that button's press as a left click with Shift (GameScene.OnMouseButton).
    /// </summary>
    Examine,

    /// <summary>D137: the window fullscreen or windowed [F12; F11, SS14's ToggleFullscreen, for a while].</summary>
    Fullscreen,

    /// <summary>Pulling (protocol version 20): tg's <c>/datum/keybinding/mob/stop_pulling</c> [H, SS14's ReleasePulledObject, and Delete, as in tg].</summary>
    StopPulling,

    /// <summary>M8z (protocol version 37): tg's <c>/datum/keybinding/living/resist</c> [B].</summary>
    Resist,

    /// <summary>M9 (protocol version 38): tg's <c>/datum/keybinding/client/communication/say</c> [T]: the say window on Say.</summary>
    Say,

    /// <summary>M9: tg's <c>communication/radio</c> [;, SS14's FocusRadioWindow; Y before]: the say window on Radio.</summary>
    Radio,

    /// <summary>M9: tg's <c>communication/me</c> [Shift+', SS14's FocusEmote; M before]: the say window on Me.</summary>
    Me,

    /// <summary>M9: tg's <c>communication/ooc</c> [[, SS14's FocusOOCWindow; O before]: the say window on OOC.</summary>
    Ooc,

    /// <summary>M9: tg's <c>communication/pray</c> [P]: the say window on Pray.</summary>
    Pray,

    /// <summary>M9 slice B (protocol version 39, D256): the emote wheel [Y, SS14's OpenEmotesMenu; J before] (tg has no emote key).</summary>
    EmoteWheel,

    /// <summary>M9 slice C (D247): the big chat window [Shift+T].</summary>
    ChatWindow,

    /// <summary>
    /// ui-overhaul.md section 6, slice E: tg's crafting menu [G, SS14's OpenCraftingMenu]: the click of tg's crafting button, which the human HUD no
    /// longer draws (<see cref="LiveHud.ButtonEntry"/>). It took the place of M9 slice F's give key (<c>give_item</c>, read and ignored in an old file);
    /// "Offer item" is in the radial now.
    /// </summary>
    CraftingMenu,

    /// <summary>Slice E: tg's language menu [L, SS14's OpenLanguageMenu]: the click of tg's language button.</summary>
    LanguageMenu,

    /// <summary>Slice E: tg's navigate [M; SS14 has no such function]: the click of tg's navigate button.</summary>
    Navigate,

    /// <summary>Gaps C2 (protocol version 59): tg's <c>/datum/keybinding/living/view_pet_data</c> [J; Shift before, which is Walk now]: held, hovering a friendly pet opens its commands' radial.</summary>
    ViewPetCommands,

    /// <summary>D292 (the owner, 2026-10-29): closes every open window, the machines' and the storage [Shift+Esc] (tg has no such key).</summary>
    CloseWindows,

    /// <summary>The owner (2026-10-29): opens and closes the inventory panel [I] (it shows in cursor mode, so this is cursor mode too; tg has no such key).</summary>
    Inventory,

    /// <summary>
    /// ui-overhaul.md section 10 (DV693, protocol version 100's HotbarPress): the ten hotbar cells [1 to 9 and 0, the number row and the keypad]: 1 to 7
    /// the belt, 8 and 9 the pockets, 0 (Hotbar10) the ID slot. A press is sent to the server, which decides what it does (tg has no such keys). Live
    /// only with the belt hotbar's server (<see cref="KeyBindings.SlotKeysLive"/>); they share their keys with the slot keys.
    /// </summary>
    Hotbar1,
    Hotbar2,
    Hotbar3,
    Hotbar4,
    Hotbar5,
    Hotbar6,
    Hotbar7,
    Hotbar8,
    Hotbar9,
    Hotbar10,

    /// <summary>
    /// ui-overhaul.md section 10 (DV693): the bottom bar's slot keys, in tg's order left to right (__DEFINES/hud.dm ui_sstore1 to ui_storage2) [1 to 6,
    /// the number row and the keypad]: suit storage, the ID, the belt, the back, the left and the right pocket. A press is tg's click on that slot
    /// with the active hand; with an empty hand a slot that holds a storage is held for the scroll strip (<see cref="SlotKeys"/>) (tg has no such keys).
    /// Live only with the slot keys' server (<see cref="KeyBindings.SlotKeysLive"/>).
    /// </summary>
    SlotSuitStorage,
    SlotId,
    SlotBelt,
    SlotBack,
    SlotLeftPocket,
    SlotRightPocket,

    /// <summary>
    /// Shift and the number keys click the shown item action buttons at the top left, in reading order [Shift+1 to Shift+9; the plain number keys
    /// are the hotbar's or the bottom slots', ui-overhaul.md section 10] (tg has no such keys).
    /// </summary>
    ActionButton1,
    ActionButton2,
    ActionButton3,
    ActionButton4,
    ActionButton5,
    ActionButton6,
    ActionButton7,
    ActionButton8,
    ActionButton9,

    /// <summary>D307: hold to speak, release to type what was said into the chat input (speech to text; tg has no such key) [N].</summary>
    PushToTalk,

    /// <summary>D309 (the owner, 2026-11-03): push to talk while typing in the chat or the say window, a key that types nothing [Alt].</summary>
    PushToTalkTyping,

    /// <summary>
    /// D325, DV422 (the owner, 2026-11-13): tg's <c>/datum/keybinding/movement/zlevel_upwards</c> [Space]: <c>mob.up()</c> for a ghost, the AI, a
    /// flyer, a jetpack without gravity, one on a ladder; for any other mob the server takes it as tg's hold throw mode.
    /// </summary>
    MoveUpLevel,

    /// <summary>
    /// D325, DV422: tg's <c>zlevel_downwards</c> [Ctrl]: <c>mob.down()</c> for the same mobs. Ctrl alone acts when it is let go with nothing
    /// else pressed meanwhile (<see cref="ModifierTap"/>), so Ctrl+Q and Ctrl+left click do not also go down a level.
    /// </summary>
    MoveDownLevel,

    /// <summary>Hides or shows the whole interface (the console's <c>ui toggle</c>) [Shift+F4, SS14's HideUI; F6 before].</summary>
    HideInterface,

    /// <summary>
    /// tg's Ctrl-click on what the crosshair points at (pull, a stronger grab of the one pulled, a machine's Ctrl-click; with Shift tg's
    /// Ctrl-Shift-click) [Ctrl+left click, SS14's TryPullObject; H before, DV422]. Bound to a mouse button, it is that button's press as a left
    /// click with Ctrl (GameScene.OnMouseButton); bound to a key, with nothing there it is tg's stop_pulling.
    /// </summary>
    Pull,

    /// <summary>DV585 (protocol version 93): the deathmatch scoreboard, held [Caps Lock; K before section 15]: the kills and deaths of a deathmatch map's players.</summary>
    Scoreboard,

    /// <summary>
    /// ui-overhaul.md section 12, slice 4B-2: the quick transfer of the Tab inventory [Ctrl+left click]: on an item in a storage panel, a bar cell or a
    /// worn slot it goes to the active hand, on a held item into the backpack (an InventoryMove). It shares its default with <see cref="Pull"/>: it acts
    /// only on an item of the inventory under Tab, Pull everywhere else (<see cref="KeyBindings.SharesKeys"/>).
    /// </summary>
    QuickTransfer,

    /// <summary>
    /// ui-overhaul.md section 12, slice 4E (DV697, SS14's ActivateItemInWorld) [E]: tg's empty-hand click on the thing under the crosshair, also while
    /// an item is held (the server's Interact action; never on a mob in combat mode).
    /// </summary>
    WorldInteract,

    /// <summary>Slice 4E (SS14's AltActivateItemInWorld) [Alt+E]: tg's alt-click on the thing under the crosshair, the pointer's in cursor mode.</summary>
    AltInteract,

    /// <summary>Slice 4E (SS14's AltActivateItemInHand) [Alt+Z]: tg's alt-click on the item in the active hand.</summary>
    AltUseInHand,

    /// <summary>Slice 4E: tg's <c>/datum/keybinding/human/quick_equip_belt/quick_equip_bag</c> [Shift+B, SS14's SmartEquipBackpack].</summary>
    QuickEquipBag,

    /// <summary>Slice 4E: tg's <c>/datum/keybinding/human/quick_equip_belt</c> [Shift+E, SS14's SmartEquipBelt].</summary>
    QuickEquipBelt,

    /// <summary>Slice 4E: tg's <c>quick_equip_lpocket</c> [Shift+G, SS14's SmartEquipPocket1].</summary>
    QuickEquipLeftPocket,

    /// <summary>Slice 4E: tg's <c>quick_equip_rpocket</c> [Shift+H, SS14's SmartEquipPocket2].</summary>
    QuickEquipRightPocket,

    /// <summary>Slice 4E: tg's <c>quick_equip_suit_storage</c> [Shift+F, SS14's SmartEquipSuitStorage].</summary>
    QuickEquipSuitStorage,

    /// <summary>Slice 4E (SS14's OpenBackpack) [unbound; V before section 15]: the inventory, as its own key opens it, with the backpack's panel in view; closes it when open.</summary>
    OpenBackpack,

    /// <summary>Slice 4E (SS14's OpenBelt) [unbound; Shift+V before section 15]: the inventory with the belt's panel in view; closes it when open.</summary>
    OpenBelt,

    /// <summary>Slice 4E (SS14's FocusWhisperChatWindow) [Comma]: the chat input on Whisper, or the say window with tg's <c>#</c> typed.</summary>
    Whisper,

    /// <summary>
    /// Slice 4E (SS14's MovePulledObject) [Ctrl+right click]: tg's empty-hand click on the turf under the crosshair (<c>turf/attack_hand</c>,
    /// <c>Move_Pulled</c>), only with the active hand empty and the cursor captured.
    /// </summary>
    MovePulled,

    /// <summary>ui-overhaul.md section 15 (DV698, Space Station 14's OpenAbilitiesMenu) [K]: opens and closes the actions menu, which frees the cursor while open.</summary>
    ActionsMenu,

    /// <summary>
    /// DV722: points at what the crosshair is on, tg's Shift-middle-click (<c>ShiftMiddleClickOn</c>, pointed), as its own bindable key. Unbound by
    /// default, where Shift with the middle click still points; bound to the middle button it takes it from <see cref="MiddleClick"/> (swap hands
    /// keeps <see cref="SwapHand"/>); bound to Shift with the middle button (SS14's key, the SS14 faithful preset's) the plain middle click stays
    /// <see cref="MiddleClick"/>.
    /// </summary>
    Point, // DEVIATION(DV722): tg points with Shift+middle-click only

    PreviousAbilityPage,
    NextAbilityPage,

    /// <summary>tg's <c>/datum/keybinding/client/admin_help</c> [F1 in Classic TG and SS14 faithful; unbound by default]: the escape menu's "Create Admin Ticket", greyed out as it is there.</summary>
    AdminHelp,

    /// <summary>DV871 (SS14's OpenCharacterMenu) [U in SS14 faithful; unbound elsewhere]: the escape menu's "Character" entry.</summary>
    CharacterMenu,

    /// <summary>DV871 (SS14's ShowEscapeMenu) [F10 in SS14 faithful; unbound elsewhere, Esc always works]: opens and closes the escape menu, as Esc does.</summary>
    EscapeMenu,

    /// <summary>tg's skin button "Toggle Stat Panel" (its toggle_stat_panel verb, which docks the stat panel or takes it out) [F7].</summary>
    StatPanel,

    /// <summary>
    /// DEVIATION(DV918): the blob overmind's keys (tg has none): each presses one of the overmind's HUD buttons, as a click on it does
    /// (<see cref="LiveHud.ButtonEntry"/>) [1 to 6, Q, E, R, H]. Live only while the own mob is the overmind, where they come before the body's keys
    /// on the same key; for any other mob they do nothing (<see cref="KeyBindings.ActionOf"/>, <see cref="KeyBindings.SharesKeys"/>).
    /// </summary>
    BlobBlobbernaut,
    BlobResource,
    BlobFactory,
    BlobNode,
    BlobReadaptStrain,
    BlobRelocateCore,
    BlobJumpToCore,
    BlobJumpToNode,

    /// <summary>DV918: tg's Place Blob Core button, which is the jump-to-core button before the core is placed (<c>screen_objects/blob.dm:30</c>).</summary>
    BlobPlaceCore,

    /// <summary>DV918: the overmind's "Open Blob Information" action button (tg's <c>/datum/action/antag_info</c>): the blob's help window.</summary>
    BlobHelp,
}

/// <summary>DV720: a named key layout the player can load in Settings. Default is the port's own, SS14-style keys (<see cref="KeyBindings.Defaults"/>).</summary>
public enum ControlPreset : byte
{
    Default,

    /// <summary>tg's keys as the port had them before the SS14-style defaults (<see cref="KeyBindings.ClassicTg"/>).</summary>
    ClassicTg,

    /// <summary>DEVIATION(DV871): Space Station 14's (Wizden's) default keys for the actions the game has (<see cref="KeyBindings.Ss14"/>).</summary>
    Ss14,
}

/// <summary>The colourblind palettes of the health HUD (D70: the colours of medical parameters are never the only carrier).</summary>
/// <summary>M4c slice 7 (D70): how strong a zero-gravity camera effect is: off, at half strength, or full.</summary>
public enum ZeroGLevel : byte
{
    Off = 0,
    Reduced = 1,
    On = 2,
}

public enum ColorblindMode : byte
{
    /// <summary>No colourblind palette: the standard ramp, green to red (<see cref="HealthZones.StandardColor"/>).</summary>
    Off,

    /// <summary>For red-green deficiencies (deuteranopia, protanopia): blue to orange.</summary>
    RedGreen,

    /// <summary>For blue-yellow deficiencies (tritanopia): teal to magenta.</summary>
    BlueYellow,

    /// <summary>A grey ramp: only light and the hatching tell the levels apart.</summary>
    Mono,
}

/// <summary>
/// The key bindings (D53: a key layout scheme and mandatory remapping; D70: full key remapping). A binding is the name of
/// a Godot physical key (<c>W</c>, <c>Up</c>, <c>Shift</c>, <c>Quoteleft</c>: the names of <c>Godot.Key</c>) or of a mouse
/// button (<c>MouseLeft</c>, <c>MouseRight</c>, <c>MouseMiddle</c>); an action may have several. A key serves one action:
/// binding it elsewhere takes it away from the action that had it (<see cref="Bind"/> says which).
/// </summary>
public sealed class KeyBindings
{
    /// <summary>Every bindable action: the named <see cref="PlayAction"/> members, then tg's keybinding datums the client has no action of its own for (<see cref="TgKeybindings"/>).</summary>
    public static readonly PlayAction[] AllActions = Enum.GetValues<PlayAction>().Concat(TgKeybindings.Actions).ToArray();

    private readonly Dictionary<PlayAction, List<string>> _keys = new();

    public KeyBindings()
    {
        foreach (PlayAction action in KeyBindings.AllActions)
            _keys[action] = new List<string>();
    }

    /// <summary>
    /// The default layout (ui-overhaul.md section 3): Space Station 14's key where SS14 has the same function (Shift to switch walk and run, C to lie
    /// down, Ctrl+Q to throw, Shift and Ctrl with the left click to examine and pull), and tg's or the port's own keys for the rest.
    /// </summary>
    public static KeyBindings Defaults()
    {
        var b = new KeyBindings();
        b.Set(PlayAction.MoveForward, "W", "Up");
        b.Set(PlayAction.MoveBack, "S", "Down");
        b.Set(PlayAction.MoveLeft, "A", "Left");
        b.Set(PlayAction.MoveRight, "D", "Right");
        b.Set(PlayAction.Rest, "C");
        b.Set(PlayAction.ToggleMoveIntent, "Shift");
        b.Set(PlayAction.ToggleCombatMode, "F");
        b.Set(PlayAction.PrimaryClick, "MouseLeft");
        b.Set(PlayAction.SecondaryClick, "MouseRight");
        b.Set(PlayAction.MiddleClick, "MouseMiddle");
        b.Set(PlayAction.DropItem, "Q");
        b.Set(PlayAction.ThrowMode, "Ctrl_Q");
        b.Set(PlayAction.SwapHand, "X");
        b.Set(PlayAction.ActivateInHand, "Z");
        b.Set(PlayAction.QuickEquip, "R"); // slice 4E: E is world interact
        b.Set(PlayAction.WorldInteract, "E");
        b.Set(PlayAction.AltInteract, "Alt_E");
        b.Set(PlayAction.AltUseInHand, "Alt_Z");
        b.Set(PlayAction.QuickEquipBag, "Shift_B");
        b.Set(PlayAction.QuickEquipBelt, "Shift_E");
        b.Set(PlayAction.QuickEquipLeftPocket, "Shift_G");
        b.Set(PlayAction.QuickEquipRightPocket, "Shift_H");
        b.Set(PlayAction.QuickEquipSuitStorage, "Shift_F"); // section 15: the open-backpack and open-belt keys have no default (the inventory key, I)
        b.Set(PlayAction.Whisper, "Comma");
        b.Set(PlayAction.MovePulled, "Ctrl_MouseRight");
        b.Set(PlayAction.CursorMode, "Tab");
        b.Set(PlayAction.Examine, "Shift_MouseLeft");
        b.Set(PlayAction.StopPulling, "H", "Delete");
        b.Set(PlayAction.Pull, "Ctrl_MouseLeft");
        b.Set(PlayAction.Resist, "B");
        b.Set(PlayAction.Say, "T");
        b.Set(PlayAction.Radio, "Semicolon");
        b.Set(PlayAction.Me, "Shift_Apostrophe");
        b.Set(PlayAction.Ooc, "Bracketleft");
        b.Set(PlayAction.Pray, "P");
        b.Set(PlayAction.EmoteWheel, "Y");
        b.Set(PlayAction.ChatWindow, "Shift_T");
        b.Set(PlayAction.CraftingMenu, "G");
        b.Set(PlayAction.LanguageMenu, "L");
        b.Set(PlayAction.Navigate, "M");
        b.Set(PlayAction.ViewPetCommands, "J");
        b.Set(PlayAction.CloseWindows, "Shift_Escape");
        b.Set(PlayAction.Inventory, "I");
        b.Set(PlayAction.PushToTalk, "N");
        b.Set(PlayAction.PushToTalkTyping, "Alt");
        b.Set(PlayAction.MoveUpLevel, "Space");
        b.Set(PlayAction.MoveDownLevel, "Ctrl");
        for (int n = 1; n <= 10; n++)
            b.Set((PlayAction)((int)PlayAction.Hotbar1 + n - 1), "Key" + n % 10, "Kp" + n % 10); // section 10: the hotbar on 1 to 9 and 0
        for (int n = 1; n <= SlotKeys.Count; n++)
            b.Set(SlotKeys.ActionOf(n), "Key" + n, "Kp" + n); // section 10: the bottom slots on 1 to 6 (the hotbar's keys too: one mode is live)
        for (int n = 1; n <= 9; n++)
            b.Set((PlayAction)((int)PlayAction.ActionButton1 + n - 1), "Shift_Key" + n); // section 10: tg's action buttons on Shift+1 to Shift+9
        b.Set(PlayAction.Console, "Quoteleft");
        b.Set(PlayAction.Options, "F10");
        b.Set(PlayAction.DevMenu, "Backslash");
        b.Set(PlayAction.CameraMode, "F1");
        b.Set(PlayAction.ThirdPersonView, "F5");
        b.Set(PlayAction.Ceiling, "F2");
        b.Set(PlayAction.Names, "F4");
        b.Set(PlayAction.DebugHud, "F3");
        b.Set(PlayAction.HideInterface, "Shift_F4");
        b.Set(PlayAction.Flashlight, "U"); // slice E: L is the language menu
        b.Set(PlayAction.Scoreboard, "Capslock"); // section 15: K is the actions menu
        b.Set(PlayAction.ActionsMenu, "K");
        b.Set(PlayAction.Fullscreen, "F12");
        b.Set(PlayAction.StatPanel, "F7");
        b.Set(PlayAction.QuickTransfer, "Ctrl_MouseLeft"); // slice 4B-2: on an inventory item under Tab; Pull keeps the same press elsewhere
        // DEVIATION(DV918): the overmind's keys, on the body's keys it has no use for (SharesKeys); 1 to 6 go along the HUD's bottom row from
        // the left (tg's screen_locs CENTER-3 to CENTER+2; the factory is on the left hand's box, CENTER-1 under DV212, the node on the right's)
        b.Set(PlayAction.BlobBlobbernaut, "Key1");
        b.Set(PlayAction.BlobResource, "Key2");
        b.Set(PlayAction.BlobFactory, "Key3");
        b.Set(PlayAction.BlobNode, "Key4");
        b.Set(PlayAction.BlobReadaptStrain, "Key5");
        b.Set(PlayAction.BlobRelocateCore, "Key6");
        b.Set(PlayAction.BlobJumpToCore, "Q");
        b.Set(PlayAction.BlobJumpToNode, "E");
        b.Set(PlayAction.BlobPlaceCore, "R");
        b.Set(PlayAction.BlobHelp, "H");
        return b;
    }

    /// <summary>The layout a control preset loads.</summary>
    public static KeyBindings Preset(ControlPreset preset) => preset switch
    {
        ControlPreset.ClassicTg => ClassicTg(),
        ControlPreset.Ss14 => Ss14(),
        _ => Defaults(),
    };

    /// <summary>
    /// DEVIATION(DV871): the SS14 faithful preset: the keys of Space Station 14's (Wizden's) default keybindings, audited against its
    /// source, for every action the game has. WASD only for moving, H stops pulling, Shift+F, Shift+G and Shift+H the first pocket, the second pocket and suit
    /// storage, V and Shift+V open the backpack and the belt, F11 is fullscreen, T and . open Say, / also opens the console, and the number row 1 to 9 (not the
    /// keypad, nor 0) uses the ability on that position of the row showing (DEVIATION(DV792): the row is a page of nine); Shift+1 and Shift+2 turn the page back
    /// and on. There is no belt hotbar on the number row. A deliberate difference from SS14: no direct keys for positions 10 to 20, so the numbers stay the same as the pages
    /// change. F1, U and F10 reach the escape menu's admin ticket, Character entry and the menu itself. SS14's actions with no counterpart in the game (reverse hand swap, screenshots, orbit) are not here.
    /// </summary>
    public static KeyBindings Ss14()
    {
        KeyBindings b = Defaults();
        b.Claim(PlayAction.MoveForward, "W");
        b.Claim(PlayAction.MoveBack, "S");
        b.Claim(PlayAction.MoveLeft, "A");
        b.Claim(PlayAction.MoveRight, "D");
        b.Claim(PlayAction.ToggleMoveIntent, "Shift"); // SS14 holds Shift to walk: held (WalkHold, on with this preset) it switches walk and run on its press and back on its release; with the option off a lone Shift let go switches once
        b.Claim(PlayAction.OpenBackpack, "V");
        b.Claim(PlayAction.OpenBelt, "Shift_V");
        b.Claim(PlayAction.QuickEquipLeftPocket, "Shift_F"); // SS14's SmartEquipPocket1, then 2 and SmartEquipSuitStorage
        b.Claim(PlayAction.QuickEquipRightPocket, "Shift_G");
        b.Claim(PlayAction.QuickEquipSuitStorage, "Shift_H");
        b.Claim(PlayAction.StopPulling, "H");
        b.Claim(PlayAction.Point, "Shift_MouseMiddle"); // SS14's Point; the plain middle click stays tg's
        b.Claim(PlayAction.Fullscreen, "F11");
        b.Claim(PlayAction.AdminHelp, "F1"); // SS14's OpenAHelp; the dev camera mode loses F1
        b.Claim(PlayAction.CharacterMenu, "U"); // SS14's OpenCharacterMenu; the dev flashlight loses U
        b.Claim(PlayAction.EscapeMenu, "F10"); // SS14's ShowEscapeMenu; Settings loses F10 (SS14 has no separate options key), Esc still works
        b.Claim(PlayAction.Say, "T", "Period");
        b.Set(PlayAction.Console, "Quoteleft", "Slash");
        for (int slot = 1; slot <= 10; slot++)
            b.Set(PlayAction.Hotbar1 + (byte)(slot - 1));
        for (int n = 1; n <= 9; n++)
            b.Claim(PlayAction.ActionButton1 + (byte)(n - 1), "Key" + n);
        b.Claim(PlayAction.PreviousAbilityPage, "Shift_Key1");
        b.Claim(PlayAction.NextAbilityPage, "Shift_Key2");
        b.Unbind(PlayAction.QuickTransfer); // the port's own Tab-inventory shortcut shared Ctrl+click with SS14's pull; SS14 has no such key
        return b;
    }

    /// <summary>
    /// DEVIATION(DV720): the Classic TG preset: tg's own default keys (<c>code/datums/keybinding</c>) for every action tg has a key for: U rests, C switches walk
    /// and run, R throws, E quick equips (with Shift for the belt, the bag and suit storage on Shift+Q, Ctrl+1 and Ctrl+2 the pockets), Y the radio, M, O and P
    /// as tg has them, Shift pets, PageUp and PageDown change level with Space held for throw mode, Home closes the windows, F11 is the fullscreen and F12 the minimal
    /// HUD; Shift and Ctrl with the left click examine and pull, and H and Delete stop pulling, as the default layout has them (they are tg's too). The port's
    /// own actions take the keys tg has free: the actions that sat on keys tg uses (the world interact key, the language, navigate and actions menus) are left for the player to bind.
    /// </summary>
    public static KeyBindings ClassicTg()
    {
        KeyBindings b = Defaults();
        b.Claim(PlayAction.Rest, "U");
        b.Claim(PlayAction.ToggleMoveIntent, "C");
        b.Claim(PlayAction.ThrowMode, "R");
        b.Claim(PlayAction.QuickEquip, "E");
        b.Claim(PlayAction.QuickEquipSuitStorage, "Shift_Q");
        b.Claim(PlayAction.QuickEquipLeftPocket, "Ctrl_Key1");
        b.Claim(PlayAction.QuickEquipRightPocket, "Ctrl_Key2");
        b.Claim(PlayAction.Radio, "Y");
        b.Claim(PlayAction.Me, "M");
        b.Claim(PlayAction.Ooc, "O");
        b.Claim(PlayAction.EmoteWheel, "J");
        b.Claim(PlayAction.ViewPetCommands, "Shift");
        b.Claim(PlayAction.MoveUpLevel, "Pageup");
        b.Claim(PlayAction.MoveDownLevel, "Pagedown");
        b.Claim(PlayAction.HoldThrow, "Space");
        b.Claim(PlayAction.CloseWindows, "Home");
        b.Claim(PlayAction.Fullscreen, "F11");
        b.Claim(PlayAction.HideInterface, "F12");
        b.Claim(PlayAction.Names, "F3");
        b.Claim(PlayAction.DebugHud, "F4");
        b.Claim(PlayAction.Flashlight, "L");
        b.Claim(PlayAction.Scoreboard, "K");
        b.Claim(PlayAction.AdminHelp, "F1"); // tg's admin_help; the dev camera mode loses F1 here
        // D430, DEVIATION(DV1321): tg's datums the client has no action of its own for take tg's keys over the port's own (the target keys take the keypad
        // from the belt bar, look up L from the flashlight, block movement Alt from push to talk; the admin keys go on Shift and tg's F key), but the number row, Q and `
        foreach (TgKeybinding kb in TgKeybindings.All)
        {
            if (kb.ClassicKeys.Length > 0)
                b.Claim(kb.Action, kb.ClassicKeys);
        }
        return b;
    }

    /// <summary>The keys of <paramref name="action"/>, in the order they were bound.</summary>
    public IReadOnlyList<string> KeysOf(PlayAction action) => _keys[action];

    /// <summary>Replaces the keys of <paramref name="action"/> (names are not checked here: <see cref="IsValidKeyName"/>).</summary>
    public void Set(PlayAction action, params string[] keys)
    {
        _keys[action] = new List<string>(keys);
    }

    /// <summary>Takes every key off <paramref name="action"/>.</summary>
    public void Unbind(PlayAction action) => _keys[action] = new List<string>();

    /// <summary>
    /// Puts <paramref name="action"/> back on its keys in <paramref name="stock"/> (a preset's own layout); a key another action holds now goes to it,
    /// which is left without it. Returns the actions that lost a key.
    /// </summary>
    public List<PlayAction> RestoreStock(PlayAction action, KeyBindings stock)
    {
        string[] keys = stock.KeysOf(action).ToArray();
        var losers = new List<PlayAction>();
        foreach (PlayAction other in KeyBindings.AllActions)
        {
            if (other != action && !SharesKeys(action, other) && _keys[other].Any(keys.Contains))
                losers.Add(other);
        }
        Claim(action, keys);
        return losers;
    }

    /// <summary>
    /// Slice 4B-2: whether two actions may hold the same key, since they act in different places: <see cref="PlayAction.Pull"/> (tg's Ctrl-click on
    /// the world and the HUD) and <see cref="PlayAction.QuickTransfer"/> (on an item of the Tab inventory only); ui-overhaul.md section 10: a hotbar key and a
    /// slot key, of which only the server's mode is live (<see cref="SlotKeysLive"/>). Every other key serves one action.
    /// </summary>
    public static bool SharesKeys(PlayAction a, PlayAction b) => (a, b) is (PlayAction.Pull, PlayAction.QuickTransfer) or (PlayAction.QuickTransfer, PlayAction.Pull)
        || IsHotbarKey(a) && SlotKeys.CellOf(b) > 0 || SlotKeys.CellOf(a) > 0 && IsHotbarKey(b)
        || IsBlob(a) && IsBodyOnly(b) || IsBlob(b) && IsBodyOnly(a); // DV918: the overmind's keys and the body's never act for the same mob

    // one of the belt hotbar's ten keys
    private static bool IsHotbarKey(PlayAction action) => action is >= PlayAction.Hotbar1 and <= PlayAction.Hotbar10;

    /// <summary>
    /// ui-overhaul.md section 10: the server runs the slot keys (the Hotbar message's flag, <see cref="HotbarModel.SlotKeys"/>): a press finds the slot keys'
    /// actions, never the hotbar's; without it (the belt hotbar's server) the other way round (<see cref="MatchPress"/>, <see cref="LiveActionOf"/>).
    /// Set by the game each frame; not saved. True until then: the slot keys are the default mode.
    /// </summary>
    public bool SlotKeysLive { get; set; } = true;

    // an action a press may find now: not the other mode's inventory keys
    private bool Live(PlayAction action) => SlotKeysLive ? !IsHotbarKey(action) : SlotKeys.CellOf(action) == 0;

    /// <summary>
    /// Whether the keys page lists <paramref name="action"/>: every action once, but the inventory keys of the mode the server is not running
    /// (<see cref="SlotKeysLive"/>: the belt hotbar's ten, or the slot keys' six), which do nothing now, unless <paramref name="bothModes"/>. They stay
    /// bound and reachable by that switch, and by the mode changing.
    /// </summary>
    public bool Listed(PlayAction action, bool bothModes) => bothModes || Live(action);

    /// <summary>
    /// The first live action (<see cref="SlotKeysLive"/>) <paramref name="key"/> is bound to, or null. DV918: the blob keys (<see cref="IsBlob"/>) only
    /// for the <paramref name="overmind"/>, and then before any other action on the same key; for any other mob they are not there.
    /// </summary>
    public PlayAction? LiveActionOf(string key, bool overmind = false)
    {
        PlayAction? other = null;
        foreach (PlayAction action in KeyBindings.AllActions)
        {
            if (!Live(action) || !_keys[action].Contains(key))
                continue;
            if (IsBlob(action) == overmind)
                return action;
            if (!IsBlob(action))
                other ??= action;
        }
        return other;
    }

    /// <summary>Whether <paramref name="key"/> is free for <paramref name="action"/>: no action holds it but those that share keys with it (<see cref="SharesKeys"/>).</summary>
    public bool FreeFor(PlayAction action, string key)
    {
        foreach (PlayAction other in KeyBindings.AllActions)
        {
            if (other != action && !SharesKeys(action, other) && _keys[other].Contains(key))
                return false;
        }
        return true;
    }

    /// <summary>DEVIATION(DV918): the blob overmind's keys, live only while the own mob is the overmind (<see cref="ActionOf"/>).</summary>
    public static bool IsBlob(PlayAction action) => action is >= PlayAction.BlobBlobbernaut and <= PlayAction.BlobHelp;

    /// <summary>
    /// DV918: the keys that act only through a body (its hands, items, slots, the belt bar, pulling, lying down, resisting, combat mode, walking): tg's
    /// overmind (<c>/mob/eye/blob</c>) has none of it, so a blob key may share their keys. Every other key stays live for the overmind (moving, the
    /// clicks, Ctrl and Alt clicks, cursor mode, speech, the windows, the camera and function keys, the action buttons), so a blob key on it clashes.
    /// </summary>
    public static bool IsBodyOnly(PlayAction action) => action is PlayAction.Rest or PlayAction.ToggleMoveIntent or PlayAction.ToggleCombatMode
        or PlayAction.DropItem or PlayAction.ThrowMode or PlayAction.SwapHand or PlayAction.ActivateInHand or PlayAction.QuickEquip or PlayAction.HoldThrow
        or PlayAction.StopPulling or PlayAction.Resist or PlayAction.CraftingMenu or PlayAction.ViewPetCommands or PlayAction.Inventory
        or (>= PlayAction.Hotbar1 and <= PlayAction.Hotbar10) or PlayAction.QuickTransfer or PlayAction.WorldInteract or PlayAction.AltUseInHand
        or PlayAction.QuickEquipBag or PlayAction.QuickEquipBelt or PlayAction.QuickEquipLeftPocket or PlayAction.QuickEquipRightPocket
        or PlayAction.QuickEquipSuitStorage or PlayAction.OpenBackpack or PlayAction.OpenBelt or PlayAction.MovePulled
        or (>= PlayAction.SlotSuitStorage and <= PlayAction.SlotRightPocket); // section 10: the bottom slot keys click a body's slots

    /// <summary>Sets the keys of <paramref name="action"/> and takes each of them from any other action that had it (a key serves one action).</summary>
    public void Claim(PlayAction action, params string[] keys)
    {
        foreach (string key in keys)
        {
            foreach (PlayAction other in KeyBindings.AllActions)
            {
                if (other != action && !SharesKeys(action, other))
                    _keys[other].Remove(key);
            }
        }
        _keys[action] = new List<string>(keys);
    }

    /// <summary>
    /// Makes <paramref name="key"/> the only key of <paramref name="action"/>, and takes it from any other action that had it.
    /// Returns every action that lost it, in the list's order (DV918: a key a blob key shares with a body key can unbind both), or none.
    /// </summary>
    public IReadOnlyList<PlayAction> Bind(PlayAction action, string key)
    {
        if (!IsValidKeyName(key))
            throw new ArgumentException("not a key name: " + key, nameof(key));
        var displaced = new List<PlayAction>();
        foreach (PlayAction other in KeyBindings.AllActions)
        {
            if (other != action && !SharesKeys(action, other) && _keys[other].Remove(key))
                displaced.Add(other);
        }
        _keys[action] = new List<string> { key };
        return displaced;
    }

    /// <summary>What the Keybindings page says after <see cref="Bind"/> put <paramref name="key"/> on <paramref name="action"/>: each action it unbound by name.</summary>
    public static string BoundMessage(string key, PlayAction action, IReadOnlyList<PlayAction> displaced)
    {
        if (displaced == null || displaced.Count == 0)
            return $"{key} bound.";
        List<string> names = displaced.Select(a => $"'{TitleOf(a)}'").ToList();
        string list = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
        return $"{key} now does '{TitleOf(action)}'; {list} {(names.Count == 1 ? "is" : "are")} unbound.";
    }

    /// <summary>
    /// The first action <paramref name="key"/> is bound to, or null. DV918: the blob keys (<see cref="IsBlob"/>) only for the
    /// <paramref name="overmind"/>, and then before any other action on the same key; for any other mob they are not there.
    /// </summary>
    public PlayAction? ActionOf(string key, bool overmind = false)
    {
        PlayAction? other = null;
        foreach (PlayAction action in KeyBindings.AllActions)
        {
            if (!_keys[action].Contains(key))
                continue;
            if (IsBlob(action) == overmind)
                return action;
            if (!IsBlob(action))
                other ??= action;
        }
        return other;
    }

    /// <summary>
    /// M9 slice C: the action a key or mouse button press does: pressed with Shift or Ctrl held it is first looked up with them
    /// (<see cref="NameOf"/>), with both held then with Ctrl alone and with Shift alone, and last alone (a modifier held out of habit keeps the keys working).
    /// </summary>
    public PlayAction? ActionOfPress(string key, bool shift, bool ctrl = false, bool alt = false) => MatchPress(key, shift, ctrl, alt).Action;

    /// <summary>
    /// <see cref="ActionOfPress"/> with the modifiers that are part of the binding it matched (<c>Shift_MouseLeft</c>: Shift); a modifier held and
    /// not among them is one held on top of the binding (ui-overhaul.md section 5, <see cref="ModifiedClick"/>). Slice 4E: with Alt held a binding
    /// with Alt is looked for first (<c>Alt_E</c>, with Shift and Ctrl as held, then alone), then the press as without Alt. DV918: the blob keys only
    /// for the <paramref name="overmind"/> (<see cref="ActionOf"/>).
    /// </summary>
    public (PlayAction? Action, bool Shift, bool Ctrl) MatchPress(string key, bool shift, bool ctrl = false, bool alt = false, bool overmind = false)
    {
        (bool Shift, bool Ctrl)[] tries = shift && ctrl ? new[] { (true, true), (false, true), (true, false), (false, false) } : new[] { (shift, ctrl), (false, false) };
        if (alt && key != "Alt")
        {
            foreach ((bool s, bool c) in tries)
            {
                if (LiveActionOf(NameOf(key, s, c, alt: true), overmind) is PlayAction action)
                    return (action, s && key != "Shift", c && key != "Ctrl");
            }
        }
        foreach ((bool s, bool c) in tries)
        {
            if (LiveActionOf(NameOf(key, s, c), overmind) is PlayAction action)
                return (action, s && key != "Shift", c && key != "Ctrl");
        }
        return (null, false, false);
    }

    /// <summary>
    /// M9 slice C: a key's binding name, <c>Shift_</c> before it when Shift is held, <c>Alt_</c> before that when Alt is (slice 4E) and <c>Ctrl_</c>
    /// before that when Ctrl is (<c>Ctrl_Shift_T</c>, <c>Alt_E</c>); a modifier key itself is not named twice (Shift stays <c>Shift</c>, Ctrl <c>Ctrl</c>,
    /// Alt <c>Alt</c>).
    /// </summary>
    public static string NameOf(string key, bool shift, bool ctrl = false, bool alt = false)
    {
        string name = shift && key != "Shift" ? "Shift_" + key : key;
        name = alt && key != "Alt" ? "Alt_" + name : name;
        return ctrl && key != "Ctrl" ? "Ctrl_" + name : name;
    }

    /// <summary>
    /// The actions the game acts on with a mouse button pressed with Shift or Ctrl (GameScene.OnMouseButton: tg's left click with that modifier);
    /// for any other action such a binding would do nothing.
    /// </summary>
    public static bool TakesModifiedMouse(PlayAction? action) => action is PlayAction.Examine or PlayAction.Pull;

    /// <summary>
    /// ui-overhaul.md section 5: the binding name the options panel records for <paramref name="button"/> pressed for <paramref name="action"/>, or
    /// null when the panel does not take that press (it keeps waiting): a plain button for the three click actions only (a modifier held then is
    /// not recorded); for Examine and Pull the left button with Shift, Ctrl or both, the one whose whole click (press, release, cursor mode's
    /// drag) the game handles as tg's left click, so they never take a button from a click action; for Point (DV722) the middle button, plain or with
    /// Shift; for any other action nothing from the mouse.
    /// </summary>
    public static string MouseBindingName(PlayAction action, string button, bool shift, bool ctrl) => action switch
    {
        PlayAction.PrimaryClick or PlayAction.SecondaryClick or PlayAction.MiddleClick => button,
        PlayAction.Examine or PlayAction.Pull or PlayAction.QuickTransfer when button == "MouseLeft" && (shift || ctrl) => NameOf(button, shift, ctrl),
        PlayAction.MovePulled when button == "MouseRight" && (shift || ctrl) => NameOf(button, shift, ctrl), // slice 4E: the right button with a modifier
        PlayAction.Point when button == "MouseMiddle" && !ctrl => NameOf(button, shift), // DV722: the middle button, taken from the middle click; with Shift it leaves the middle click its plain press
        _ => null,
    };

    /// <summary>
    /// ui-overhaul.md section 5: the modifiers of tg's left click that a press bound to Examine or Pull sends: Shift for Examine, Ctrl for Pull, and
    /// a modifier held on top of the binding (<paramref name="extraShift"/>, <paramref name="extraCtrl"/>: held and not part of the binding matched,
    /// <see cref="MatchPress"/>), so Pull bound to Shift+left click is tg's Ctrl-click and Ctrl+left click with Shift held tg's Ctrl-Shift-click.
    /// </summary>
    public static Anomaly.Protocol.ClickModifiers ModifiedClick(PlayAction action, bool extraShift, bool extraCtrl)
        => (action == PlayAction.Pull ? Anomaly.Protocol.ClickModifiers.Ctrl : Anomaly.Protocol.ClickModifiers.Shift)
            | (extraShift ? Anomaly.Protocol.ClickModifiers.Shift : Anomaly.Protocol.ClickModifiers.None)
            | (extraCtrl ? Anomaly.Protocol.ClickModifiers.Ctrl : Anomaly.Protocol.ClickModifiers.None);

    /// <summary>Slice 4E: the tg keybinding a quick-equip key of a slot sends (tg's <c>quick_equip_belt</c> and its subtypes), None for any other action.</summary>
    public static Anomaly.Protocol.KeybindingCode QuickEquipCodeOf(PlayAction action) => action switch
    {
        PlayAction.QuickEquipBag => Anomaly.Protocol.KeybindingCode.QuickEquipBag,
        PlayAction.QuickEquipBelt => Anomaly.Protocol.KeybindingCode.QuickEquipBelt,
        PlayAction.QuickEquipLeftPocket => Anomaly.Protocol.KeybindingCode.QuickEquipLeftPocket,
        PlayAction.QuickEquipRightPocket => Anomaly.Protocol.KeybindingCode.QuickEquipRightPocket,
        PlayAction.QuickEquipSuitStorage => Anomaly.Protocol.KeybindingCode.QuickEquipSuitStorage,
        _ => Anomaly.Protocol.KeybindingCode.None,
    };

    /// <summary>True when <paramref name="key"/> is one of the keys of <paramref name="action"/>.</summary>
    public bool Has(PlayAction action, string key) => _keys[action].Contains(key);

    /// <summary>A key or mouse button name: letters, digits and underscores, up to 24.</summary>
    public static bool IsValidKeyName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 24)
            return false;
        foreach (char c in name)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c == '_'))
                return false;
        }
        return true;
    }

    /// <summary>True for the names of mouse buttons (<c>MouseLeft</c>, <c>MouseRight</c>, <c>MouseMiddle</c>).</summary>
    public static bool IsMouseButton(string name) => name is "MouseLeft" or "MouseRight" or "MouseMiddle";

    /// <summary>The snake_case id of an action (the option file's <c>bind.ID</c> and <c>--bind=ID=KEY</c>).</summary>
    public static string IdOf(PlayAction action)
    {
        if (TgKeybindings.Of(action) is TgKeybinding kb)
            return "tg_" + kb.Name.Replace(' ', '_'); // D430: a tg datum by its name ("look up": tg_look_up)
        var sb = new StringBuilder();
        string name = action.ToString();
        for (int i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
                sb.Append('_');
            sb.Append(char.ToLowerInvariant(name[i]));
        }
        return sb.ToString();
    }

    /// <summary>
    /// M4a (risk 11): the ids M2's option files and <c>--bind</c> arguments use for the two actions that were renamed; they still read, and the file
    /// is written with the new ids from then on.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, PlayAction> LegacyIds = new Dictionary<string, PlayAction>
    {
        ["help"] = PlayAction.PrimaryClick,
        ["shove"] = PlayAction.SecondaryClick,
    };

    /// <summary>The ids of actions the client no longer has, which an old options file may still name: read and ignored (slice E: the give key; the readout panel's key, gone with the panel, D184).</summary>
    public static readonly IReadOnlySet<string> RetiredIds = new HashSet<string>(StringComparer.Ordinal) { "give_item", "analyzer" };

    /// <summary>The action of an id (<see cref="IdOf"/>, or a <see cref="LegacyIds"/> one), or null.</summary>
    public static PlayAction? ActionOfId(string id)
    {
        if (id != null && LegacyIds.TryGetValue(id, out PlayAction legacy))
            return legacy;
        foreach (PlayAction action in KeyBindings.AllActions)
        {
            if (string.Equals(IdOf(action), id, StringComparison.Ordinal))
                return action;
        }
        return null;
    }

    /// <summary>The words for the options panel.</summary>
    public static string TitleOf(PlayAction action) => TgKeybindings.Of(action)?.Title ?? action switch
    {
        PlayAction.MoveForward => "Move forward",
        PlayAction.MoveBack => "Move back",
        PlayAction.MoveLeft => "Move left",
        PlayAction.MoveRight => "Move right",
        PlayAction.Rest => "Rest / get up",
        PlayAction.ToggleMoveIntent => "Walk / run (switch)",
        PlayAction.ToggleCombatMode => "Combat mode",
        PlayAction.PrimaryClick => "Primary click (tg's left click)",
        PlayAction.SecondaryClick => "Secondary click (a tap is tg's right click, a hold the radial)",
        PlayAction.MiddleClick => "Middle click (swap hands)",
        PlayAction.DropItem => "Put the item in hand down at the crosshair",
        PlayAction.ThrowMode => "Throw the held item at the crosshair",
        PlayAction.SwapHand => "Swap hands",
        PlayAction.ActivateInHand => "Use the item in hand",
        PlayAction.QuickEquip => "Quick equip",
        PlayAction.HoldThrow => "Throw mode (hold)",
        PlayAction.CursorMode => "Cursor mode (the mouse over the HUD)",
        PlayAction.Examine => "Examine (what is under the crosshair)",
        PlayAction.StopPulling => "Stop pulling",
        PlayAction.Resist => "Resist",
        PlayAction.Say => "Say",
        PlayAction.Radio => "Say on the radio",
        PlayAction.Me => "Me (a custom emote)",
        PlayAction.Ooc => "OOC",
        PlayAction.Pray => "Pray",
        PlayAction.EmoteWheel => "Emote wheel",
        PlayAction.CraftingMenu => "Crafting menu",
        PlayAction.LanguageMenu => "Language menu",
        PlayAction.Navigate => "Navigate",
        PlayAction.ViewPetCommands => "View pet commands",
        PlayAction.CloseWindows => "Close all windows",
        PlayAction.Inventory => "Inventory",
        >= PlayAction.Hotbar1 and <= PlayAction.Hotbar7 => "Hotbar " + (action - PlayAction.Hotbar1 + 1) + " (belt)",
        PlayAction.Hotbar8 => "Hotbar 8 (left pocket)",
        PlayAction.Hotbar9 => "Hotbar 9 (right pocket)",
        PlayAction.Hotbar10 => "Hotbar 0 (ID slot)",
        PlayAction.SlotSuitStorage => "Slot: suit storage",
        PlayAction.SlotId => "Slot: ID",
        PlayAction.SlotBelt => "Slot: belt (hold and scroll to draw)",
        PlayAction.SlotBack => "Slot: back (hold and scroll to draw)",
        PlayAction.SlotLeftPocket => "Slot: left pocket",
        PlayAction.SlotRightPocket => "Slot: right pocket",
        >= PlayAction.ActionButton1 and <= PlayAction.ActionButton9 => "Action button " + (action - PlayAction.ActionButton1 + 1),
        PlayAction.ChatWindow => "Chat window",
        PlayAction.Console => "Dev console",
        PlayAction.Options => "Settings",
        PlayAction.AdminHelp => "Admin help (create an admin ticket)",
        PlayAction.CharacterMenu => "Character menu",
        PlayAction.StatPanel => "Stat panel (show or hide)",
        PlayAction.EscapeMenu => "Escape menu (Esc always does it)",
        PlayAction.CameraMode => "Camera mode",
        PlayAction.ThirdPersonView => "View: first person, third person",
        PlayAction.Ceiling => "Ceiling",
        PlayAction.Names => "Names overlay",
        PlayAction.DevMenu => "Dev menu",
        PlayAction.DebugHud => "FPS and server stats (top right)",
        PlayAction.HideInterface => "Hide the interface",
        PlayAction.Fullscreen => "Fullscreen",
        PlayAction.Flashlight => "Dev flashlight",
        PlayAction.PushToTalk => "Push to talk (speech to text)",
        PlayAction.PushToTalkTyping => "Push to talk while typing in the chat",
        PlayAction.MoveUpLevel => "Up a level (flying; else throw mode while held)",
        PlayAction.MoveDownLevel => "Down a level (flying)",
        PlayAction.Pull => "Pull what the crosshair points at",
        PlayAction.Scoreboard => "Scoreboard (deathmatch, while held)",
        PlayAction.QuickTransfer => "Quick transfer (an item of the Tab inventory to the hand, a held one into the backpack)",
        PlayAction.Point => "Point (at what is under the crosshair)",
        PlayAction.WorldInteract => "Interact (an empty hand's use of what the crosshair points at)",
        PlayAction.AltInteract => "Alt-click what the crosshair points at",
        PlayAction.AltUseInHand => "Alt-click the item in hand",
        PlayAction.QuickEquipBag => "Quick equip: backpack",
        PlayAction.QuickEquipBelt => "Quick equip: belt",
        PlayAction.QuickEquipLeftPocket => "Quick equip: left pocket",
        PlayAction.QuickEquipRightPocket => "Quick equip: right pocket",
        PlayAction.QuickEquipSuitStorage => "Quick equip: suit storage",
        PlayAction.OpenBackpack => "Open the backpack",
        PlayAction.OpenBelt => "Open the belt",
        PlayAction.Whisper => "Whisper",
        PlayAction.MovePulled => "Move what you pull onto the tile at the crosshair",
        PlayAction.ActionsMenu => "Actions menu",
        PlayAction.PreviousAbilityPage => "Previous ability page",
        PlayAction.NextAbilityPage => "Next ability page",
        PlayAction.BlobNode => "Node blob",
        PlayAction.BlobFactory => "Factory blob",
        PlayAction.BlobResource => "Resource blob",
        PlayAction.BlobBlobbernaut => "Blobbernaut",
        PlayAction.BlobReadaptStrain => "Readapt strain",
        PlayAction.BlobRelocateCore => "Relocate core",
        PlayAction.BlobJumpToCore => "Jump to core",
        PlayAction.BlobJumpToNode => "Jump to node",
        PlayAction.BlobPlaceCore => "Place blob core",
        PlayAction.BlobHelp => "Blob help (the blob's information window)",
        _ => action.ToString(),
    };

    /// <summary>A copy.</summary>
    public KeyBindings Clone()
    {
        var copy = new KeyBindings();
        foreach (PlayAction action in KeyBindings.AllActions)
            copy._keys[action] = new List<string>(_keys[action]);
        return copy;
    }
}

/// <summary>
/// The player's own settings (D70, D68's client profile): head bob and camera shake with an off switch, the colourblind
/// palette and the limit on fullscreen effects of the health HUD, its text and shape cues, the field of view, the mouse
/// sensitivity, the key bindings. Saved as a small text file (<see cref="ToText"/>, <see cref="Parse"/>) in Godot's user
/// folder; a missing or damaged file gives the defaults.
/// </summary>
public sealed class PlayOptions
{
    /// <summary>The camera bobs while walking (D70: off switch).</summary>
    public bool HeadBob { get; set; } = true;

    /// <summary>D315: the minimap of the own level (tg's minimap picture), on by default; Settings > View turns it off.</summary>
    public bool Minimap { get; set; } = true;

    /// <summary>D315: the minimap's zoom, screen pixels a tile in per cent (100 to 800; the mouse wheel over it in cursor mode).</summary>
    public int MinimapZoomPercent { get; set; } = 200;

    /// <summary>D315: the minimap's size, per cent of its 200 x 200 pixels on a 1080-line screen (50 to 300; Settings > View; 200 by default, the owner).</summary>
    public int MinimapSizePercent { get; set; } = 100;

    /// <summary>The minimap's area codes and hover text, per cent of their size (50 to 400; Settings > Interface): in a small window they shrink with the panel (a player's report, 2026-11-14).</summary>
    public int MinimapTextPercent { get; set; } = 100;

    /// <summary>D138: the FPS and the connection's numbers at the top right (F4, the dev menu's View tab); on by default (the owner, 2026-10-18).</summary>
    public bool ShowStats { get; set; } = true;

    /// <summary>The floor or wall tile under the crosshair is outlined (the owner, 2026-10-09: off by default).</summary>
    public bool HighlightTile { get; set; }

    /// <summary>The thing under the crosshair is outlined (the owner, 2026-10-13: off by default, as for tiles).</summary>
    public bool HighlightThing { get; set; }

    /// <summary>The port status overlay: a ball over every thing coloured by how much of it is ported, and the window of its procs (the owner, 2026-10-28: off by default).</summary>
    public bool PortStatus { get; set; }

    /// <summary>The third-person view (F1) shades what the own mob cannot see, as Space Station 14 does (the owner, 2026-10-16: on by default).</summary>
    public bool ThirdPersonFov { get; set; } = false;

    /// <summary>
    /// The owner (2026-11-20): seconds the own mob keeps facing the crosshair in the third person's free look after a shot, a hit or a throw
    /// at the world (it turns there at once, and the keys strafe meanwhile); 0 to 5, 1 by default.
    /// </summary>
    public float AimFacingSeconds { get; set; } = 1f;

    public const float MaxAimFacingSeconds = 5f;

    /// <summary>
    /// The third-person camera's look point offset from where it would be, metres along the view's yaw: X to the right (the shoulder,
    /// at every pitch), Y up, Z forward. The debug panel's Camera sliders set it and the next round keeps it.
    /// </summary>
    public (float X, float Y, float Z) OrbitOffset { get; set; } = (0.4f, -0.1f, 0f);

    /// <summary>The third-person mouse wheel's nearest and farthest camera distance, metres.</summary>
    public float OrbitMinDistance { get; set; } = 2.6f;

    public float OrbitMaxDistance { get; set; } = 3.6f;

    public const float MaxOrbitOffset = 3f, MinOrbitDistanceLimit = 0.5f, MaxOrbitDistanceLimit = 30f;

    /// <summary>The camera shakes when shoved, knocked down or hurt (D70: off switch).</summary>
    public bool CameraShake { get; set; } = true;

    /// <summary>
    /// The picture effects of an impaired character that can sicken a player (the waves, the double vision, the streaking edges) are
    /// drawn much weaker. The dizzy view's sway and the unsteady walk are not changed: they are the character's, not decoration.
    /// </summary>
    public bool ReduceScreenEffects { get; set; }

    /// <summary>M4c slice 7 (D70, DV41): the eye floats up and down while weightless, as tg's floating animation bobs the body (2 pixels, 2 seconds a cycle).</summary>
    public ZeroGLevel ZeroGBob { get; set; } = ZeroGLevel.On;

    /// <summary>M4c slice 7 (D70, DV41): the view leans into a sideways glide while weightless (a port addition; off by default).</summary>
    public ZeroGLevel ZeroGRoll { get; set; } = ZeroGLevel.Off;

    /// <summary>The palette of the doll and the health indicator.</summary>
    public ColorblindMode Colorblind { get; set; } = ColorblindMode.Off;

    /// <summary>Fullscreen effects (the damage and crit overlays) are drawn at most this strong, 0 to 100 per cent (D70: limit flashes).</summary>
    public int FullscreenStrengthPercent { get; set; } = 100;

    /// <summary>A text label per doll zone with its level and name (D70); off by default (the owner, 2026-10-18), an option to turn on.</summary>
    public bool ZoneLabels { get; set; }

    /// <summary>Hatching over a doll zone by its level (D70: a shape cue besides the colour).</summary>
    public bool HatchCues { get; set; } = true;

    /// <summary>D152 (block windows) (<see cref="WorldScale.BlockPieces"/>): windows, grilles and girders as tile-sized blocks. Read when the world is built.</summary>
    public bool BlockWindows { get; set; } = true;

    /// <summary>The HUD's scale, <see cref="MinUiScale"/> to <see cref="MaxUiScale"/> per cent. A saved file keeps the scale it holds.</summary>
    public int UiScalePercent { get; set; } = DefaultUiScale;

    /// <summary>The smallest, the largest and a new player's <see cref="UiScalePercent"/>.</summary>
    public const int MinUiScale = 50, MaxUiScale = 300, DefaultUiScale = 150;

    /// <summary>
    /// The HUD elements' own scales on top of <see cref="UiScalePercent"/>, <see cref="MinPartScale"/> to <see cref="MaxPartScale"/> per cent: the
    /// bottom bar (hands and hotbar), the top-left action buttons, the bottom-right vitals stack and buttons, the status effect chips and the tooltip beside the
    /// crosshair (<see cref="HudMetricsAt"/>).
    /// </summary>
    public int BarScalePercent { get; set; } = 125;

    /// <inheritdoc cref="BarScalePercent"/>
    public int ActionsScalePercent { get; set; } = 140;

    /// <inheritdoc cref="BarScalePercent"/>
    public int VitalsScalePercent { get; set; } = 70;

    /// <inheritdoc cref="BarScalePercent"/>
    public int CornerScalePercent { get; set; } = 105;

    /// <inheritdoc cref="BarScalePercent"/>
    public int AlertsScalePercent { get; set; } = 110;

    /// <inheritdoc cref="BarScalePercent"/>
    public int TipScalePercent { get; set; } = 85;

    /// <summary>The ping and FPS chip's and the debug lines' (the top right corner) own scale, as <see cref="BarScalePercent"/>.</summary>
    public int StatsScalePercent { get; set; } = 65;

    /// <summary>The range of the HUD elements' own scales (<see cref="BarScalePercent"/> and the others).</summary>
    public const int MinPartScale = 50, MaxPartScale = 200;

    /// <summary>The HUD's screen of <paramref name="width"/> x <paramref name="height"/> pixels at <see cref="UiScale"/> with the HUD elements' own scales.</summary>
    public HudMetrics HudMetricsAt(float width, float height) => new(width, height, UiScale)
    {
        BarScale = Part(BarScalePercent),
        ActionsScale = Part(ActionsScalePercent),
        VitalsScale = Part(VitalsScalePercent),
        CornerScale = Part(CornerScalePercent),
        AlertsScale = Part(AlertsScalePercent),
        TipScale = Part(TipScalePercent),
        PromptLines = Hints == HintMode.All ? KeyChips.MaxAllLines : KeyChips.MaxPromptLines, // DV760
        StatsScale = Part(StatsScalePercent),
        BeltHotbar = !Bindings.SlotKeysLive, // ui-overhaul.md section 10: the server's mode, as the game set it this frame
    };

    private static float Part(int percent) => Math.Clamp(percent, MinPartScale, MaxPartScale) / 100f;

    /// <summary>
    /// tg's windows (tgui, the crafting menu, the input windows) and the tooltips: 50 to 300 per cent of their size on a 1080-pixel-high
    /// screen (<see cref="WindowScaleFor"/>; the owner, 2026-10-16: they were too small on a large screen). Ctrl+= and Ctrl+- change it in game.
    /// </summary>
    public int WindowScalePercent { get; set; } = 85;

    /// <summary>The owner (2026-11-06): the chat window's own scale, apart from <see cref="WindowScalePercent"/> (<see cref="ChatWindowScaleFor"/>), the same range.</summary>
    public int ChatScalePercent { get; set; } = 50;

    /// <summary>
    /// The owner (2026-11-19): the size of the chat lines drawn over the view while the chat window is closed (Hud/ChatLines.cs), a share of the
    /// HUD's text size, apart from the chat window's <see cref="ChatScalePercent"/>, 25 to 200.
    /// </summary>
    public int ChatLinesScalePercent { get; set; } = 40;

    /// <summary>The range of <see cref="ChatLinesScalePercent"/>.</summary>
    public const int MinChatLinesScale = 25, MaxChatLinesScale = 200;

    /// <summary><see cref="ChatLinesScalePercent"/> as a factor of the HUD's text size.</summary>
    public float ChatLinesScale => Math.Clamp(ChatLinesScalePercent, MinChatLinesScale, MaxChatLinesScale) / 100f;

    /// <summary>
    /// How opaque the backgrounds of tg's windows (the machines', the items') are, 10 to 100 per cent; 50 by default. Their
    /// text and controls stay solid. The Esc menu and the Settings window keep their own look; the chat window has <see cref="ChatOpacityPercent"/>.
    /// </summary>
    public int WindowOpacityPercent { get; set; } = 50;

    /// <summary><see cref="WindowOpacityPercent"/> as a factor.</summary>
    public float WindowOpacity => Math.Clamp(WindowOpacityPercent, 10, 100) / 100f;

    /// <summary>
    /// chat.md 7.1: how opaque the chat window's backing is (its frame, the log's backing, the title bar, the buttons), and the chat lines' backing
    /// while the say bar is open, 0 to 100 per cent (0: no backing at all). A file with no <c>chat_opacity</c> line takes its <c>window_opacity</c>,
    /// which the chat followed before (<see cref="Parse"/>); with neither it is <see cref="WindowOpacityPercent"/>'s default.
    /// </summary>
    public int ChatOpacityPercent { get; set; } = 50;

    /// <summary><see cref="ChatOpacityPercent"/> as a factor.</summary>
    public float ChatOpacity => Math.Clamp(ChatOpacityPercent, 0, 100) / 100f;

    private bool _chatOpacityRead; // a chat_opacity line was read: the file's window_opacity is not taken for it

    /// <summary>The owner (2026-11-01): how opaque the HUD's plain text is (the version tag, the stats and the screentip at the top right, the camera mode's name), 10 to 100 per cent.</summary>
    public int HudTextOpacityPercent { get; set; } = 55;

    /// <summary><see cref="HudTextOpacityPercent"/> as a factor.</summary>
    public float HudTextOpacity => Math.Clamp(HudTextOpacityPercent, 10, 100) / 100f;

    /// <summary>D296 (DV226): every game sound's volume, 0 to 100 per cent (the dev menu's master volume is the engine's, under it).</summary>
    public int MasterVolumePercent { get; set; } = 100;

    /// <summary>D296 (DV226): the world's sounds (steps, doors, weapons, machines: every channel the others do not take), 0 to 100 per cent.</summary>
    public int EffectsVolumePercent { get; set; } = 100;

    /// <summary>D296 (DV226): the music (the lobby's, the jukebox, the boss and antagonist music), 0 to 100 per cent.</summary>
    public int MusicVolumePercent { get; set; } = 100;

    /// <summary>D296 (DV226): the client's own interface sounds (the Esc menu, the lobby), 0 to 100 per cent.</summary>
    public int InterfaceVolumePercent { get; set; } = 100;

    /// <summary>D296 (DV226): the area ambience's volume, 0 to 100 per cent (tg's sound_ambience_volume preference).</summary>
    public int AmbienceVolumePercent { get; set; } = 30;

    /// <summary>D296 (DV226): the ship hum's volume, 0 to 100 per cent (tg's sound_ship_ambience_volume preference).</summary>
    public int ShipHumVolumePercent { get; set; } = 40;

    /// <summary>DV598: the soft ping of another player's OOC line, 0 (off) to 100 per cent.</summary>
    public int OocPingVolumePercent { get; set; } = 60;

    /// <summary>tg's sound_achievement preference: the sound of an achievement unlocked (<see cref="Audio.AchievementSounds.Choices"/>).</summary>
    public string AchievementSound { get; set; } = Audio.AchievementSounds.Ping;

    /// <summary>The sound output device by the name Godot lists (AudioServer.GetOutputDeviceList); "Default" follows the system's.</summary>
    public string OutputDevice { get; set; } = "Default";

    /// <summary>The microphone (speech to text) by the name Godot lists (AudioServer.GetInputDeviceList); "Default" follows the system's.</summary>
    public string InputDevice { get; set; } = "Default";

    /// <summary>D296: the area reverb (tg's sound_environment) on.</summary>
    public bool Reverb { get; set; } = true;

    /// <summary>D307: the client voices what it hears (D13, D16; tg's sound_tts preference); its model is downloaded when this is turned on.</summary>
    public bool TextToSpeech { get; set; }

    /// <summary>D307: the voices' volume, 0 to 100 per cent (tg's sound_tts_volume preference).</summary>
    public int SpeechVolumePercent { get; set; } = 100;

    /// <summary>D307: push to talk types what the player says into the chat input; its model is downloaded when this is turned on.</summary>
    public bool SpeechToText { get; set; }

    /// <summary>D307: the languages voiced and recognized (<see cref="Speech.SpeechLanguages"/> codes); a line in another language is not voiced.</summary>
    public List<string> SpeechLanguageCodes { get; set; } = new(Speech.SpeechLanguages.Defaults);

    /// <summary>D313: the one language speech to text writes in, one of <see cref="SpeechLanguageCodes"/>; empty: the closest of them (D312).</summary>
    public string SpeechToTextLanguage { get; set; } = "";

    /// <summary>D313: the languages a phrase is recognized in: the chosen one while it is still picked, else every picked one.</summary>
    public List<string> RecognitionLanguages() =>
        SpeechLanguageCodes.Contains(SpeechToTextLanguage) ? new() { SpeechToTextLanguage }
        : SpeechLanguageCodes.Count > 0 ? new(SpeechLanguageCodes) : new(Speech.SpeechLanguages.Defaults);

    /// <summary>D319: other players' words in the chat are translated into <see cref="ChatTranslationLanguage"/>; its models are downloaded when this is turned on.</summary>
    public bool ChatTranslation { get; set; }

    /// <summary>D319: the language the chat is translated into (<see cref="Speech.ChatTranslation.Targets"/>).</summary>
    public string ChatTranslationLanguage { get; set; } = "en";

    /// <summary>D308: which radio lines are voiced (tg's sound_tts_radio preference: all, departmental only, none; all by default).</summary>
    public RadioSpeech RadioSpeech { get; set; } = RadioSpeech.All;

    /// <summary>D308: the radio voices' volume, 0 to 100 per cent (tg's sound_tts_radio_volume preference, 75 by default).</summary>
    public int RadioSpeechVolumePercent { get; set; } = 75;

    /// <summary>D308: the player hears their own radio lines (tg's sound_tts_hear_self_radio preference, off by default).</summary>
    public bool HearOwnRadio { get; set; }

    /// <summary>D298: Godot's tonemapper (<see cref="PostLook.Tonemaps"/>: 0 linear, 1 filmic, 2 AgX).</summary>
    public int Tonemap { get; set; }

    /// <summary>D298: the colour grade's saturation, 0 to 200 per cent.</summary>
    public int SaturationPercent { get; set; } = 100;

    /// <summary>D298: the colour grade's contrast, 50 to 150 per cent.</summary>
    public int ContrastPercent { get; set; } = 100;

    /// <summary>D298: the colour grade's split toning (cool shadows, warm lights), 0 to 100 per cent.</summary>
    public int SplitTonePercent { get; set; }

    // the owner's defaults (2026-10-31): far darkness, 40 per cent grain, a 30 per cent vignette, half the bloom, thin outlines at 40 per cent

    /// <summary>D298: the dark distance fog, where it is whole in tiles (<see cref="PostLook.Fogs"/>; 0 off).</summary>
    public int FogTiles { get; set; } = 40;

    /// <summary>D298: the film grain, 0 to 100 per cent.</summary>
    public int GrainPercent { get; set; } = 40;

    /// <summary>D298: the vignette, 0 to 100 per cent.</summary>
    public int VignettePercent { get; set; } = 30;

    /// <summary>D298: the bloom's strength, 0 to 300 per cent of the scene's own.</summary>
    public int BloomPercent { get; set; } = 50;

    /// <summary>D298: the bloom's threshold in per cent of full white (<see cref="PostLook.BloomThresholds"/>).</summary>
    public int BloomThresholdPercent { get; set; } = 130;

    /// <summary>D298: the edge outlines' width (<see cref="PostLook.Outlines"/>; 0 off).</summary>
    public int OutlineWidth { get; set; } = 1;

    /// <summary>D298: the edge outlines' strength, 0 to 100 per cent.</summary>
    public int OutlinePercent { get; set; } = 40;

    /// <summary>The owner (2026-10-30): how opaque the radial menus' backgrounds and buttons are, 10 to 100 per cent; 85 by default. Their text and icons stay solid.</summary>
    public int RadialOpacityPercent { get; set; } = 85;

    /// <summary><see cref="RadialOpacityPercent"/> as a factor.</summary>
    public float RadialOpacity => Math.Clamp(RadialOpacityPercent, 10, 100) / 100f;

    /// <summary>ui-overhaul.md 18: the size of the client's wheels (the world's, the inventory's, the emote wheel, a grid cell's) and of the "Things here"
    /// grid, 50 to 200 per cent; 100 by default. Their own, not the HUD's UI scale.</summary>
    public int RadialScalePercent { get; set; } = 100;

    /// <summary><see cref="RadialScalePercent"/> as a factor, kept from 0.5 to 2.</summary>
    public float RadialScale => Math.Clamp(RadialScalePercent, 50, 200) / 100f;

    /// <summary>DV760: the mode the hints start in, one constant: Classic, upstream's hints, until a player picks another.</summary>
    public const HintMode DefaultHintMode = HintMode.Classic;

    /// <summary>DV760: which actions the prompt beside the crosshair lists (<see cref="KeyChips.Prompts"/>).</summary>
    public HintMode Hints { get; set; } = DefaultHintMode;

    /// <summary>DV760: the prompt beside the crosshair (the hovered thing's name and its actions) is drawn.</summary>
    public bool CrosshairHints { get; set; } = true;

    /// <summary>DV760: the held item's hint strip over the hands is drawn.</summary>
    public bool HeldStrip { get; set; } = true;

    /// <summary>DV760: the hints show each action's key.</summary>
    public bool HintKeys { get; set; } = true;

    /// <summary>DV760: the hints are text only: the keys as plain text, no chips, boxes or the strip's fill.</summary>
    public bool HintTextOnly { get; set; }

    /// <summary>DV760: how opaque the hints are (both the prompt and the strip), 10 to 100 per cent of their own look.</summary>
    public int HintOpacityPercent { get; set; } = 100;

    /// <summary><see cref="HintOpacityPercent"/> as a factor.</summary>
    public float HintOpacity => Math.Clamp(HintOpacityPercent, 10, 100) / 100f;

    /// <summary>The dev windows' scale (the console, the analyzer, the debug HUD's text), 50 to 400 per cent of their M1 size.</summary>
    public int DevUiScalePercent { get; set; } = 120;

    /// <summary>The crosshair's size, 50 to 400 per cent of its default.</summary>
    public int CrosshairScalePercent { get; set; } = 200;

    /// <summary>The camera's vertical field of view in degrees (D70: adjustable FOV).</summary>
    public float FovDegrees { get; set; } = 75f;

    /// <summary>Radians of view turn per pixel of mouse movement.</summary>
    public float MouseSensitivity { get; set; } = 0.0025f;

    /// <summary>DEVIATION(DV721): the cursor-mode key frees the pointer only while it is held; off (the default), the key toggles cursor mode.</summary>
    public bool FreeCursorHold { get; set; }

    /// <summary>
    /// DV723: the use-in-hand key sends the SS14-style use in hand (<see cref="UseHeldVerb"/>), which the server decides on the
    /// held item: food and cups eaten and drunk from (tg's click on oneself), a held container opened where tg's use in hand does nothing for it
    /// (tg's Alt-click), tg's use in hand otherwise; off, it is tg's use in hand (<c>attack_self</c>) on every item.
    /// </summary>
    public bool UseInHandOnSelf
    {
        get => _useInHand;
        set => (_useInHand, _useInHandByHand) = (value, true);
    }

    // DV723, DV724: the switches' values, and whether the player set them by hand (then a preset no longer sets them, and the file keeps them)
    private bool _useInHand = Ss14FillInsByDefault, _interactToSit = Ss14FillInsByDefault, _useInHandByHand, _interactToSitByHand;
    private bool _walkHold, _walkHoldByHand;

    /// <summary>
    /// DEVIATION(DV871): tg's "Hold to toggle move intent" (<c>keybinding/living.dm</c>): the walk key going down switches walk and run and going up switches
    /// back (<see cref="WalkHoldPairing"/>), instead of one switch per press. Classic TG and SS14 faithful turn it on, the default preset leaves it off, unless
    /// the player set it by hand.
    /// </summary>
    public bool WalkHold
    {
        get => _walkHold;
        set => (_walkHold, _walkHoldByHand) = (value, true);
    }

    /// <summary>
    /// DV723, DV724: whether the fill-ins (use in hand that eats and drinks, interact to sit) are on with the SS14-style and SS14 faithful presets,
    /// and so for a player who never chose one, and off with Classic TG. They act where tg's own click would do nothing, except on a drink (a glass, a drink bottle, a can), where Z
    /// drinks instead of tg's transfer-amount cycle (still a click on the drink in its hand box), and they skip no check; false turns them off by default, and the
    /// switches stay for players to turn on.
    /// </summary>
    public const bool Ss14FillInsByDefault = true;

    /// <summary>DV724: the world interact key, or an empty-hand click out of combat mode, on a seat buckles one to it, as the wheel's Buckle does (<see cref="InteractToSit"/>).</summary>
    public bool InteractToSit
    {
        get => _interactToSit;
        set => (_interactToSit, _interactToSitByHand) = (value, true);
    }

    /// <summary>DV723: the verb path of the server's SS14-style use in hand (the core's <c>ClientSeam.UseHeldVerb</c>; a test keeps the two equal).</summary>
    public const string UseHeldVerb = "/mob/proc/use_held";

    /// <summary>DV723: the verb path of the server's SS14-style alt use in hand (the core's <c>ClientSeam.AltUseHeldVerb</c>; a test keeps the two equal).</summary>
    public const string AltUseHeldVerb = "/mob/proc/alt_use_held";

    /// <summary>DV720: the preset in use; <see cref="Bindings"/> is its layout, with the player's own changes.</summary>
    public ControlPreset ControlPreset { get; private set; }

    /// <summary>
    /// DV720: switches to a preset's own layout, as the player left it (its stock keys the first time it is chosen), keeping the other preset's
    /// layout for switching back; only "Default keys" puts a preset's stock keys back. The fill-ins (DV723, DV724) take the preset's values unless the
    /// player set them by hand: on with SS14-style and SS14 faithful, off with Classic TG.
    /// </summary>
    public void LoadControlPreset(ControlPreset preset)
    {
        ControlPreset = preset;
        if (preset == ControlPreset.ClassicTg)
            _classicKeys ??= KeyBindings.ClassicTg();
        if (preset == ControlPreset.Ss14)
            _ss14Keys ??= KeyBindings.Ss14();
        if (!_useInHandByHand)
            _useInHand = FillInsOf(preset);
        if (!_interactToSitByHand)
            _interactToSit = FillInsOf(preset);
        if (!_walkHoldByHand)
            _walkHold = preset != ControlPreset.Default;
    }

    // DV720: each preset's layout: the default one is the file's bind.* lines, as before the presets; Classic TG's its classic_tg_bind.* lines,
    // made from its stock keys the first time it is chosen
    private KeyBindings _defaultKeys = KeyBindings.Defaults(), _classicKeys, _ss14Keys;

    /// <summary>DV723, DV724: whether a preset turns its fill-ins on.</summary>
    public static bool FillInsOf(ControlPreset preset) => preset is ControlPreset.Default or ControlPreset.Ss14 && Ss14FillInsByDefault;

    /// <summary>The words of a control preset in the file.</summary>
    public static string ControlPresetId(ControlPreset preset) => preset switch { ControlPreset.ClassicTg => "classic_tg", ControlPreset.Ss14 => "ss14", _ => "default" };

    /// <summary>D288: the graphics preset, low, medium, high or max, or <see cref="RenderPreset.CustomName"/> for <see cref="CustomGraphics"/>.</summary>
    public string Quality { get; set; } = "medium";

    /// <summary>D288: the player's own graphics settings, used while <see cref="Quality"/> is custom; the file's <c>gfx.ID</c> lines (<see cref="GraphicsSetting"/>).</summary>
    public RenderPreset CustomGraphics { get; set; } = RenderPreset.Medium with { Name = RenderPreset.CustomName };

    /// <summary>
    /// The owner (2026-10-30): the resolution the whole frame (the world and the interface) is drawn at in fullscreen, then scaled
    /// to the monitor as a monitor's own resolution change would be; (0, 0) is the monitor's own.
    /// </summary>
    public (int Width, int Height) FullscreenResolution { get; set; }

    /// <summary>The settings in force: the named preset, else <see cref="CustomGraphics"/>.</summary>
    public RenderPreset Graphics => RenderPreset.TryParse(Quality, out RenderPreset preset) ? preset : CustomGraphics;

    /// <summary>Changes one graphics setting: the settings in force with it changed become the custom ones.</summary>
    public void SetGraphics(GraphicsSetting setting, int value)
    {
        CustomGraphics = setting.Set(Graphics, value) with { Name = RenderPreset.CustomName };
        Quality = RenderPreset.CustomName;
    }

    /// <summary>
    /// M3 R2 (D120, D157): the standing eye's height in metres (<see cref="WorldScale.EyeHeight"/>), 1.3 by default; lying it is 0.4. Set once at the start
    /// from the file, <c>--option=eye_height=M</c> or <c>--eye-height=M</c>, like the wall height (the options panel has neither).
    /// </summary>
    public float EyeHeight { get; set; } = WorldScale.DefaultEyeHeight;

    /// <summary>
    /// M3 R3 (D121): the scale items (<c>/obj/item</c>) are drawn at, a share of the tile scale (<see cref="WorldScale.ItemScale"/>), 0.5 by default. Read when the world is
    /// built, from the file, <c>--option=item_scale=S</c> or <c>--item-scale=S</c> (the options panel has none).
    /// </summary>
    public float ItemScale { get; set; } = WorldScale.DefaultItemScale;

    /// <summary>DV740: the interface theme; Classic (the default) changes nothing.</summary>
    public UiTheme Theme { get; set; }

    /// <summary>The key bindings.</summary>
    public KeyBindings Bindings
    {
        get => ControlPreset switch { ControlPreset.ClassicTg => _classicKeys, ControlPreset.Ss14 => _ss14Keys, _ => _defaultKeys };
        set
        {
            if (ControlPreset == ControlPreset.ClassicTg)
                _classicKeys = value;
            else if (ControlPreset == ControlPreset.Ss14)
                _ss14Keys = value;
            else
                _defaultKeys = value;
        }
    }

    /// <summary>The dev menu's settings (<c>dev.NAME</c> lines; the owner, 2026-10-14).</summary>
    public DevMenuOptions Dev { get; set; } = new();

    /// <summary>The HUD's own options (<c>hud.NAME</c> lines, none at their defaults).</summary>
    public HudOptions Hud { get; set; } = new();

    /// <summary>chat.md 7.3: the chat's text highlights, tg's settings and the automatic name and job entry (<c>highlight.NAME</c> lines, none at their defaults).</summary>
    public ChatHighlightOptions Highlights { get; set; } = new();

    /// <summary>The guidebook window's text size, the place it was left at and its bookmarks (<c>guidebook.NAME</c> lines, none at their defaults).</summary>
    public Anomaly.Client.Shared.Guidebook.GuidebookOptions Guidebook { get; set; } = new();

    /// <summary>
    /// M5 slice 3 (D148): where the player dragged each kind of tgui window (tg's interface name to its top left in screen pixels),
    /// saved as <c>window.NAME=x,y</c>; a window of that kind opens there next time.
    /// </summary>
    public Dictionary<string, (int X, int Y)> WindowPositions { get; } = new(StringComparer.Ordinal);

    /// <summary>The size the player resized each kind of tgui window to (pixels at 100 %), saved as <c>window_size.NAME=w,h</c> (the owner, 2026-10-20).</summary>
    public Dictionary<string, (int Width, int Height)> WindowSizes { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The owner (2026-10-28): the screen size in pixels the saved window places and sizes (<see cref="WindowPositions"/>, the chrome windows'
    /// <see cref="WindowSizes"/>) are for, saved as <c>window_screen=w,h</c>. A window keeps its share of any other screen size, so going back
    /// to a size brings every window back where it was on it. Unset (an older file): the first screen the windows are placed on.
    /// </summary>
    public (int Width, int Height) WindowScreen { get; set; }

    /// <summary>A saved place or size (pixels on <see cref="WindowScreen"/>) on a screen of <paramref name="width"/> x <paramref name="height"/>.</summary>
    public (double X, double Y) WindowOnScreen(double x, double y, double width, double height)
    {
        (int w, int h) = WindowScreenFor(width, height);
        return (x * width / w, y * height / h);
    }

    /// <summary><see cref="WindowScreen"/>, set to the current screen when unset.</summary>
    public (int Width, int Height) WindowScreenFor(double width, double height)
    {
        if (WindowScreen.Width <= 0 || WindowScreen.Height <= 0)
            WindowScreen = (Math.Max(1, (int)Math.Round(width)), Math.Max(1, (int)Math.Round(height)));
        return WindowScreen;
    }

    /// <summary>D282: the scale the player gave a window drawn as cells (the storage, the inventory), percent, saved as <c>window_scale.NAME=p</c>.</summary>
    public Dictionary<string, int> WindowScales { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The Settings window's groups the player opened (true) or folded (false) against how each starts, by the group's id, saved as
    /// <c>settings_groups=+opened.id,-folded.id</c> and only when there is one. An id this build has no group for is kept and ignored.
    /// </summary>
    public Dictionary<string, bool> GroupsOpen { get; } = new(StringComparer.Ordinal);

    /// <summary>The fullscreen limit as a factor, 0 to 1.</summary>
    public float FullscreenStrength => Math.Clamp(FullscreenStrengthPercent, 0, 100) / 100f;

    /// <summary>The HUD scale as a factor.</summary>
    public float UiScale => Math.Clamp(UiScalePercent, MinUiScale, MaxUiScale) / 100f;

    /// <summary>The smallest and largest <see cref="WindowScalePercent"/>, and its step for the keys.</summary>
    public const int MinWindowScale = 50, MaxWindowScale = 300, WindowScaleStep = 10;

    /// <summary>
    /// The window scale after Ctrl with <paramref name="key"/> (an engine key name) from <paramref name="now"/>: = or the
    /// keypad's + grow it a step, - or the keypad's - shrink it, 0 or the keypad's 0 resets it to 100; -1 for any other key (GameScene.WindowScaleKey).
    /// </summary>
    public static int WindowScaleAfterKey(string key, int now) => key switch
    {
        "Equal" or "KpAdd" => now + WindowScaleStep,
        "Minus" or "KpSubtract" => now - WindowScaleStep,
        "Key0" or "Kp0" => 100,
        _ => -1,
    };

    /// <summary>
    /// ui-overhaul.md section 5: Ctrl (with Shift or not) and <paramref name="key"/> is a window scale key, which the game takes before the bindings
    /// (<see cref="WindowScaleAfterKey"/>), so the options panel refuses it as a binding.
    /// </summary>
    public static bool IsWindowScalePair(string key, bool ctrl) => ctrl && WindowScaleAfterKey(key, 100) >= 0;

    /// <summary>
    /// The scale tg's windows and the tooltips are drawn at on a screen <paramref name="screenHeight"/> pixels high: tgui's pixel sizes hold
    /// on a 1080-pixel-high screen and grow with taller ones (a 4K or Retina screen, where the client draws in physical pixels: 2x at 2160),
    /// never below 1, times <see cref="WindowScalePercent"/>.
    /// </summary>
    public float WindowScaleFor(float screenHeight)
        => Math.Max(1f, screenHeight / 1080f) * Math.Clamp(WindowScalePercent, MinWindowScale, MaxWindowScale) / 100f;

    /// <summary>The owner (2026-11-02): the chat window keeps its share of the screen at every height, also below 1080, unlike <see cref="WindowScaleFor"/>, and is drawn twice as large (tg's chat font is small for a first-person screen).</summary>
    public float ChatWindowScaleFor(float screenHeight)
        => screenHeight / 540f * Math.Clamp(ChatScalePercent, MinWindowScale, MaxWindowScale) / 100f;

    /// <summary>The dev windows' scale as a factor of their M1 size.</summary>
    public float DevUiScale => Math.Clamp(DevUiScalePercent, 50, 400) / 100f;

    public const float MinFov = 50f;
    public const float MaxFov = 110f;

    /// <summary>
    /// The options file's version (<c>options_version</c>): 9 since DV918's blob keys, 8 since the bottom slots' keys, 7 since the actions menu's keys (6 since slice 4E's keys, 5 since DV422, 4 since D315's
    /// minimap size, 3 since D157, 2 since D137). A file without it (or older) that still has a default that was changed since gets the new one: the
    /// eye height of D120 (1.2 m) or D137 (1.5 m) becomes D157's 1.3 m, the dev menu on F8 moves to the | key, the minimap's first size (100 per cent)
    /// becomes 200, quick equip on E moves to R and the action buttons on the plain digits to Shift and the digits (<see cref="UpgradeTo6"/>), the
    /// scoreboard on K moves to Caps Lock and K opens the actions menu, and V and Shift+V no longer open the backpack and the belt (<see cref="UpgradeTo7"/>), and the slot keys take the belt hotbar's keys (<see cref="UpgradeTo8"/>), and the blob keys get their defaults where nothing they clash with holds them (<see cref="UpgradeTo9"/>), and Classic TG's admin keys move from tg's plain F keys to Shift (<see cref="UpgradeTo11"/>).
    /// </summary>
    public const int FileVersion = 11;

    /// <summary>The version the file was read with (<see cref="FileVersion"/> when new).</summary>
    public int ReadVersion { get; private set; } = FileVersion;

    private bool _versionSeen;

    private bool IsOnly(PlayAction action, string key) => Bindings.KeysOf(action) is [var only] && only == key;

    // ui-overhaul.md section 10 (the slot keys beside the belt hotbar): in each layout the file has (the default one, and Classic TG's once chosen)
    // the N-th slot key takes the keys hotbar cell N (1 to 6) has after the older upgrades (CopyHotbarKeys), so a player's own number keys serve
    // whichever mode the server runs.
    private void UpgradeTo8()
    {
        CopyHotbarKeys(_defaultKeys);
        if (_classicKeys != null)
            CopyHotbarKeys(_classicKeys);
    }

    /// <summary>
    /// ui-overhaul.md section 10: the slot keys of <paramref name="bindings"/>, tg's bottom bar from the left (suit storage, ID, belt, back, left and
    /// right pocket), take the keys of hotbar cells 1 to 6 (the two share keys, <see cref="KeyBindings.SharesKeys"/>); cells 7 to 10 have no slot.
    /// </summary>
    public static void CopyHotbarKeys(KeyBindings bindings)
    {
        for (int n = 1; n <= SlotKeys.Count; n++)
            bindings.Claim(SlotKeys.ActionOf(n), bindings.KeysOf((PlayAction)((int)PlayAction.Hotbar1 + n - 1)).ToArray());
    }

    // A file older than FileVersion: the defaults it kept from then are today's.
    private void Upgrade()
    {
        if (!_versionSeen)
            ReadVersion = 1;
        if (ReadVersion >= FileVersion)
            return;
        if (ReadVersion < 2)
        {
            if (Math.Abs(EyeHeight - WorldScale.OldDefaultEyeHeight) < 0.001f)
                EyeHeight = WorldScale.DefaultEyeHeight;
            IReadOnlyList<string> menu = Bindings.KeysOf(PlayAction.DevMenu);
            if (menu.Count == 1 && menu[0] == "F8" && Bindings.ActionOf("Backslash") == null)
                Bindings.Set(PlayAction.DevMenu, "Backslash");
        }
        if (ReadVersion < 3 && Math.Abs(EyeHeight - WorldScale.D137EyeHeight) < 0.001f)
            EyeHeight = WorldScale.DefaultEyeHeight;
        if (ReadVersion < 4 && MinimapSizePercent == 100)
            MinimapSizePercent = 200; // D315: the default the owner raised
        if (ReadVersion < 5)
        {
            // DV422: the level keys move from PageUp and PageDown to Space and Ctrl (Space leaves hold throw mode), pulling to H
            if (IsOnly(PlayAction.MoveUpLevel, "Pageup") && (IsOnly(PlayAction.HoldThrow, "Space") || Bindings.ActionOf("Space") == null))
                Bindings.Claim(PlayAction.MoveUpLevel, "Space");
            if (IsOnly(PlayAction.MoveDownLevel, "Pagedown") && Bindings.ActionOf("Ctrl") == null)
                Bindings.Set(PlayAction.MoveDownLevel, "Ctrl");
            if (Bindings.KeysOf(PlayAction.Pull).Count == 0 && Bindings.Has(PlayAction.StopPulling, "H"))
                Bindings.Claim(PlayAction.Pull, "H");
        }
        if (ReadVersion < 6)
            UpgradeTo6();
        if (ReadVersion < 7)
            UpgradeTo7();
        if (ReadVersion < 8)
            UpgradeTo8();
        if (ReadVersion < 9)
            UpgradeTo9();
        if (ReadVersion < 10)
            UpgradeTo10();
        if (ReadVersion < 11)
            UpgradeTo11();
        ReadVersion = FileVersion;
    }

    // DV918: a file from before the blob keys names none of them, and its lines took from them the keys of the actions they do not share keys with
    // (a file before version 6 has the action buttons on the digits, which UpgradeTo6 moves away again): each blob key gets back those of its default
    // keys that no action it clashes with holds now (pull on H keeps H). Each saved layout (the default, Classic TG's and SS14's) gets its own preset's.
    private void UpgradeTo9()
    {
        RestoreBlobKeys(_defaultKeys, KeyBindings.Defaults());
        if (_classicKeys != null)
            RestoreBlobKeys(_classicKeys, KeyBindings.ClassicTg());
        if (_ss14Keys != null)
            RestoreBlobKeys(_ss14Keys, KeyBindings.Ss14());
    }

    private static void RestoreBlobKeys(KeyBindings bindings, KeyBindings stock) => RestoreNewKeys(bindings, stock, KeyBindings.IsBlob);

    // the actions a file from before them names none of: each gets back those of its preset's keys that no action it clashes with holds now
    private static void RestoreNewKeys(KeyBindings bindings, KeyBindings stock, Func<PlayAction, bool> which)
    {
        PlayAction[] all = KeyBindings.AllActions;
        foreach (PlayAction added in all.Where(which))
            bindings.Set(added, stock.KeysOf(added).Where(key => !all.Any(other => other != added && !KeyBindings.SharesKeys(added, other) && bindings.Has(other, key))).ToArray());
    }

    // D430: a file from before tg's keybinding datums names none of them; in Classic TG's layout each takes back the tg keys that no other action
    // holds there now (a key the player gave another action stays that action's)
    private void UpgradeTo10()
    {
        if (_classicKeys != null)
            RestoreNewKeys(_classicKeys, KeyBindings.ClassicTg(), action => TgKeybindings.Of(action) != null);
    }

    // DV1321: Classic TG's admin keys moved from tg's plain F keys to Shift and the F key: in Classic TG's layout an admin key still on its old
    // F key moves, and each port action whose Classic TG key is one of those F keys gets it back where nothing holds it now
    private void UpgradeTo11()
    {
        if (_classicKeys == null)
            return;
        var freed = new HashSet<string>();
        foreach (TgKeybinding kb in TgKeybindings.All.Where(kb => kb.Category == "ADMIN" && kb.ClassicKeys.Length > 0))
        {
            string[] old = kb.ClassicKeys.Select(key => key.Replace("Shift_", "")).ToArray();
            if (!_classicKeys.KeysOf(kb.Action).SequenceEqual(old))
                continue;
            _classicKeys.Set(kb.Action, kb.ClassicKeys.Where(key => _classicKeys.ActionOf(key) == null).ToArray());
            freed.UnionWith(old);
        }
        KeyBindings stock = KeyBindings.ClassicTg();
        foreach (PlayAction action in KeyBindings.AllActions)
        {
            string[] back = stock.KeysOf(action).Where(key => freed.Contains(key) && _classicKeys.ActionOf(key) == null).ToArray();
            if (back.Length > 0)
                _classicKeys.Set(action, _classicKeys.KeysOf(action).Concat(back).ToArray());
        }
    }

    // ui-overhaul.md section 15: the scoreboard moves from K to Caps Lock when the file kept the old default and Caps Lock is free, and K then opens
    // the actions menu (the file's scoreboard line took K from the menu's default) when nothing else has it; the open-backpack and open-belt keys
    // lose V and Shift+V where the file kept those defaults (the inventory key does the same).
    private void UpgradeTo7()
    {
        if (IsOnly(PlayAction.Scoreboard, "K") && Bindings.ActionOf("Capslock") == null)
            Bindings.Set(PlayAction.Scoreboard, "Capslock");
        if (Bindings.KeysOf(PlayAction.ActionsMenu).Count == 0 && Bindings.ActionOf("K") == null)
            Bindings.Set(PlayAction.ActionsMenu, "K");
        if (IsOnly(PlayAction.OpenBackpack, "V"))
            Bindings.Set(PlayAction.OpenBackpack);
        if (IsOnly(PlayAction.OpenBelt, "Shift_V"))
            Bindings.Set(PlayAction.OpenBelt);
    }

    // Slice 4E: quick equip moves from E to R (E is world interact) when the file kept the old default and R is free; and a file from before
    // ui-overhaul.md section 10 that still has the action buttons on the plain digits gets them on Shift and the digits, and the number row back
    // for the hotbar (its digits were taken from the hotbar by those lines, so the belt cells had only the keypad; UpgradeTo8 gives the slot keys
    // the same).
    private void UpgradeTo6()
    {
        if (IsOnly(PlayAction.QuickEquip, "E") && Bindings.ActionOf("R") == null)
        {
            Bindings.Set(PlayAction.QuickEquip, "R");
            Bindings.Claim(PlayAction.WorldInteract, "E");
        }
        for (int n = 1; n <= 9; n++)
        {
            var button = (PlayAction)((int)PlayAction.ActionButton1 + n - 1);
            string digit = "Key" + n, pad = "Kp" + n, shifted = "Shift_Key" + n;
            IReadOnlyList<string> keys = Bindings.KeysOf(button);
            if (keys.SequenceEqual(new[] { digit }) || keys.SequenceEqual(new[] { digit, pad }))
                Bindings.Set(button, Bindings.ActionOf(shifted) == null ? new[] { shifted } : Array.Empty<string>());
        }
        for (int n = 1; n <= 10; n++)
        {
            var cell = (PlayAction)((int)PlayAction.Hotbar1 + n - 1);
            var keys = new List<string>(Bindings.KeysOf(cell));
            foreach (string key in new[] { "Kp" + n % 10, "Key" + n % 10 })
            {
                if (Bindings.FreeFor(cell, key) && !keys.Contains(key))
                    keys.Insert(0, key);
            }
            Bindings.Set(cell, keys.ToArray());
        }
    }

    /// <summary>The file's text.</summary>
    public string ToText()
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append("# Anomaly Station client options (docs/ai/specs/apps.md section 2); edit here or in the options panel (F10 by default)\n");
        sb.Append("options_version=").Append(FileVersion.ToString(c)).Append('\n');
        // DV720: the preset in use, no line for the default (Parse applies it after the bind.* lines, wherever it stands)
        if (ControlPreset != ControlPreset.Default)
            sb.Append("control_preset=").Append(ControlPresetId(ControlPreset)).Append('\n');
        if (_walkHoldByHand)
            sb.Append("walk_key=").Append(_walkHold ? "hold" : "toggle").Append('\n'); // DV871: written once set by hand, else it follows the preset
        if (FreeCursorHold)
            sb.Append("free_cursor=hold\n"); // DV721: no line for the default, toggle
        // DV723, DV724: written once the player set them by hand; otherwise they follow the preset
        if (_useInHandByHand)
            sb.Append("use_in_hand=").Append(_useInHand ? "self" : "item").Append('\n');
        if (_interactToSitByHand)
            sb.Append("interact_to_sit=").Append(_interactToSit ? "true" : "false").Append('\n');
        sb.Append("head_bob=").Append(HeadBob ? "true" : "false").Append('\n');
        sb.Append("show_stats=").Append(ShowStats ? "true" : "false").Append('\n');
        sb.Append("minimap=").Append(Minimap ? "true" : "false").Append('\n');
        sb.Append("minimap_zoom=").Append(MinimapZoomPercent.ToString(c)).Append('\n');
        sb.Append("minimap_size=").Append(MinimapSizePercent.ToString(c)).Append('\n');
        sb.Append("minimap_text=").Append(MinimapTextPercent.ToString(c)).Append('\n');
        sb.Append("highlight_tile=").Append(HighlightTile ? "true" : "false").Append('\n');
        sb.Append("highlight_thing=").Append(HighlightThing ? "true" : "false").Append('\n');
        sb.Append("port_status=").Append(PortStatus ? "true" : "false").Append('\n');
        sb.Append("third_person_fov=").Append(ThirdPersonFov ? "true" : "false").Append('\n');
        sb.Append("aim_facing=").Append(AimFacingSeconds.ToString("0.##", c)).Append('\n');
        sb.Append("orbit_offset=").Append(OrbitOffset.X.ToString("0.###", c)).Append(',').Append(OrbitOffset.Y.ToString("0.###", c)).Append(',')
            .Append(OrbitOffset.Z.ToString("0.###", c)).Append('\n');
        sb.Append("orbit_min_distance=").Append(OrbitMinDistance.ToString("0.###", c)).Append('\n');
        sb.Append("orbit_max_distance=").Append(OrbitMaxDistance.ToString("0.###", c)).Append('\n');
        sb.Append("camera_shake=").Append(CameraShake ? "true" : "false").Append('\n');
        sb.Append("reduce_screen_effects=").Append(ReduceScreenEffects ? "true" : "false").Append('\n');
        sb.Append("zero_g_bob=").Append(ZeroGLevelId(ZeroGBob)).Append('\n');
        sb.Append("zero_g_roll=").Append(ZeroGLevelId(ZeroGRoll)).Append('\n');
        sb.Append("colorblind=").Append(ColorblindId(Colorblind)).Append('\n');
        sb.Append("fullscreen_strength=").Append(FullscreenStrengthPercent.ToString(c)).Append('\n');
        sb.Append("zone_labels=").Append(ZoneLabels ? "true" : "false").Append('\n');
        sb.Append("hatch_cues=").Append(HatchCues ? "true" : "false").Append('\n');
        sb.Append("block_windows=").Append(BlockWindows ? "true" : "false").Append('\n');
        sb.Append("ui_scale=").Append(UiScalePercent.ToString(c)).Append('\n');
        sb.Append("hud_bar_scale=").Append(BarScalePercent.ToString(c)).Append('\n');
        sb.Append("hud_actions_scale=").Append(ActionsScalePercent.ToString(c)).Append('\n');
        sb.Append("hud_status_scale=").Append(VitalsScalePercent.ToString(c)).Append('\n');
        sb.Append("hud_buttons_scale=").Append(CornerScalePercent.ToString(c)).Append('\n');
        sb.Append("hud_effects_scale=").Append(AlertsScalePercent.ToString(c)).Append('\n');
        sb.Append("hud_stats_scale=").Append(StatsScalePercent.ToString(c)).Append('\n');
        sb.Append("hud_tooltip_scale=").Append(TipScalePercent.ToString(c)).Append('\n');
        sb.Append("window_scale=").Append(WindowScalePercent.ToString(c)).Append('\n');
        if (Theme != UiTheme.Classic)
            sb.Append("ui_theme=").Append(InterfaceColors.IdOf(Theme)).Append('\n'); // DV740: the default writes no line
        sb.Append("chat_scale=").Append(ChatScalePercent.ToString(c)).Append('\n');
        sb.Append("chat_lines_scale=").Append(ChatLinesScalePercent.ToString(c)).Append('\n');
        sb.Append("window_opacity=").Append(WindowOpacityPercent.ToString(c)).Append('\n');
        sb.Append("chat_opacity=").Append(ChatOpacityPercent.ToString(c)).Append('\n');
        sb.Append("hud_text_opacity=").Append(HudTextOpacityPercent.ToString(c)).Append('\n');
        sb.Append("radial_opacity=").Append(RadialOpacityPercent.ToString(c)).Append('\n');
        sb.Append("radial_scale=").Append(RadialScalePercent.ToString(c)).Append('\n');
        sb.Append("hints=").Append(Hints.ToString().ToLowerInvariant()).Append('\n');
        sb.Append("crosshair_hints=").Append(CrosshairHints ? "true" : "false").Append('\n');
        sb.Append("held_strip=").Append(HeldStrip ? "true" : "false").Append('\n');
        sb.Append("hint_keys=").Append(HintKeys ? "true" : "false").Append('\n');
        sb.Append("hint_text_only=").Append(HintTextOnly ? "true" : "false").Append('\n');
        sb.Append("hint_opacity=").Append(HintOpacityPercent.ToString(c)).Append('\n');
        sb.Append("master_volume=").Append(MasterVolumePercent.ToString(c)).Append('\n');
        sb.Append("effects_volume=").Append(EffectsVolumePercent.ToString(c)).Append('\n');
        sb.Append("music_volume=").Append(MusicVolumePercent.ToString(c)).Append('\n');
        sb.Append("interface_volume=").Append(InterfaceVolumePercent.ToString(c)).Append('\n');
        sb.Append("ambience_volume=").Append(AmbienceVolumePercent.ToString(c)).Append('\n');
        sb.Append("ship_hum_volume=").Append(ShipHumVolumePercent.ToString(c)).Append('\n');
        sb.Append("ooc_ping_volume=").Append(OocPingVolumePercent.ToString(c)).Append('\n');
        sb.Append("achievement_sound=").Append(AchievementSound).Append('\n');
        sb.Append("output_device=").Append(OutputDevice).Append('\n');
        sb.Append("input_device=").Append(InputDevice).Append('\n');
        sb.Append("reverb=").Append(Reverb ? "true" : "false").Append('\n');
        sb.Append("text_to_speech=").Append(TextToSpeech ? "true" : "false").Append('\n');
        sb.Append("speech_volume=").Append(SpeechVolumePercent.ToString(c)).Append('\n');
        sb.Append("speech_to_text=").Append(SpeechToText ? "true" : "false").Append('\n');
        sb.Append("speech_languages=").Append(string.Join(',', SpeechLanguageCodes)).Append('\n');
        sb.Append("speech_to_text_language=").Append(SpeechToTextLanguage).Append('\n');
        sb.Append("chat_translation=").Append(ChatTranslation ? "true" : "false").Append('\n');
        sb.Append("chat_translation_language=").Append(ChatTranslationLanguage).Append('\n');
        sb.Append("radio_speech=").Append(RadioSpeech.ToString().ToLowerInvariant()).Append('\n');
        sb.Append("radio_speech_volume=").Append(RadioSpeechVolumePercent.ToString(c)).Append('\n');
        sb.Append("hear_own_radio=").Append(HearOwnRadio ? "true" : "false").Append('\n');
        sb.Append("tonemap=").Append(Tonemap.ToString(c)).Append('\n');
        sb.Append("saturation=").Append(SaturationPercent.ToString(c)).Append('\n');
        sb.Append("contrast=").Append(ContrastPercent.ToString(c)).Append('\n');
        sb.Append("split_tone=").Append(SplitTonePercent.ToString(c)).Append('\n');
        sb.Append("fog=").Append(FogTiles.ToString(c)).Append('\n');
        sb.Append("grain=").Append(GrainPercent.ToString(c)).Append('\n');
        sb.Append("vignette=").Append(VignettePercent.ToString(c)).Append('\n');
        sb.Append("bloom=").Append(BloomPercent.ToString(c)).Append('\n');
        sb.Append("bloom_threshold=").Append(BloomThresholdPercent.ToString(c)).Append('\n');
        sb.Append("outline=").Append(OutlineWidth.ToString(c)).Append('\n');
        sb.Append("outline_strength=").Append(OutlinePercent.ToString(c)).Append('\n');
        sb.Append("dev_ui_scale=").Append(DevUiScalePercent.ToString(c)).Append('\n');
        sb.Append("crosshair_scale=").Append(CrosshairScalePercent.ToString(c)).Append('\n');
        sb.Append("fov=").Append(FovDegrees.ToString("0.#", c)).Append('\n');
        sb.Append("fullscreen_resolution=").Append(FullscreenResolution.Width > 0 ? FullscreenResolution.Width.ToString(c) + "," + FullscreenResolution.Height.ToString(c) : "native").Append('\n');
        sb.Append("quality=").Append(Quality).Append('\n');
        if (Quality == RenderPreset.CustomName)
            foreach (GraphicsSetting setting in GraphicsSetting.All)
                sb.Append("gfx.").Append(setting.Id).Append('=').Append(setting.Get(CustomGraphics).ToString(c)).Append('\n');
        sb.Append("eye_height=").Append(EyeHeight.ToString("0.##", c)).Append('\n');
        sb.Append("item_scale=").Append(ItemScale.ToString("0.##", c)).Append('\n');
        sb.Append("mouse_sensitivity=").Append(MouseSensitivity.ToString("0.#####", c)).Append('\n');
        Dev.AppendTo(sb);
        Hud.AppendTo(sb);
        Highlights.AppendTo(sb);
        Guidebook.AppendTo(sb);
        if (WindowScreen.Width > 0 && WindowScreen.Height > 0)
            sb.Append("window_screen=").Append(WindowScreen.Width.ToString(c)).Append(',').Append(WindowScreen.Height.ToString(c)).Append('\n');
        foreach (KeyValuePair<string, (int X, int Y)> window in WindowPositions.OrderBy(w => w.Key, StringComparer.Ordinal))
            sb.Append("window.").Append(window.Key).Append('=').Append(window.Value.X.ToString(c)).Append(',').Append(window.Value.Y.ToString(c)).Append('\n');
        foreach (KeyValuePair<string, (int Width, int Height)> window in WindowSizes.OrderBy(w => w.Key, StringComparer.Ordinal))
            sb.Append("window_size.").Append(window.Key).Append('=').Append(window.Value.Width.ToString(c)).Append(',').Append(window.Value.Height.ToString(c)).Append('\n');
        foreach (KeyValuePair<string, int> window in WindowScales.OrderBy(w => w.Key, StringComparer.Ordinal))
            sb.Append("window_scale.").Append(window.Key).Append('=').Append(window.Value.ToString(c)).Append('\n');
        if (GroupsOpen.Count > 0)
            sb.Append("settings_groups=").Append(string.Join(',', GroupsOpen.OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => (g.Value ? "+" : "-") + g.Key))).Append('\n');
        foreach (PlayAction action in KeyBindings.AllActions)
            sb.Append("bind.").Append(KeyBindings.IdOf(action)).Append('=').Append(string.Join(',', _defaultKeys.KeysOf(action))).Append('\n');
        if (_classicKeys != null) // DV720: Classic TG's layout, once it was chosen
            foreach (PlayAction action in KeyBindings.AllActions)
                sb.Append("classic_tg_bind.").Append(KeyBindings.IdOf(action)).Append('=').Append(string.Join(',', _classicKeys.KeysOf(action))).Append('\n');
        if (_ss14Keys != null) // DV871: the SS14 faithful layout, once it was chosen
            foreach (PlayAction action in KeyBindings.AllActions)
                sb.Append("ss14_bind.").Append(KeyBindings.IdOf(action)).Append('=').Append(string.Join(',', _ss14Keys.KeysOf(action))).Append('\n');
        return sb.ToString();
    }

    /// <summary>Reads a file's text over the defaults; a line that is not understood is added to <paramref name="errors"/> (when given) and skipped.</summary>
    public static PlayOptions Parse(string text, List<string> errors = null)
    {
        var options = new PlayOptions();
        if (string.IsNullOrEmpty(text))
            return options;
        string presetLine = null, preset = null;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;
            int equals = line.IndexOf('=');
            if (equals <= 0)
            {
                errors?.Add($"'{line}': expected name=value");
                continue;
            }
            string key = line.Substring(0, equals).Trim();
            string value = line.Substring(equals + 1).Trim();
            if (key == "control_preset")
                (presetLine, preset) = (line, value); // DV720: last, so the bind.* lines and their upgrade are the default layout's wherever it stands
            else if (!options.TrySet(key, value, out string problem))
                errors?.Add($"'{line}': {problem}");
        }
        if (!options._chatOpacityRead)
            options.ChatOpacityPercent = options.WindowOpacityPercent; // chat.md 7.1: the chat keeps the opacity it had before its own option
        options.Upgrade();
        if (preset != null && !options.TrySet("control_preset", preset, out string presetProblem))
            errors?.Add($"'{presetLine}': {presetProblem}");
        return options;
    }

    /// <summary>Sets one option by its file name (also the <c>--bind=ID=KEY</c> and <c>--option=NAME=VALUE</c> forms); false with the problem when the name or value is wrong.</summary>
    public bool TrySet(string name, string value, out string problem)
    {
        problem = null;
        var c = CultureInfo.InvariantCulture;
        switch (name)
        {
            case "options_version":
                if (int.TryParse(value, NumberStyles.Integer, c, out int version) && version >= 1)
                {
                    ReadVersion = version;
                    _versionSeen = true;
                    return true;
                }
                problem = "expected a version number";
                return false;
            case "head_bob":
                return TryBool(value, v => HeadBob = v, out problem);
            case "player_names":
                return true; // retired: tg draws no names over heads; the dev menu's admin toggle took its place (D443)
            case "show_stats":
                return TryBool(value, v => ShowStats = v, out problem);
            case "minimap":
                return TryBool(value, v => Minimap = v, out problem);
            case "minimap_zoom":
                if (int.TryParse(value, NumberStyles.None, c, out int minimapZoom) && minimapZoom >= 100 && minimapZoom <= 800)
                {
                    MinimapZoomPercent = minimapZoom;
                    return true;
                }
                problem = "expected 100 to 800";
                return false;
            case "minimap_size":
                if (int.TryParse(value, NumberStyles.None, c, out int minimapSize) && minimapSize >= 50 && minimapSize <= 300)
                {
                    MinimapSizePercent = minimapSize;
                    return true;
                }
                problem = "expected 50 to 300";
                return false;
            case "minimap_text":
                if (int.TryParse(value, NumberStyles.None, c, out int minimapText) && minimapText >= 50 && minimapText <= 400)
                {
                    MinimapTextPercent = minimapText;
                    return true;
                }
                problem = "expected 50 to 400";
                return false;
            case "highlight_tile":
                return TryBool(value, v => HighlightTile = v, out problem);
            case "highlight_thing":
                return TryBool(value, v => HighlightThing = v, out problem);
            case "port_status":
                return TryBool(value, v => PortStatus = v, out problem);
            case "third_person_fov":
                return TryBool(value, v => ThirdPersonFov = v, out problem);
            case "aim_facing":
                if (float.TryParse(value, NumberStyles.Float, c, out float aimFacing) && aimFacing >= 0f && aimFacing <= MaxAimFacingSeconds)
                {
                    AimFacingSeconds = aimFacing;
                    return true;
                }
                problem = "expected seconds from 0 to 5";
                return false;
            case "orbit_offset":
            {
                string[] parts = value.Split(',');
                var xyz = new float[3];
                if (parts.Length == 3 && Enumerable.Range(0, 3).All(i => float.TryParse(parts[i].Trim(), NumberStyles.Float, c, out xyz[i]) && Math.Abs(xyz[i]) <= MaxOrbitOffset))
                {
                    OrbitOffset = (xyz[0], xyz[1], xyz[2]);
                    return true;
                }
                problem = "expected x,y,z metres from -3 to 3";
                return false;
            }
            case "orbit_min_distance":
                return TryMetres(value, v => OrbitMinDistance = v, out problem);
            case "orbit_max_distance":
                return TryMetres(value, v => OrbitMaxDistance = v, out problem);
            case "camera_shake":
                return TryBool(value, v => CameraShake = v, out problem);
            case "reduce_screen_effects":
                return TryBool(value, v => ReduceScreenEffects = v, out problem);
            case "zero_g_bob":
                return TryZeroGLevel(value, v => ZeroGBob = v, out problem);
            case "zero_g_roll":
                return TryZeroGLevel(value, v => ZeroGRoll = v, out problem);
            case "zone_labels":
                return TryBool(value, v => ZoneLabels = v, out problem);
            case "hints":
                if (Enum.TryParse(value, true, out HintMode hints) && Enum.IsDefined(hints) && !char.IsAsciiDigit(value[0]))
                {
                    Hints = hints;
                    return true;
                }
                problem = "expected off, classic, basic or all";
                return false;
            case "crosshair_hints":
                return TryBool(value, v => CrosshairHints = v, out problem);
            case "held_strip":
                return TryBool(value, v => HeldStrip = v, out problem);
            case "hint_keys":
                return TryBool(value, v => HintKeys = v, out problem);
            case "hint_text_only":
                return TryBool(value, v => HintTextOnly = v, out problem);
            case "hint_opacity":
                return TryRange(value, 10, 100, v => HintOpacityPercent = v, out problem);
            case "hint_scale":
                return true; // an earlier build's own size for the prompt beside the crosshair, which the tooltip's scale sizes: an older file's line is ignored
            case "hatch_cues":
                return TryBool(value, v => HatchCues = v, out problem);
            case "block_windows":
                return TryBool(value, v => BlockWindows = v, out problem);
            case "colorblind":
                if (TryParseColorblind(value, out ColorblindMode mode))
                {
                    Colorblind = mode;
                    return true;
                }
                problem = "expected off, red_green, blue_yellow or mono";
                return false;
            case "fullscreen_strength":
                if (int.TryParse(value, NumberStyles.None, c, out int strength) && strength <= 100)
                {
                    FullscreenStrengthPercent = strength;
                    return true;
                }
                problem = "expected 0 to 100";
                return false;
            case "ui_scale":
                if (int.TryParse(value, NumberStyles.None, c, out int scale) && scale >= MinUiScale && scale <= MaxUiScale)
                {
                    UiScalePercent = scale;
                    return true;
                }
                problem = "expected 50 to 300";
                return false;
            case "hud_bar_scale" or "hud_actions_scale" or "hud_status_scale" or "hud_buttons_scale" or "hud_effects_scale" or "hud_tooltip_scale" or "hud_stats_scale":
                if (int.TryParse(value, NumberStyles.None, c, out int part) && part >= MinPartScale && part <= MaxPartScale)
                {
                    switch (name)
                    {
                        case "hud_bar_scale": BarScalePercent = part; break;
                        case "hud_actions_scale": ActionsScalePercent = part; break;
                        case "hud_status_scale": VitalsScalePercent = part; break;
                        case "hud_buttons_scale": CornerScalePercent = part; break;
                        case "hud_stats_scale": StatsScalePercent = part; break;
                        case "hud_effects_scale": AlertsScalePercent = part; break;
                        default: TipScalePercent = part; break;
                    }
                    return true;
                }
                problem = $"expected {MinPartScale} to {MaxPartScale}";
                return false;
            case "window_scale":
                if (int.TryParse(value, NumberStyles.None, c, out int windowScale) && windowScale >= MinWindowScale && windowScale <= MaxWindowScale)
                {
                    WindowScalePercent = windowScale;
                    return true;
                }
                problem = $"expected {MinWindowScale} to {MaxWindowScale}";
                return false;
            case "ui_theme":
                foreach (UiTheme theme in Enum.GetValues<UiTheme>())
                {
                    if (InterfaceColors.IdOf(theme) == value)
                    {
                        Theme = theme;
                        return true;
                    }
                }
                problem = "expected one of " + string.Join(", ", Enum.GetValues<UiTheme>().Select(InterfaceColors.IdOf));
                return false;
            case "chat_scale":
                if (int.TryParse(value, NumberStyles.None, c, out int chatScale) && chatScale >= MinWindowScale && chatScale <= MaxWindowScale)
                {
                    ChatScalePercent = chatScale;
                    return true;
                }
                problem = $"expected {MinWindowScale} to {MaxWindowScale}";
                return false;
            case "chat_lines_scale":
                if (int.TryParse(value, NumberStyles.None, c, out int chatLinesScale) && chatLinesScale >= MinChatLinesScale && chatLinesScale <= MaxChatLinesScale)
                {
                    ChatLinesScalePercent = chatLinesScale;
                    return true;
                }
                problem = $"expected {MinChatLinesScale} to {MaxChatLinesScale}";
                return false;
            case "hud_text_opacity":
                if (int.TryParse(value, NumberStyles.None, c, out int textOpacity) && textOpacity >= 10 && textOpacity <= 100)
                {
                    HudTextOpacityPercent = textOpacity;
                    return true;
                }
                problem = "expected 10 to 100";
                return false;
            case "window_opacity":
                if (int.TryParse(value, NumberStyles.None, c, out int opacity) && opacity >= 10 && opacity <= 100)
                {
                    WindowOpacityPercent = opacity;
                    return true;
                }
                problem = "expected 10 to 100";
                return false;
            case "chat_opacity":
                return TryPercent(value, v => (ChatOpacityPercent, _chatOpacityRead) = (v, true), out problem);
            case "master_volume":
                return TryPercent(value, v => MasterVolumePercent = v, out problem);
            case "effects_volume":
                return TryPercent(value, v => EffectsVolumePercent = v, out problem);
            case "music_volume":
                return TryPercent(value, v => MusicVolumePercent = v, out problem);
            case "interface_volume":
                return TryPercent(value, v => InterfaceVolumePercent = v, out problem);
            case "ambience_volume":
                return TryPercent(value, v => AmbienceVolumePercent = v, out problem);
            case "ship_hum_volume":
                return TryPercent(value, v => ShipHumVolumePercent = v, out problem);
            case "ooc_ping_volume":
                return TryPercent(value, v => OocPingVolumePercent = v, out problem);
            case "achievement_sound":
                if (Array.IndexOf(Audio.AchievementSounds.Choices, value) >= 0)
                {
                    AchievementSound = value;
                    problem = null;
                    return true;
                }
                problem = "expected " + string.Join(", ", Audio.AchievementSounds.Choices);
                return false;
            case "output_device":
                (OutputDevice, problem) = (value.Length > 0 ? value : "Default", null);
                return true;
            case "input_device":
                (InputDevice, problem) = (value.Length > 0 ? value : "Default", null);
                return true;
            case "reverb":
                return TryBool(value, v => Reverb = v, out problem);
            case "text_to_speech":
                return TryBool(value, v => TextToSpeech = v, out problem);
            case "speech_volume":
                return TryPercent(value, v => SpeechVolumePercent = v, out problem);
            case "speech_to_text":
                return TryBool(value, v => SpeechToText = v, out problem);
            case "radio_speech":
                if (Enum.TryParse(value, true, out RadioSpeech radio) && Enum.IsDefined(radio))
                {
                    RadioSpeech = radio;
                    problem = null;
                    return true;
                }
                problem = "expected all, departmental or off";
                return false;
            case "radio_speech_volume":
                return TryPercent(value, v => RadioSpeechVolumePercent = v, out problem);
            case "hear_own_radio":
                return TryBool(value, v => HearOwnRadio = v, out problem);
            case "speech_voice":
            case "speech_pitch":
                problem = null;
                return true; // D309's voice in Settings, moved to Character Setup (D311): an older file's lines are ignored
            case "chat_translation":
                return TryBool(value, v => ChatTranslation = v, out problem);
            case "chat_translation_language":
                if (Speech.ChatTranslation.IsTarget(value))
                {
                    ChatTranslationLanguage = value;
                    problem = null;
                    return true;
                }
                problem = "expected a translation language code";
                return false;
            case "speech_to_text_language":
                if (value.Length == 0 || Speech.SpeechLanguages.IsKnown(value))
                {
                    SpeechToTextLanguage = value;
                    problem = null;
                    return true;
                }
                problem = "expected a language code or nothing";
                return false;
            case "speech_languages":
            {
                string[] codes = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (codes.All(Speech.SpeechLanguages.IsKnown))
                {
                    SpeechLanguageCodes = codes.Distinct().ToList();
                    problem = null;
                    return true;
                }
                problem = "expected language codes separated by commas";
                return false;
            }
            case "retro_lines":
            case "retro_dither":
                problem = null;
                return true; // D297's retro look, removed (the owner, 2026-10-31): an older file's lines are ignored
            case "tonemap":
                return TryChoice(value, PostLook.Tonemaps.Select(x => x.Value), v => Tonemap = v, out problem);
            case "saturation":
                return TryRange(value, 0, 200, v => SaturationPercent = v, out problem);
            case "contrast":
                return TryRange(value, 50, 150, v => ContrastPercent = v, out problem);
            case "split_tone":
                return TryPercent(value, v => SplitTonePercent = v, out problem);
            case "fog":
                return TryChoice(value, PostLook.Fogs.Select(x => x.Tiles), v => FogTiles = v, out problem);
            case "grain":
                return TryPercent(value, v => GrainPercent = v, out problem);
            case "vignette":
                return TryPercent(value, v => VignettePercent = v, out problem);
            case "bloom":
                return TryRange(value, 0, 300, v => BloomPercent = v, out problem);
            case "bloom_threshold":
                return TryChoice(value, PostLook.BloomThresholds.Select(x => x.Percent), v => BloomThresholdPercent = v, out problem);
            case "outline":
                return TryChoice(value, PostLook.Outlines.Select(x => x.Width), v => OutlineWidth = v, out problem);
            case "outline_strength":
                return TryPercent(value, v => OutlinePercent = v, out problem);
            case "radial_scale":
                if (int.TryParse(value, NumberStyles.None, c, out int radialScale) && radialScale >= 50 && radialScale <= 200)
                {
                    RadialScalePercent = radialScale;
                    return true;
                }
                problem = "expected 50 to 200";
                return false;
            case "radial_opacity":
                if (int.TryParse(value, NumberStyles.None, c, out int radialOpacity) && radialOpacity >= 10 && radialOpacity <= 100)
                {
                    RadialOpacityPercent = radialOpacity;
                    return true;
                }
                problem = "expected 10 to 100";
                return false;
            case "settings_groups":
                // read tolerantly: a word that is not +id or -id is skipped, so a hand edit never costs the rest of the file
                GroupsOpen.Clear();
                foreach (string word in value.Split(',', StringSplitOptions.TrimEntries))
                {
                    if (word.Length > 1 && word[0] is '+' or '-' && word.Skip(1).All(ch => ch is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '.'))
                        GroupsOpen[word.Substring(1)] = word[0] == '+';
                }
                return true;
            case "window_screen":
                string[] screen = value.Split(',');
                if (screen.Length == 2 && int.TryParse(screen[0].Trim(), NumberStyles.None, c, out int screenW) && int.TryParse(screen[1].Trim(), NumberStyles.None, c, out int screenH)
                    && screenW is >= 100 and <= 20000 && screenH is >= 100 and <= 20000)
                {
                    WindowScreen = (screenW, screenH);
                    return true;
                }
                problem = "expected w,h in pixels";
                return false;
            case "crosshair_scale":
                if (int.TryParse(value, NumberStyles.None, c, out int crosshairScale) && crosshairScale >= 50 && crosshairScale <= 400)
                {
                    CrosshairScalePercent = crosshairScale;
                    return true;
                }
                problem = "expected 50 to 400";
                return false;
            case "dev_ui_scale":
                if (int.TryParse(value, NumberStyles.None, c, out int devScale) && devScale >= 50 && devScale <= 400)
                {
                    DevUiScalePercent = devScale;
                    return true;
                }
                problem = "expected 50 to 400";
                return false;
            case "fov":
                if (float.TryParse(value, NumberStyles.Float, c, out float fov) && fov >= MinFov && fov <= MaxFov)
                {
                    FovDegrees = fov;
                    return true;
                }
                problem = $"expected {MinFov} to {MaxFov}";
                return false;
            case "fullscreen_resolution":
                if (string.Equals(value, "native", StringComparison.OrdinalIgnoreCase))
                {
                    FullscreenResolution = (0, 0);
                    return true;
                }
                string[] resolution = value.Split(',');
                if (resolution.Length == 2 && int.TryParse(resolution[0].Trim(), NumberStyles.None, c, out int resolutionW) && int.TryParse(resolution[1].Trim(), NumberStyles.None, c, out int resolutionH)
                    && resolutionW is >= 320 and <= 20000 && resolutionH is >= 200 and <= 20000)
                {
                    FullscreenResolution = (resolutionW, resolutionH);
                    return true;
                }
                problem = "expected native or w,h in pixels";
                return false;
            case "quality":
                if (RenderPreset.TryParse(value, out RenderPreset preset))
                {
                    Quality = preset.Name;
                    return true;
                }
                if (string.Equals(value, RenderPreset.CustomName, StringComparison.OrdinalIgnoreCase))
                {
                    Quality = RenderPreset.CustomName;
                    return true;
                }
                problem = "expected low, medium, high, max or custom";
                return false;
            case "shadowed_lights":
                // D168's override, before D288's settings: "preset" kept the preset's number, a number is the lamps-with-shadows setting now
                if (string.Equals(value, "preset", StringComparison.OrdinalIgnoreCase))
                    return true;
                return TrySet("gfx.shadowed_lights", value, out problem);
            case "wall_height":
                return true; // the owner (2026-11-20, D119 revised): the wall height is the server's (MapGrid, protocol 91); an old file's line is ignored
            case "eye_height":
                if (WorldScale.TryParseEyeHeight(value, out float eyeHeight))
                {
                    EyeHeight = eyeHeight;
                    return true;
                }
                problem = $"expected metres from {WorldScale.MinEyeHeight} to {WorldScale.MaxEyeHeight}";
                return false;
            case "item_scale":
                if (WorldScale.TryParseItemScale(value, out float itemScale))
                {
                    ItemScale = itemScale;
                    return true;
                }
                problem = $"expected a scale from {WorldScale.MinItemScale} to {WorldScale.MaxItemScale}";
                return false;
            case "control_preset":
                foreach (ControlPreset choice in Enum.GetValues<ControlPreset>())
                {
                    if (ControlPresetId(choice) == value)
                    {
                        LoadControlPreset(choice);
                        return true;
                    }
                }
                problem = "expected default, classic_tg or ss14";
                return false;
            case "interact_to_sit":
                if (value is "true" or "false")
                {
                    InteractToSit = value == "true";
                    return true;
                }
                problem = "expected true or false";
                return false;
            case "use_in_hand":
                if (value is "item" or "self")
                {
                    UseInHandOnSelf = value == "self";
                    return true;
                }
                problem = "expected item or self";
                return false;
            case "walk_key":
                if (value is "toggle" or "hold")
                {
                    WalkHold = value == "hold";
                    return true;
                }
                problem = "expected toggle or hold";
                return false;
            case "free_cursor":
                if (value is "toggle" or "hold")
                {
                    FreeCursorHold = value == "hold";
                    return true;
                }
                problem = "expected toggle or hold";
                return false;
            case "mouse_sensitivity":
                if (float.TryParse(value, NumberStyles.Float, c, out float sensitivity) && sensitivity > 0.0002f && sensitivity < 0.05f)
                {
                    MouseSensitivity = sensitivity;
                    return true;
                }
                problem = "expected a number from 0.0002 to 0.05";
                return false;
        }
        if (name.StartsWith("bind.", StringComparison.Ordinal))
            return TrySetBinding(name.Substring(5), value, out problem);
        if (name.StartsWith("classic_tg_bind.", StringComparison.Ordinal)) // DV720
            return TrySetBinding(name.Substring(16), value, out problem, _classicKeys ??= KeyBindings.ClassicTg());
        if (name.StartsWith("ss14_bind.", StringComparison.Ordinal)) // DV871
            return TrySetBinding(name.Substring(10), value, out problem, _ss14Keys ??= KeyBindings.Ss14());
        if (name.StartsWith("dev.", StringComparison.Ordinal))
            return Dev.TrySet(name.Substring(4), value, out problem);
        if (name.StartsWith("hud.", StringComparison.Ordinal))
            return Hud.TrySet(name.Substring(4), value, out problem);
        if (name.StartsWith("guidebook.", StringComparison.Ordinal))
            return Guidebook.TrySet(name.Substring(10), value, out problem);
        if (name.StartsWith("highlight.", StringComparison.Ordinal))
            return Highlights.TrySet(name.Substring(10), value, out problem);
        if (name.StartsWith("window.", StringComparison.Ordinal))
            return TrySetWindow(name.Substring(7), value, out problem);
        if (name.StartsWith("window_size.", StringComparison.Ordinal))
            return TrySetWindowSize(name.Substring(12), value, out problem);
        if (name.StartsWith("window_scale.", StringComparison.Ordinal))
            return TrySetWindowScale(name.Substring(13), value, out problem);
        if (name.StartsWith("gfx.", StringComparison.Ordinal) && GraphicsSetting.Find(name.Substring(4)) is GraphicsSetting setting)
        {
            if (int.TryParse(value, NumberStyles.None, c, out int choice) && setting.Offers(choice))
            {
                SetGraphics(setting, choice);
                return true;
            }
            problem = "expected one of " + string.Join(", ", setting.Choices.Select(ch => ch.Value.ToString(c)));
            return false;
        }
        problem = "unknown option";
        return false;
    }

    /// <summary>Sets the keys of an action from its id and a comma-separated list of key names.</summary>
    /// <summary>M5 slice 3: <c>window.NAME=x,y</c>, a tgui window kind's position (pixels, -10000 to 10000 each).</summary>
    public bool TrySetWindow(string name, string value, out string problem)
    {
        problem = null;
        if (!Anomaly.Client.Shared.Tgui.TguiWindows.IsValidName(name))
        {
            problem = "expected a window name of letters, digits and _";
            return false;
        }
        string[] parts = value.Split(',');
        var c = CultureInfo.InvariantCulture;
        if (parts.Length == 2 && int.TryParse(parts[0].Trim(), NumberStyles.Integer, c, out int x) && int.TryParse(parts[1].Trim(), NumberStyles.Integer, c, out int y)
            && Math.Abs(x) <= 10000 && Math.Abs(y) <= 10000)
        {
            WindowPositions[name] = (x, y);
            return true;
        }
        problem = "expected x,y in pixels";
        return false;
    }

    /// <summary><c>window_size.NAME=w,h</c>, a tgui window kind's size (pixels at 100 %, 100 to 10000 each).</summary>
    public bool TrySetWindowSize(string name, string value, out string problem)
    {
        problem = null;
        if (!Anomaly.Client.Shared.Tgui.TguiWindows.IsValidName(name))
        {
            problem = "expected a window name of letters, digits and _";
            return false;
        }
        string[] parts = value.Split(',');
        var c = CultureInfo.InvariantCulture;
        if (parts.Length == 2 && int.TryParse(parts[0].Trim(), NumberStyles.Integer, c, out int w) && int.TryParse(parts[1].Trim(), NumberStyles.Integer, c, out int h)
            && w is >= 100 and <= 10000 && h is >= 100 and <= 10000)
        {
            WindowSizes[name] = (w, h);
            return true;
        }
        problem = "expected w,h in pixels";
        return false;
    }

    /// <summary>D282: <c>window_scale.NAME=p</c>, a cell window's scale (percent, the windows' scale range).</summary>
    public bool TrySetWindowScale(string name, string value, out string problem)
    {
        problem = null;
        if (!Anomaly.Client.Shared.Tgui.TguiWindows.IsValidName(name))
        {
            problem = "expected a window name of letters, digits and _";
            return false;
        }
        if (int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent) && percent is >= MinWindowScale and <= MaxWindowScale)
        {
            WindowScales[name] = percent;
            return true;
        }
        problem = $"expected a percent from {MinWindowScale} to {MaxWindowScale}";
        return false;
    }

    public bool TrySetBinding(string id, string keys, out string problem) => TrySetBinding(id, keys, out problem, Bindings);

    private static bool TrySetBinding(string id, string keys, out string problem, KeyBindings bindings)
    {
        problem = null;
        PlayAction? action = KeyBindings.ActionOfId(id);
        if (action == null && KeyBindings.RetiredIds.Contains(id))
            return true; // an action the client no longer has: its keys stay free for today's actions
        if (action == null)
        {
            problem = "unknown action '" + id + "'";
            return false;
        }
        var list = new List<string>();
        foreach (string part in keys.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!KeyBindings.IsValidKeyName(part))
            {
                problem = "'" + part + "' is not a key name";
                return false;
            }
            list.Add(part);
        }
        bindings.Claim(action.Value, list.ToArray());
        return true;
    }

    /// <summary>The words of a palette in the file.</summary>
    public static string ColorblindId(ColorblindMode mode) => mode switch
    {
        ColorblindMode.RedGreen => "red_green",
        ColorblindMode.BlueYellow => "blue_yellow",
        ColorblindMode.Mono => "mono",
        _ => "off",
    };

    public static bool TryParseColorblind(string text, out ColorblindMode mode)
    {
        switch (text)
        {
            case "off": mode = ColorblindMode.Off; return true;
            case "red_green": mode = ColorblindMode.RedGreen; return true;
            case "blue_yellow": mode = ColorblindMode.BlueYellow; return true;
            case "mono": mode = ColorblindMode.Mono; return true;
        }
        mode = ColorblindMode.Off;
        return false;
    }

    /// <summary>A zero-gravity level's name in the file: off, reduced or on.</summary>
    public static string ZeroGLevelId(ZeroGLevel level) => level switch
    {
        ZeroGLevel.Off => "off",
        ZeroGLevel.Reduced => "reduced",
        _ => "on",
    };

    private static bool TryZeroGLevel(string value, Action<ZeroGLevel> set, out string problem)
    {
        problem = null;
        switch (value.ToLowerInvariant())
        {
            case "off":
            case "false":
                set(ZeroGLevel.Off);
                return true;
            case "reduced":
            case "half":
                set(ZeroGLevel.Reduced);
                return true;
            case "on":
            case "true":
                set(ZeroGLevel.On);
                return true;
            default:
                problem = "expected off, reduced or on";
                return false;
        }
    }

    private static bool TryMetres(string value, Action<float> set, out string problem)
    {
        problem = null;
        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float m) && m >= MinOrbitDistanceLimit && m <= MaxOrbitDistanceLimit)
        {
            set(m);
            return true;
        }
        problem = "expected metres from 0.5 to 30";
        return false;
    }

    private static bool TryPercent(string value, Action<int> set, out string problem) => TryRange(value, 0, 100, set, out problem);

    private static bool TryRange(string value, int min, int max, Action<int> set, out string problem)
    {
        problem = null;
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= min && n <= max)
        {
            set(n);
            return true;
        }
        problem = string.Create(CultureInfo.InvariantCulture, $"expected {min} to {max}");
        return false;
    }

    private static bool TryChoice(string value, IEnumerable<int> choices, Action<int> set, out string problem)
    {
        problem = null;
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && choices.Contains(n))
        {
            set(n);
            return true;
        }
        problem = "expected " + string.Join(", ", choices);
        return false;
    }

    private static bool TryBool(string value, Action<bool> set, out string problem)
    {
        problem = null;
        switch (value)
        {
            case "true" or "on" or "1" or "yes":
                set(true);
                return true;
            case "false" or "off" or "0" or "no":
                set(false);
                return true;
        }
        problem = "expected true or false";
        return false;
    }
}

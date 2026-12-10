using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md section 10 (DV693) on the client: the bottom slots' keys (1 to 6, the number row and
/// the keypad, in tg's bottom-bar order; 7 to 0 free; tg's action buttons on Shift and a number), an old options file's belt hotbar keys moved to
/// them, the key caps on the bar's cells, and the slot keys' press, hold, scroll and release (<see cref="SlotKeys"/>) as a state machine with no
/// engine: tg's click on the slot with an item held, the strip for a storage with an empty hand, a tap opening the inventory, one draw per hold.
/// </summary>
public class HotbarClientTests
{
    private static readonly string[] SlotIds = { "slot_suit_storage", "slot_id", "slot_belt", "slot_back", "slot_left_pocket", "slot_right_pocket" };

    private static CarriedStorage Belt(int items, bool locked = false, bool hidden = false) => new()
    {
        Entity = 500, Place = StoragePlace.Belt, Name = "toolbelt", Slots = 7, Locked = locked, Hidden = hidden,
        Items = locked || hidden ? Array.Empty<StorageItem>() : Enumerable.Range(1, items).Select(i => new StorageItem(500 + i, "tool " + i, new TableRef((uint)i, true), 0)).ToArray(),
    };

    [Fact]
    public void ASlotCellsKeyCapIsItsBoundKeyDimOnAnEmptySlot()
    {
        KeyBindings keys = KeyBindings.Defaults();
        Assert.Equal(new[] { "1", "2", "3", "4", "5", "6" }, Enumerable.Range(1, SlotKeys.Count).Select(c => LiveHud.SlotLook(c, keys, empty: false).Cap));
        keys.Set(PlayAction.SlotBelt, "V", "Kp3"); // rebound: the belt's cap follows, the others stay
        Assert.Equal("V", LiveHud.SlotLook(3, keys, empty: false).Cap);
        Assert.Equal("4", LiveHud.SlotLook(4, keys, empty: false).Cap);
        keys.Set(PlayAction.SlotBelt); // unbound: no cap
        Assert.Null(LiveHud.SlotLook(3, keys, empty: false).Cap);
        Assert.Equal(1f, LiveHud.SlotLook(4, keys, empty: false).CapAlpha);
        Assert.Equal(UiTokens.HotbarEmptyCapAlpha, LiveHud.SlotLook(4, keys, empty: true).CapAlpha);
        Assert.Equal(UiTokens.HotbarRefusedRim, LiveHud.SlotLook(4, keys, empty: false, UiTokens.HotbarRefusedRim).Rim);
        // the cap: the swap cap's height and inset in the cell's top left corner, wholly inside it, a long label cut to the cell
        var cell = new HudRect(100, 200, 48, 48);
        Assert.Equal(new HudRect(103, 203, 14, 18), LiveHud.CellCap(cell, 1f, 13.2f));
        Assert.Equal(new HudRect(103, 203, 42, 18), LiveHud.CellCap(cell, 1f, 500f));
        Assert.Equal(new HudRect(206, 406, 28, 36), LiveHud.CellCap(new HudRect(200, 400, 96, 96), 2f, 28f));
    }

    // a stand-in for the font: 0.6 of the size per character
    private static float Measure(string text, int size) => text.Length * size * 0.6f;

    // A cap as the HUD draws it in `box` at the unit `k`: its rectangle for the label's whole width at the cap's size, and the label fitted to it.
    private static (HudRect Cap, string Text, int Size) Cap(HudRect box, float k, string label)
    {
        int size = (int)Math.Round(UiTokens.SwapCapFont * k);
        HudRect cap = LiveHud.CellCap(box, k, Measure(label, size) + 2 * UiTokens.SwapCapInset * k);
        (string text, int fitted) = LiveHud.CapLabel(label, cap.Width - 2 * UiTokens.SwapCapInset * k, size, Measure);
        return (cap, text, fitted);
    }

    [Fact]
    public void ALongKeyLabelIsDrawnSmallerThenCutSoItStaysInsideItsCap()
    {
        var cell = new HudRect(100, 200, 48, 48);
        float inner(HudRect cap) => cap.Width - 2 * UiTokens.SwapCapInset;
        // one character: full size, whole
        (HudRect cap, string text, int size) = Cap(cell, 1f, "1");
        Assert.Equal(("1", 12), (text, size));
        Assert.True(Measure(text, size) <= inner(cap));
        // a little too wide for the cell's cap (42 wide, 36 inside): smaller, whole
        (cap, text, size) = Cap(cell, 1f, "Ctrl+Q");
        Assert.Equal(new HudRect(103, 203, 42, 18), cap);
        Assert.Equal(("Ctrl+Q", 10), (text, size));
        Assert.True(size < 12 && Measure(text, size) <= inner(cap));
        // far too wide: at 60 % of the size, cut with an ellipsis, inside the cap
        (cap, text, size) = Cap(cell, 1f, "Ctrl+Shift+F10");
        Assert.Equal(8, size); // 60 % of 12, rounded up
        Assert.Equal("Ctrl+S…", text);
        Assert.True(Measure(text, size) <= inner(cap) && Inside(cap, cell));
        // the least size is 60 % of whatever size the cap has; nothing at all fits an empty room
        Assert.Equal(("…", 15), LiveHud.CapLabel("Ctrl+Shift+F10", 9f, 24, Measure));
        Assert.Equal((string.Empty, 15), LiveHud.CapLabel("Ctrl+Shift+F10", 0f, 24, Measure));
        Assert.Equal(0.6f, UiTokens.CapLeastShare);
    }

    [Fact]
    public void AnActionButtonsKeyIsACapInItsTopLeftCornerFittedAsACellsCap()
    {
        // tg's action button at the HUD's size (a 64-pixel tile at 1080 lines and 100 %): "Shift+1" whole at the cap's size in its top left corner
        var button = new HudRect(10, 10, 64, 64);
        (HudRect cap, string text, int size) = Cap(button, 1f, "Shift+1");
        Assert.Equal(new HudRect(13, 13, 57, 18), cap);
        Assert.Equal(("Shift+1", 12), (text, size));
        Assert.True(Inside(cap, button));
        // a long rebinding is fitted, never drawn past the button
        (cap, text, size) = Cap(button, 1f, "Ctrl+Shift+F10");
        Assert.True(Inside(cap, button) && Measure(text, size) <= cap.Width - 2 * UiTokens.SwapCapInset && size >= 8);
        // at twice the unit the cap is twice the size
        Assert.Equal(new HudRect(16, 16, 113, 36), Cap(new HudRect(10, 10, 128, 128), 2f, "Shift+1").Cap);
    }

    private static bool Inside(HudRect inner, HudRect outer) => inner.Left >= outer.Left && inner.Top >= outer.Top && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;

    [Fact]
    public void TheDefaultsAreOneToSixOnTgsSlotsInTgsOrderWithSevenToZeroFreeAndTheActionButtonsOnShift()
    {
        // with the slot keys' server (KeyBindings.SlotKeysLive) only the slot keys are live; they share the belt hotbar's keys 1 to 6
        KeyBindings keys = KeyBindings.Defaults();
        keys.SlotKeysLive = true;
        PlayAction[] order = { PlayAction.SlotSuitStorage, PlayAction.SlotId, PlayAction.SlotBelt, PlayAction.SlotBack, PlayAction.SlotLeftPocket, PlayAction.SlotRightPocket };
        for (int n = 1; n <= SlotKeys.Count; n++)
        {
            Assert.Equal(order[n - 1], SlotKeys.ActionOf(n));
            Assert.Equal(n, SlotKeys.CellOf(order[n - 1]));
            Assert.Equal(new[] { "Key" + n, "Kp" + n }, keys.KeysOf(order[n - 1]));
            Assert.Equal(order[n - 1], keys.ActionOfPress("Key" + n, shift: false));
            Assert.Equal(order[n - 1], keys.ActionOfPress("Kp" + n, shift: false));
            Assert.Equal(SlotIds[n - 1], KeyBindings.IdOf(order[n - 1]));
            Assert.Equal(order[n - 1], KeyBindings.ActionOfId(SlotIds[n - 1]));
        }
        foreach (string free in new[] { "Key7", "Key8", "Key9", "Key0", "Kp7", "Kp8", "Kp9", "Kp0" })
        {
            Assert.Null(keys.LiveActionOf(free)); // free with the slot keys ...
            Assert.Equal(PlayAction.Hotbar1 + (byte)(free[^1] == '0' ? 9 : free[^1] - '1'), keys.ActionOf(free)); // ... the belt hotbar's 7 to 0
        }
        keys.SlotKeysLive = false;
        for (int n = 1; n <= 10; n++)
            Assert.Equal(PlayAction.Hotbar1 + (byte)(n - 1), keys.ActionOfPress("Key" + n % 10, shift: false)); // the belt hotbar's server: its ten cells
        keys.SlotKeysLive = true;
        for (int n = 1; n <= 9; n++)
        {
            PlayAction button = PlayAction.ActionButton1 + (byte)(n - 1);
            Assert.Equal(new[] { "Shift_Key" + n }, keys.KeysOf(button));
            Assert.Equal(button, keys.ActionOfPress("Key" + n, shift: true));
        }
        var seen = new Dictionary<string, PlayAction>();
        foreach (PlayAction action in Enum.GetValues<PlayAction>())
            foreach (string key in keys.KeysOf(action))
                // slice 4B-2: the quick transfer shares Pull's Ctrl+left click; section 10: a slot key its hotbar cell's; DV918: a blob key a body key (KeyBindings.SharesKeys)
                Assert.True(seen.TryAdd(key, action) || KeyBindings.SharesKeys(seen[key], action), key + " is bound twice");
        Assert.Equal("Slot: suit storage", KeyBindings.TitleOf(PlayAction.SlotSuitStorage));
        Assert.Equal("Slot: belt (hold and scroll to draw)", KeyBindings.TitleOf(PlayAction.SlotBelt));
        Assert.Equal("Slot: right pocket", KeyBindings.TitleOf(PlayAction.SlotRightPocket));
        // tg's own smart-equip keys stay
        Assert.Equal(new[] { "Shift_E" }, keys.KeysOf(PlayAction.QuickEquipBelt));
        Assert.Equal(new[] { "Shift_B" }, keys.KeysOf(PlayAction.QuickEquipBag));
    }

    [Fact]
    public void TheSlotsAreTgsBottomBarSlotIdsAndPlaces()
    {
        uint[] slots = { 1u << 14, 1u << 8, 1u << 9, 1u << 10, 1u << 15, 1u << 16 }; // ITEM_SLOT_SUITSTORE, _ID, _BELT, _BACK, _LPOCKET, _RPOCKET
        StoragePlace[] places = { StoragePlace.SuitStorage, StoragePlace.Id, StoragePlace.Belt, StoragePlace.Back, StoragePlace.LeftPocket, StoragePlace.RightPocket };
        for (int n = 1; n <= SlotKeys.Count; n++)
        {
            Assert.Equal(slots[n - 1], SlotKeys.SlotIdOf(n));
            Assert.Equal(n, SlotKeys.CellOfSlot(slots[n - 1]));
            Assert.Equal(n, LiveHud.BarCellOfSlot(slots[n - 1]));
            Assert.Equal(places[n - 1], SlotKeys.PlaceOf(n));
        }
        Assert.Equal(0, SlotKeys.CellOfSlot(1u << 4)); // the ears: no bar cell
        Assert.Equal(0u, SlotKeys.SlotIdOf(7));
        Assert.Equal(0, SlotKeys.CellOf(PlayAction.ActionButton1));
    }

    [Fact]
    public void AVersionSevenFilesHotbarKeysGoToTheSlotsAndSevenToZeroAreFreed()
    {
        var errors = new List<string>();
        string old = "options_version=7\n" + string.Concat(Enumerable.Range(1, 10).Select(n => $"bind.hotbar{n}=Key{n % 10},Kp{n % 10}\n"))
            + string.Concat(Enumerable.Range(1, 9).Select(n => $"bind.action_button{n}=Shift_Key{n}\n"));
        PlayOptions options = PlayOptions.Parse(old, errors);
        Assert.Empty(errors);
        for (int n = 1; n <= SlotKeys.Count; n++)
            Assert.Equal(new[] { "Key" + n, "Kp" + n }, options.Bindings.KeysOf(SlotKeys.ActionOf(n)));
        // the hotbar keeps its keys (the belt hotbar's server); 7 to 0 have no slot key, so the slot keys' server leaves them free
        options.Bindings.SlotKeysLive = true;
        foreach (string free in new[] { "Key7", "Key8", "Key9", "Key0", "Kp7", "Kp8", "Kp9", "Kp0" })
        {
            Assert.Null(options.Bindings.LiveActionOf(free));
            Assert.True(options.Bindings.ActionOf(free) is >= PlayAction.Hotbar7 and <= PlayAction.Hotbar10, free);
        }
        string saved = options.ToText();
        Assert.Contains("options_version=" + PlayOptions.FileVersion + "\n", saved);
        Assert.Contains("bind.slot_belt=Key3,Kp3\n", saved);
        Assert.Contains("bind.hotbar3=Key3,Kp3\n", saved);
        // a rebound cell keeps the player's key, and its slot takes it too; a key another action has stays that action's
        PlayOptions own = PlayOptions.Parse("options_version=7\nbind.hotbar3=F7\nbind.hotbar4=Key4,Kp4\nbind.flashlight=Kp4\n", errors);
        Assert.Empty(errors);
        Assert.Equal(new[] { "F7" }, own.Bindings.KeysOf(PlayAction.SlotBelt));
        Assert.Equal(new[] { "F7" }, own.Bindings.KeysOf(PlayAction.Hotbar3));
        Assert.Null(own.Bindings.ActionOf("Key3"));
        Assert.Equal(new[] { "Key4" }, own.Bindings.KeysOf(PlayAction.SlotBack));
        Assert.Equal(new[] { "Kp4" }, own.Bindings.KeysOf(PlayAction.Flashlight));
        // a file of today is read as it is: the slot key and the hotbar cell each keep their own line
        PlayOptions now = PlayOptions.Parse("options_version=8\nbind.slot_belt=G\nbind.hotbar3=Key3\n", errors);
        Assert.Empty(errors);
        Assert.Equal(new[] { "G" }, now.Bindings.KeysOf(PlayAction.SlotBelt));
        Assert.Equal(new[] { "Key3" }, now.Bindings.KeysOf(PlayAction.Hotbar3));
    }

    [Fact]
    public void AnOldFileWithTheActionButtonsOnTheDigitsGivesTheNumberRowBackToTheSlots()
    {
        // an options file saved before section 10: version 6 moves the action buttons to Shift and the digits, the slots get the digits back
        string old = "options_version=5\n" + string.Concat(Enumerable.Range(1, 9).Select(n => $"bind.action_button{n}=Key{n},Kp{n}\n"));
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse(old, errors);
        Assert.Empty(errors);
        options.Bindings.SlotKeysLive = false; // the belt hotbar's server: the plain digits are its cells, until the slot keys' part below
        for (int n = 1; n <= 9; n++)
            Assert.Equal(new[] { "Shift_Key" + n }, options.Bindings.KeysOf(PlayAction.ActionButton1 + (byte)(n - 1)));
        for (int n = 1; n <= SlotKeys.Count; n++)
            Assert.Equal(new[] { "Key" + n, "Kp" + n }, options.Bindings.KeysOf(SlotKeys.ActionOf(n)));
        Assert.Equal(PlayAction.Hotbar7, options.Bindings.ActionOf("Key7")); // the belt hotbar's digits back too
        Assert.Equal(PlayAction.Hotbar1, options.Bindings.ActionOfPress("Key1", shift: false));
        options.Bindings.SlotKeysLive = true;
        Assert.Null(options.Bindings.LiveActionOf("Key7"));
        Assert.Equal(PlayAction.SlotSuitStorage, options.Bindings.ActionOfPress("Key1", shift: false));
        Assert.Equal(PlayAction.ActionButton1, options.Bindings.ActionOfPress("Key1", shift: true));
        // DV918 (options version 9): the blob keys, which the action buttons' lines took the digits from, get them back
        for (int n = 1; n <= 6; n++)
            Assert.Equal(new[] { "Key" + n }, options.Bindings.KeysOf(PlayAction.BlobBlobbernaut + (byte)(n - 1)));
        // a digit the player gave to an action live for the overmind stays theirs: the blob key does not take it back
        PlayOptions own = PlayOptions.Parse("options_version=5\nbind.flashlight=Key2\n", errors);
        Assert.Equal(new[] { "Key2" }, own.Bindings.KeysOf(PlayAction.Flashlight));
        Assert.Empty(own.Bindings.KeysOf(PlayAction.BlobResource));
        // a saved file round trips with the new keys
        PlayOptions back = PlayOptions.Parse(new PlayOptions().ToText(), errors);
        Assert.Empty(errors);
        Assert.Equal(new[] { "Key3", "Kp3" }, back.Bindings.KeysOf(PlayAction.SlotBelt));
    }

    [Fact]
    public void ThePressWithAnItemHeldOrOnASlotWithNoListedStorageIsTgsClickOnTheSlot()
    {
        var keys = new SlotKeys();
        Assert.Equal(new SlotKeyAct(SlotKeyActKind.ClickSlot, 3), keys.Press(3, held: 77, Belt(7), now: 1.0)); // stow into the belt
        Assert.False(keys.Holding);
        Assert.Equal(new SlotKeyAct(SlotKeyActKind.ClickSlot, 5), keys.Press(5, held: 0, storage: null, now: 1.0)); // a pocket's item into the hand
        Assert.False(keys.Holding);
        // a storage tg hides the contents of is no strip: the click is tg's
        Assert.Null(SlotKeys.StorageOf(new[] { Belt(3, hidden: true) }, 3));
        Assert.Equal(SlotKeyAct.None, keys.Press(0, 0, null, 1.0));
        Assert.Equal(SlotKeyAct.None, keys.Press(7, 0, null, 1.0));
    }

    [Fact]
    public void HoldingOnAStorageShowsTheStripAfterATapsTimeAndTheReleaseDrawsTheFirstItem()
    {
        var keys = new SlotKeys();
        CarriedStorage belt = Belt(7);
        Assert.Equal(SlotKeyAct.None, keys.Press(3, 0, belt, now: 10.0));
        Assert.True(keys.Holding);
        Assert.Equal(3, keys.HeldCell);
        Assert.False(keys.StripShown(10.1)); // a tap's time: nothing drawn yet
        Assert.True(keys.StripShown(10.0 + SlotKeys.TapSeconds));
        Assert.Equal(0, keys.HighlightIn(belt));
        Assert.Equal(new SlotKeyAct(SlotKeyActKind.Draw, 3, 501), keys.Release(3, belt, now: 10.5));
        Assert.False(keys.Holding);
        Assert.False(keys.StripShown(10.6));
    }

    [Fact]
    public void AQuickTapTakesNothingAndOpensTheInventoryOnThatPanel()
    {
        var keys = new SlotKeys();
        CarriedStorage belt = Belt(7);
        keys.Press(3, 0, belt, now: 10.0);
        Assert.Equal(new SlotKeyAct(SlotKeyActKind.OpenInventory, 3, Place: StoragePlace.Belt), keys.Release(3, belt, now: 10.1));
        Assert.False(keys.Holding);
        var back = new CarriedStorage { Entity = 9, Place = StoragePlace.Back, Name = "backpack", Slots = 21 };
        keys.Press(4, 0, back, now: 20.0);
        Assert.Equal(StoragePlace.Back, keys.Release(4, back, now: 20.0 + SlotKeys.TapSeconds - 0.01).Place);
        Assert.Equal(0.25, SlotKeys.TapSeconds);
    }

    [Fact]
    public void TheWheelMovesTheHighlightWrappingBothWaysAndAScrolledReleaseIsADrawNotATap()
    {
        var keys = new SlotKeys();
        CarriedStorage belt = Belt(4);
        keys.Press(3, 0, belt, now: 1.0);
        Assert.True(keys.Scroll(1, belt));
        Assert.True(keys.Scroll(1, belt));
        Assert.Equal(2, keys.HighlightIn(belt));
        Assert.True(keys.StripShown(1.01)); // a scroll shows the strip at once
        keys.Scroll(1, belt);
        keys.Scroll(1, belt);
        Assert.Equal(0, keys.HighlightIn(belt)); // past the last: the first
        keys.Scroll(-1, belt);
        Assert.Equal(3, keys.HighlightIn(belt)); // before the first: the last
        keys.Scroll(-1, belt);
        keys.Scroll(-1, belt);
        // released at once after scrolling: the second item, not the inventory
        Assert.Equal(new SlotKeyAct(SlotKeyActKind.Draw, 3, 502), keys.Release(3, belt, now: 1.05));
        Assert.False(new SlotKeys().Scroll(1, belt)); // no hold: the wheel is not taken
    }

    [Fact]
    public void TheThirdItemIsDrawnByTwoStepsOfTheWheelAndTheItemsChangingMeanwhileKeepsTheHighlightInside()
    {
        var keys = new SlotKeys();
        CarriedStorage belt = Belt(7);
        keys.Press(3, 0, belt, now: 1.0);
        keys.Scroll(1, belt);
        keys.Scroll(1, belt);
        Assert.Equal(503, keys.Release(3, belt, now: 2.0).Item);
        // six steps reach the seventh and last item
        keys.Press(3, 0, belt, now: 3.0);
        for (int i = 0; i < 6; i++)
            keys.Scroll(1, belt);
        Assert.Equal(6, keys.HighlightIn(belt));
        Assert.Equal(507, keys.Release(3, belt, now: 4.0).Item);
        // the belt shrank to two items during the hold (the server's next message): the highlight stays inside it, on its last item
        keys.Press(3, 0, belt, now: 5.0);
        for (int i = 0; i < 6; i++)
            keys.Scroll(1, belt);
        CarriedStorage shrunk = Belt(2);
        Assert.Equal(1, keys.HighlightIn(shrunk));
        Assert.Equal(502, keys.Release(3, shrunk, now: 6.0).Item);
    }

    [Fact]
    public void EscOrTheRightButtonCancelsAndAnotherKeyNeitherStartsNorEndsTheHold()
    {
        var keys = new SlotKeys();
        CarriedStorage belt = Belt(7);
        keys.Press(3, 0, belt, now: 1.0);
        Assert.Equal(SlotKeyAct.None, keys.Press(4, 0, belt, now: 1.1)); // another slot key while holding: nothing
        Assert.Equal(3, keys.HeldCell);
        Assert.Equal(SlotKeyAct.None, keys.Release(4, belt, now: 1.5)); // another key let go: the hold goes on
        Assert.True(keys.Holding);
        Assert.True(keys.Cancel());
        Assert.False(keys.Holding);
        Assert.Equal(SlotKeyAct.None, keys.Release(3, belt, now: 2.0)); // the cancelled key's release takes nothing
        Assert.False(keys.Cancel());
    }

    [Fact]
    public void AnEmptyOrLockedStorageDrawsNothingOnRelease()
    {
        var keys = new SlotKeys();
        CarriedStorage empty = Belt(0), locked = Belt(5, locked: true);
        keys.Press(3, 0, empty, now: 1.0);
        Assert.Equal(-1, keys.HighlightIn(empty));
        Assert.True(keys.Scroll(1, empty)); // the wheel is still taken
        Assert.Equal(SlotKeyAct.None, keys.Release(3, empty, now: 2.0));
        keys.Press(3, 0, locked, now: 3.0);
        Assert.Empty(SlotKeys.ItemsOf(locked));
        Assert.Equal(SlotKeyAct.None, keys.Release(3, locked, now: 4.0));
        Assert.False(keys.Holding);
    }

    [Fact]
    public void EveryDrawNeedsItsOwnHoldAndRelease()
    {
        // a wand belt of seven: the first release draws one wand; the key's release again, or a release with no press, draws nothing; with the drawn
        // wand in hand the next press is tg's click (it stows the wand), never a second draw
        var keys = new SlotKeys();
        CarriedStorage wands = Belt(7);
        keys.Press(3, 0, wands, now: 1.0);
        Assert.Equal(SlotKeyActKind.Draw, keys.Release(3, wands, now: 1.3).Kind);
        Assert.Equal(SlotKeyAct.None, keys.Release(3, wands, now: 1.31));
        Assert.Equal(SlotKeyAct.None, keys.Release(3, wands, now: 1.6));
        Assert.Equal(SlotKeyActKind.ClickSlot, keys.Press(3, held: 501, wands, now: 1.7).Kind);
        Assert.False(keys.Holding);
        // a tap is no draw: a quick press and release takes nothing
        keys.Press(3, 0, wands, now: 2.0);
        Assert.Equal(SlotKeyActKind.OpenInventory, keys.Release(3, wands, now: 2.05).Kind);
    }

    [Fact]
    public void TheStripIsARowUnderTheCrosshairThatScrollsWithTheHighlight()
    {
        HudRect[] cells = SlotKeys.StripCells(1920, 1080, 1f, 3, 0, out int first);
        Assert.Equal(0, first);
        Assert.Equal(3, cells.Length);
        float side = UiTokens.SlotStripCell, gap = UiTokens.SlotStripGap;
        Assert.Equal(new HudRect(MathF.Round((1920 - (3 * side + 2 * gap)) / 2f), 540 + UiTokens.SlotStripDrop, side, side), cells[0]);
        Assert.Equal(cells[0].Right + gap, cells[1].Left);
        Assert.Equal(960f, (cells[0].Left + cells[2].Right) / 2f, 1f); // centred under the crosshair
        // more items than fit: at most SlotStripMax shown, a window that keeps the highlight in view
        cells = SlotKeys.StripCells(1920, 1080, 1f, 21, 20, out first);
        Assert.Equal(UiTokens.SlotStripMax, cells.Length);
        Assert.Equal(21 - UiTokens.SlotStripMax, first);
        SlotKeys.StripCells(1920, 1080, 1f, 21, 10, out first);
        Assert.True(first <= 10 && 10 < first + UiTokens.SlotStripMax);
        Assert.Empty(SlotKeys.StripCells(1920, 1080, 1f, 0, -1, out _)); // nothing to show: the label alone
        Assert.Equal(2f * side, SlotKeys.StripCells(1920, 1080, 2f, 1, 0, out _)[0].Width);
    }

    [Fact]
    public void TheHoldEndsOnTheReleaseOfThePhysicalKeyThatStartedItWhateverModifiersAreHeld()
    {
        var keys = new SlotKeys();
        CarriedStorage belt = Belt(7);
        // the belt key bound to Shift+3: the press's physical key is Key3; Shift's release does nothing, Key3's (Shift still down or not) ends it
        keys.Press(3, 0, belt, now: 1.0, key: "Key3");
        Assert.Equal("Key3", keys.HeldKey);
        Assert.Equal(SlotKeyAct.None, keys.ReleaseKey("Shift", belt, now: 1.5));
        Assert.True(keys.Holding);
        Assert.Equal(new SlotKeyAct(SlotKeyActKind.Draw, 3, 501), keys.ReleaseKey("Key3", belt, now: 1.6));
        Assert.False(keys.Holding);
        Assert.Null(keys.HeldKey);
        // a lone Shift bound to the key fires on Shift's release (ModifierTap), which is also the hold's release: a tap
        keys.Press(3, 0, belt, now: 2.0, key: "Shift");
        Assert.Equal(SlotKeyActKind.OpenInventory, keys.ReleaseKey("Shift", belt, now: 2.0).Kind);
        Assert.False(keys.Holding);
        // a cancel (Esc, the right button, the window losing the focus) forgets the key: its release afterwards takes nothing
        keys.Press(3, 0, belt, now: 3.0, key: "Key3");
        Assert.True(keys.Cancel());
        Assert.Null(keys.HeldKey);
        Assert.Equal(SlotKeyAct.None, keys.ReleaseKey("Key3", belt, now: 3.5));
        Assert.Equal(SlotKeyAct.None, new SlotKeys().ReleaseKey(null, belt, now: 4.0));
    }

    [Fact]
    public void ClassicTgsHotbarKeysGoToItsSlotsAndSwappedCellsKeepTheirKeys()
    {
        var errors = new List<string>();
        // the default layout's cells 1 and 2 swapped, and cell 3 moved to the keypad alone: every key reaches its slot
        PlayOptions swapped = PlayOptions.Parse("options_version=7\nbind.hotbar1=Key2,Kp2\nbind.hotbar2=Key1,Kp1\nbind.hotbar3=Kp3\n", errors);
        Assert.Empty(errors);
        Assert.Equal(new[] { "Key2", "Kp2" }, swapped.Bindings.KeysOf(PlayAction.SlotSuitStorage));
        Assert.Equal(new[] { "Key1", "Kp1" }, swapped.Bindings.KeysOf(PlayAction.SlotId));
        Assert.Equal(new[] { "Kp3" }, swapped.Bindings.KeysOf(PlayAction.SlotBelt));
        Assert.Null(swapped.Bindings.ActionOf("Key3"));
        Assert.Equal(new[] { "Key4", "Kp4" }, swapped.Bindings.KeysOf(PlayAction.SlotBack)); // no line: its defaults
        // Classic TG's layout (DV720): its hotbar keys, given by the player, stay its hotbar's and go to its slot keys too; the digits stay the hotbar's and
        // the slots' (tg has combat mode there), the action buttons on Shift
        string classic = "options_version=7\ncontrol_preset=classic_tg\nclassic_tg_bind.hotbar3=F7\nclassic_tg_bind.hotbar5=U\nclassic_tg_bind.hotbar8=F9\n";
        PlayOptions options = PlayOptions.Parse(classic, errors);
        Assert.Empty(errors);
        Assert.Equal(ControlPreset.ClassicTg, options.ControlPreset);
        Assert.Equal(new[] { "F7" }, options.Bindings.KeysOf(PlayAction.SlotBelt));
        Assert.Equal(new[] { "U" }, options.Bindings.KeysOf(PlayAction.SlotLeftPocket)); // the file gave U to cell 5, as a saved file's line does
        Assert.Equal(PlayAction.Hotbar5, options.Bindings.ActionOf("U"));
        Assert.Empty(options.Bindings.KeysOf(PlayAction.Rest));
        Assert.Equal(PlayAction.Hotbar8, options.Bindings.ActionOf("F9")); // cell 8 has no slot: the hotbar's alone
        Assert.Equal(PlayAction.Hotbar1, options.Bindings.ActionOf("Key1"));
        Assert.Contains("classic_tg_bind.slot_belt=F7\n", options.ToText());
        Assert.Contains("classic_tg_bind.hotbar3=F7\n", options.ToText());
    }

    [Fact]
    public void AFileOlderThanVersionSixWithHotbarLinesKeepsTheNumberRowAndTheKeypadOnTheSlots()
    {
        // before section 10's version 6 the action buttons had the digits and the hotbar only the keypad: version 6 gives the digits back to the
        // hotbar and version 8 gives the slot keys the hotbar's keys, neither dropping the other's
        string lines = string.Concat(Enumerable.Range(1, 9).Select(n => $"bind.action_button{n}=Key{n}\n"))
            + string.Concat(Enumerable.Range(1, 10).Select(n => $"bind.hotbar{n}=Kp{n % 10}\n"));
        foreach (string text in new[] { "options_version=5\n" + lines, lines }) // the second has no version line: read as version 1
        {
            var errors = new List<string>();
            PlayOptions options = PlayOptions.Parse(text, errors);
            Assert.Empty(errors);
            for (int n = 1; n <= SlotKeys.Count; n++)
                Assert.Equal(new[] { "Key" + n, "Kp" + n }, options.Bindings.KeysOf(SlotKeys.ActionOf(n)));
            for (int n = 1; n <= 9; n++)
                Assert.Equal(new[] { "Shift_Key" + n }, options.Bindings.KeysOf(PlayAction.ActionButton1 + (byte)(n - 1)));
            for (int n = 1; n <= 10; n++)
                Assert.Equal(new[] { "Key" + n % 10, "Kp" + n % 10 }, options.Bindings.KeysOf(PlayAction.Hotbar1 + (byte)(n - 1)));
            options.Bindings.SlotKeysLive = true;
            foreach (string free in new[] { "Key7", "Key8", "Key9", "Key0", "Kp7", "Kp8", "Kp9", "Kp0" })
                Assert.Null(options.Bindings.LiveActionOf(free));
        }
    }

    [Fact]
    public void TheHotbarMessageNowGivesTheClientTheHeldNamesOnly()
    {
        // the slot keys' server (protocol 106's flag): the held names and the mode, no cells; a message without the flag is the belt hotbar's
        var model = new HotbarModel();
        model.Apply(new HotbarMessage { Bar = true, SlotKeys = true, LeftHand = "wrench" }, 0, 0, 0);
        Assert.True(model.Bar && model.SlotKeys);
        Assert.Equal("wrench", model.LeftHand);
        Assert.Null(model.RightHand);
        Assert.All(model.Cells, c => Assert.Equal(HotbarCellState.Empty, c.State));
        model.Apply(new HotbarMessage { Bar = true, SlotKeys = false }, 0, 0, 0);
        Assert.False(model.SlotKeys); // a message without the flag is the belt hotbar's
        Assert.Null(model.LeftHand);
    }

    [Fact]
    public void BeforeTheFirstHotbarMessageTheClientRunsTheSlotKeysAsTheReplicaHandsItOver()
    {
        // the production path (PlaySession.Frame): the model takes the replica's Hotbar, which is the pre-message state until the server's first message
        var replica = new ReplicaWorld();
        var model = new HotbarModel();
        model.Apply(replica.Hotbar, replica.HotbarRefusals, replica.HotbarRefusedCell, 0);
        Assert.False(model.Bar);
        Assert.True(model.SlotKeys);
        replica.Apply(new HotbarMessage { Bar = true, SlotKeys = false });
        model.Apply(replica.Hotbar, replica.HotbarRefusals, replica.HotbarRefusedCell, 0);
        Assert.True(model.Bar);
        Assert.False(model.SlotKeys); // the server's own flag decides once it has spoken
    }
}

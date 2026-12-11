using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Keybindings;

/// <summary>
/// tg's keybinding registry (<c>_globalvars/lists/keybindings.dm</c>): <c>init_keybindings</c> makes one datum of every
/// keybinding type with a signal and a name and one per emote key (<c>init_emote_keybinds</c>), files them in
/// <c>GLOB.keybindings_by_name</c> and their default keys in <c>GLOB.default_hotkeys</c>; a player's preferences start from those
/// keys, and <c>keyDown</c> and <c>keyUp</c> press the datums bound to a key.
/// </summary>
public class KeybindingRegistryTests
{
    private const int Second = 10;

    [Fact]
    public void EveryKeybindingTypeWithASignalAndANameIsRegisteredByItsName()
    {
        var r = new AudioRoom(5, 5, seed: 19080);
        r.In(() =>
        {
            int count = 0;
            foreach (Type kind in Dm.each<Type>(subtypesof(typeof(datum_keybinding))))
            {
                Assert.False(InertSeam.IsInertType(kind), kind.Name + " is inert: its procs are not all translated");
                object name = Dm.initial(kind, (datum_keybinding p) => p.name);
                if (!Dm.truthy(Dm.initial(kind, (datum_keybinding p) => p.keybind_signal)) || !Dm.truthy(name))
                    continue;
                Assert.IsType(kind, GLOB.keybindings_by_name[name]);
                count++;
            }
            Assert.True(count >= 70, "tg has about seventy named keybindings: " + count);
            Assert.IsType<datum_keybinding_client_communication_say>(GLOB.keybindings_by_name[SAY_CHANNEL]);
            Assert.IsType<datum_keybinding_admin_admin_say>(GLOB.keybindings_by_name[ADMIN_CHANNEL]);
            Assert.IsType<datum_keybinding_mob_target_body_chest>(GLOB.keybindings_by_name["target_body_chest"]);
        });
    }

    [Fact]
    public void TheDefaultHotkeysAreTheHotkeyKeysWithUnboundLeftEmpty()
    {
        var r = new AudioRoom(5, 5, seed: 19081);
        r.In(() =>
        {
            Assert.Equal(new object[] { "E" }, Items(GLOB.default_hotkeys["quick_equip"]));
            Assert.Equal(new object[] { "H", "Delete" }, Items(GLOB.default_hotkeys["stop_pulling"]));
            Assert.Equal(new object[] { "W", "North" }, Items(GLOB.default_hotkeys["North"]));
            Assert.Empty(Items(GLOB.default_hotkeys["select_right_hand"])); // UNBOUND_KEY
            Assert.Empty(Items(GLOB.default_hotkeys["flip"])); // an emote's keybinding is unbound
            Assert.Null(GLOB.default_hotkeys["stop_interactions"]); // no hotkey_keys at all: no entry
        });
    }

    [Fact]
    public void EachEmoteKeyHasItsKeybinding()
    {
        var r = new AudioRoom(5, 5, seed: 19082);
        r.In(() =>
        {
            var flip = Assert.IsType<datum_keybinding_emote>(GLOB.keybindings_by_name["flip"]);
            Assert.Equal("flip", flip.emote_key);
            Assert.Equal("Flip", flip.full_name);
            Assert.Equal(new object[] { UNBOUND_KEY }, Items(flip.classic_keys));
            // GLOB.emote_list also files each emote under its third-person key, which has no keybinding: only an emote's own key has one
            foreach (object key in Dm.each(GLOB.emote_list))
                foreach (datum_emote emote in Dm.each<datum_emote>(GLOB.emote_list[key]))
                    if (Dm.eq(emote.key, key))
                        Assert.IsType<datum_keybinding_emote>(GLOB.keybindings_by_name[key]);
        });
    }

    [Fact]
    public void APlayersPreferencesStartFromTheDefaultKeys()
    {
        var r = new AudioRoom(5, 5, seed: 19083);
        mob_living_carbon_human alice = r.Join(2, 2, "Alice");
        r.Step(Second);
        r.In(() =>
        {
            datum_preferences prefs = alice.client.prefs;
            Assert.Equal(new object[] { "E" }, Items(prefs.key_bindings["quick_equip"]));
            Assert.Contains("quick_equip", Items(prefs.key_bindings_by_key["E"]));
            Assert.Contains("North", Items(prefs.key_bindings_by_key["W"]));
            Assert.Contains("drop_item", Items(prefs.key_bindings_by_key["Q"]));
            Assert.Contains("unequip_module", Items(prefs.key_bindings_by_key["Q"])); // a robot's key shares Q
            Assert.Equal(NORTH, Dm.num(alice.client.movement_keys["W"])); // update_special_keybinds read them
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void HoldingAltBlocksMovementUntilItIsReleased()
    {
        // tg's keyDown presses every datum bound to the key: Alt is mob/prevent_movement, whose down locks and up unlocks movement
        var r = new AudioRoom(5, 5, seed: 19084);
        mob_living_carbon_human alice = r.Join(2, 2, "Alice");
        r.Step(Second);
        client player = r.In(() => alice.client);
        Press(r, player, "Alt", down: true);
        Assert.True(Dm.truthy(player.movement_locked));
        Press(r, player, "Alt", down: false);
        Assert.False(Dm.truthy(player.movement_locked));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheNumpadTargetsABodyZone()
    {
        // Numpad5 is target/body_chest, Numpad8 cycles the head: eyes after the head, the mouth after the eyes
        var r = new AudioRoom(5, 5, seed: 19085);
        mob_living_carbon_human alice = r.Join(2, 2, "Alice");
        r.Step(Second);
        client player = r.In(() => alice.client);
        Assert.True(r.In(() => player.check_has_body_select()), "the human's HUD has a zone selector");
        Press(r, player, "Numpad8", down: true);
        Assert.Equal(BODY_ZONE_HEAD, r.In(() => alice.zone_selected));
        Press(r, player, "Numpad8", down: true);
        Assert.Equal(BODY_ZONE_PRECISE_EYES, r.In(() => alice.zone_selected));
        Press(r, player, "Numpad5", down: true);
        Assert.Equal(BODY_ZONE_CHEST, r.In(() => alice.zone_selected));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAdminKeybindingIsOnlyForAHolder()
    {
        var r = new AudioRoom(5, 5, seed: 19086);
        mob_living_carbon_human alice = r.Join(2, 2, "Alice");
        r.Step(Second);
        r.In(() =>
        {
            Assert.False(Dm.truthy(((datum_keybinding)GLOB.keybindings_by_name["admin_ghost"]).can_use(alice.client)));
            Assert.True(Dm.truthy(((datum_keybinding)GLOB.keybindings_by_name["quick_equip"]).can_use(alice.client)));
            Assert.False(Dm.truthy(((datum_keybinding)GLOB.keybindings_by_name["module_one"]).can_use(alice.client))); // not a cyborg
            Assert.False(Dm.truthy(((datum_keybinding)GLOB.keybindings_by_name["reconnect"]).can_use(alice.client))); // not the AI
        });
    }

    [Fact]
    public void TheEnableAndDisableCombatKeysSetCombatMode()
    {
        var r = new AudioRoom(5, 5, seed: 19087);
        mob_living_carbon_human alice = r.Join(2, 2, "Alice");
        r.Step(Second);
        client player = r.In(() => alice.client);
        Press(r, player, "4", down: true);
        Assert.True(r.In(() => Dm.truthy(alice.combat_mode)));
        Press(r, player, "1", down: true);
        Assert.False(r.In(() => Dm.truthy(alice.combat_mode)));
        r.AssertNoRuntimes();
    }

    private static object[] Items(object list) => Dm.each(list as DmList).ToArray();

    // A key event as BYOND sends it: the keyDown or keyUp verb with usr the player's mob, then a step
    private static void Press(AudioRoom r, client player, string key, bool down)
    {
        r.Command(() =>
        {
            object caller = World.Current.usr;
            World.Current.usr = player.mob;
            try
            {
                Waiting.Detach(down ? player.keyDown(key) : player.keyUp(key));
            }
            finally
            {
                World.Current.usr = caller;
            }
        });
        r.Step();
    }

    [Fact]
    public void A_new_player_gets_no_conflict_for_a_keybinding_without_default_keys()
    {
        var r = new AudioRoom(5, 5, seed: 19142);
        var chat = new Anomaly.Core.Tests.M7.BalloonChat();
        PresentationSinks.Of(r.World).Messages = chat;
        var bob = r.Join(2, 2, "Bob");
        r.In(() =>
        {
            // a new player's bindings are tg's default_hotkeys, which leave out the bindings with no default keys
            datum_preferences prefs = bob.client.prefs;
            prefs.key_bindings = Dm.list();
            foreach (object name in Dm.each(GLOB.default_hotkeys))
                prefs.key_bindings[name] = (GLOB.default_hotkeys[name] as DmList).Copy();
            Assert.False(Dm.@in("stop_interactions", prefs.key_bindings));
            prefs.check_keybindings();
            Assert.True(Dm.@in("stop_interactions", prefs.key_bindings));
            Assert.Equal(0, Dm.length(prefs.key_bindings["stop_interactions"])); // DV1337: added unbound
        });
        r.Step(10 * Second); // past announce_conflict's 5 seconds
        Assert.DoesNotContain(chat.Html, h => h.Contains("Keybinding Conflict", StringComparison.Ordinal));
    }
}

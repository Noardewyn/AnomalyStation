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
/// tg's preferences reach their readers: the darkened flash turns a flash black, the recoil multiplier scales a gun's least recoil, the
/// double-click toggle picks the sleep button's click or double click, a window's layout toggle keeps the layout in the preference and
/// the window's payload reads it back, the key bindings load from the savefile checked and sanitized, and the key-combo window binds a key
/// to an action button that the key then fires.
/// </summary>
public class PreferenceReadersTests
{
    private static void Set(AudioRoom r, mob who, Type preference, object value)
        => r.In(() => who.client.prefs.write_preference((datum_preference)GLOB.preference_entries[preference], value));

    private static Type FlashOf(AudioRoom r, mob who)
        => r.In(() => (who.screens["flash"] as atom_movable_screen_fullscreen)?.GetType());

    [Fact]
    public void TheDarkenedFlashTurnsAFlashBlack()
    {
        var r = new AudioRoom(9, 9, seed: 19091);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => Waiting.Detach(bob.flash_act(1, TRUE)));
        r.Step();
        Assert.Equal(typeof(atom_movable_screen_fullscreen_flash), FlashOf(r, bob));

        r.In(() => bob.clear_fullscreen("flash", 0));
        Set(r, bob, typeof(datum_preference_toggle_darkened_flash), TRUE);
        r.In(() => Waiting.Detach(bob.flash_act(1, TRUE)));
        r.Step();
        Assert.Equal(typeof(atom_movable_screen_fullscreen_flash_black), FlashOf(r, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheRecoilMultiplierScalesTheLeastRecoil()
    {
        var r = new AudioRoom(9, 9, seed: 19092);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        var gun = r.In(() => Dm.@new<obj_item_gun_ballistic_automatic_pistol>(bob.loc));
        r.In(() => gun.min_recoil = 2);
        Assert.Equal(2f, Dm.num(r.In(() => gun.calculate_recoil(bob, 0))));
        Set(r, bob, typeof(datum_preference_numeric_min_recoil_multiplier), 50);
        Assert.Equal(1f, Dm.num(r.In(() => gun.calculate_recoil(bob, 0))));
        Set(r, bob, typeof(datum_preference_numeric_min_recoil_multiplier), 0);
        Assert.Equal(0f, Dm.num(r.In(() => gun.calculate_recoil(bob, 0))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSleepButtonSleepsOnADoubleClickUnlessTheToggleTakesASingleClick()
    {
        var r = new AudioRoom(9, 9, seed: 19093);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        var button = r.In(() => Dm.@new<atom_movable_screen_sleep>(null, bob.hud_used));
        bool Open() => r.In(() => Dm.each_cast<datum_tgui>(bob.tgui_open_uis).Any(u => Dm.str(u.@interface) == "AlertModal"));

        // the toggle off (tg's default): a click only flicks, a double click sleeps
        r.Command(() => ClientSeam.Click(bob.client, button, "left=1"));
        r.Step(2);
        Assert.False(Open());
        r.Command(() => ClientSeam.DblClick(bob.client, button, "left=1"));
        r.Step(2);
        Assert.True(Dm.num(r.In(() => bob.AmountSleeping())) > 0);

        var r2 = new AudioRoom(9, 9, seed: 19094);
        mob_living_carbon_human ann = r2.Join(4, 4, "Ann");
        var button2 = r2.In(() => Dm.@new<atom_movable_screen_sleep>(null, ann.hud_used));
        Set(r2, ann, typeof(datum_preference_toggle_remove_double_click), TRUE);
        r2.Command(() => ClientSeam.DblClick(ann.client, button2, "left=1"));
        r2.Step(2);
        Assert.Equal(0f, Dm.num(r2.In(() => ann.AmountSleeping())));
        r2.Command(() => ClientSeam.Click(ann.client, button2, "left=1"));
        r2.Step(2);
        Assert.True(r2.In(() => Dm.each_cast<datum_tgui>(ann.tgui_open_uis).Any(u => Dm.str(u.@interface) == "AlertModal")));
        r.AssertNoRuntimes();
        r2.AssertNoRuntimes();
    }

    [Fact]
    public void AWindowsLayoutToggleKeepsTheLayoutAndThePayloadReadsIt()
    {
        var r = new AudioRoom(9, 9, seed: 19095);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        var vendor = r.In(() => Dm.@new<obj_machinery_vending_cola>(locate(5, 4, 1)));
        var ui = r.In(() => Dm.@new<datum_tgui>(bob, vendor, "Vending"));
        r.In(() => ui.status = UI_INTERACTIVE);
        Assert.Equal(TGUI_LAYOUT_GRID, Dm.str(r.In(() => bob.client.prefs.read_preference(typeof(datum_preference_choiced_tgui_layout)))));
        r.In(() => Waiting.Detach(vendor.ui_act("change_ui_state", Dm.list(Dm.kv("new_state", TGUI_LAYOUT_LIST)), ui, null)));
        r.Step();
        Assert.Equal(TGUI_LAYOUT_LIST, Dm.str(r.In(() => bob.client.prefs.read_preference(typeof(datum_preference_choiced_tgui_layout)))));
        DmList payload = r.In(() => Waiting.NoSleep(ui.get_payload()) as DmList);
        Assert.Equal(TGUI_LAYOUT_LIST, Dm.str(((payload["config"] as DmList)["interface"] as DmList)["layout"]));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheKeyBindingsLoadFromTheSavefileCheckedAndSanitized()
    {
        var r = new AudioRoom(9, 9, seed: 19096);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        datum_preferences prefs = r.In(() => bob.client.prefs);
        r.In(() =>
        {
            prefs.key_bindings["target_head"] = Dm.list("K"); // rebound
            prefs.key_bindings["no_such_keybinding"] = Dm.list("J"); // a datum that is gone
            prefs.key_bindings.Remove("look up"); // a datum the savefile has not seen yet
            prefs.save_preferences();
            prefs.load_preferences();
        });
        Assert.Contains("target_head", r.In(() => Dm.each(prefs.key_bindings_by_key["K"] as DmList).Select(o => Dm.str(o)).ToList()));
        Assert.False(r.In(() => Dm.@in("no_such_keybinding", prefs.key_bindings)));
        Assert.True(r.In(() => Dm.@in("look up", prefs.key_bindings)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheKeyComboWindowBindsAKeyThatFiresTheActionButton()
    {
        var r = new AudioRoom(9, 9, seed: 19097);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        var light = r.In(() => Dm.@new<obj_item_flashlight>(bob.loc));
        r.In(() => Waiting.Detach(bob.put_in_hands(light)));
        r.Step(2);
        datum_action action = r.In(() => Dm.each_cast<datum_action>(light.actions).First());
        var button = r.In(() => action.viewers[bob.hud_used] as atom_movable_screen_movable_action_button);
        Assert.NotNull(button);
        r.Command(() => Waiting.Detach(action.begin_creating_bind(button, bob)));
        r.Step(2);
        string window = r.In(() => Dm.str(Dm.each_cast<datum_tgui>(bob.tgui_open_uis).Single(u => Dm.str(u.@interface) == "KeyComboModal").window.id));
        r.Command(() => ClientSeam.TguiMessage(bob.client, window, "act/submit", Dm.list(Dm.kv("entry", "ShiftF"))));
        r.Step(4);
        Assert.Equal("ShiftF", Dm.str(r.In(() => action.full_key)));
        Assert.False(r.In(() => Dm.truthy(light.light_on)));

        r.Command(() => ClientSeam.KeyCombo(bob.client, "F")); // not the bound key
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(light.light_on)));
        r.Command(() => ClientSeam.KeyCombo(bob.client, "ShiftF"));
        r.Step(2);
        Assert.True(r.In(() => Dm.truthy(light.light_on)));
        r.AssertNoRuntimes();
    }
}

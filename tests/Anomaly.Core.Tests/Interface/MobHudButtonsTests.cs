using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// The other mobs' HUD buttons in a booted two-level toy room: every HUD tg gives a floor changer has it at tg's place (the human's
/// and the ghost's vertical one), the dextrous HUD its area creator, the living HUD of a basic mob its combat toggle and stamina
/// display; a ghost's changer takes it up and down a level, a basic mob's toggle switches its combat mode and its stamina display
/// follows its stamina loss. The ghost's HUD boxes toggle its scanners and vision; a player slime sees its hunger and power, the
/// soulscythe's spirit its blood.
/// </summary>
public class MobHudButtonsTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed, levels: 2);
        Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    // A player who joins and moves their client into the mob.
    private static T Play<T>(AudioRoom r, T body, string key) where T : mob
    {
        r.Join(8, 6, key);
        r.Command(() => body.key = key);
        r.Step(4);
        Assert.NotNull(r.In(() => body.hud_used));
        return body;
    }

    // A guardian bound to Bob (a guardian with a player and no summoner is an error, guardian.dm's Login).
    private static T Guardian<T>(AudioRoom r, mob_living_carbon_human bob) where T : mob_living_basic_guardian => r.In(() =>
    {
        T made = Dm.@new<T>(bob, GLOB.guardian_themes[GUARDIAN_THEME_TECH]);
        Waiting.NoSleep(made.set_summoner(bob, different_person: TRUE));
        return made;
    });

    private static atom Button(AudioRoom r, mob who, string key) => r.In(() => who.hud_used.screen_objects[key] as atom);

    private static void AssertFloorChanger<T>(AudioRoom r, mob who, string screenLoc) where T : atom_movable_screen_floor_changer
    {
        var changer = Assert.IsType<T>(Button(r, who, HUD_MOB_FLOOR_CHANGER));
        Assert.Equal(screenLoc, r.In(() => changer.screen_loc as string));
        Assert.True(r.In(() => Dm.@in(changer, who.client.screen)), $"{who}'s floor changer is on the screen");
    }

    [Fact]
    public void Every_HUD_with_tgs_floor_changer_has_it_at_its_place()
    {
        var (r, bob) = Room(19200);
        AssertFloorChanger<atom_movable_screen_floor_changer_vertical>(r, bob, ui_human_floor_changer);

        var borg = Play(r, r.In(() => Dm.@new<mob_living_silicon_robot>(locate(2, 2, 1))), "Cyborg");
        AssertFloorChanger<atom_movable_screen_floor_changer>(r, borg, ui_borg_floor_changer);

        var larva = Play(r, r.In(() => Dm.@new<mob_living_carbon_alien_larva>(locate(3, 2, 1))), "Larva");
        AssertFloorChanger<atom_movable_screen_floor_changer>(r, larva, ui_alien_floor_change);

        var drone = Play(r, r.In(() => Dm.@new<mob_living_carbon_alien_adult_drone>(locate(5, 2, 1))), "Drone");
        AssertFloorChanger<atom_movable_screen_floor_changer>(r, drone, ui_alien_floor_change);

        var mouse = Play(r, r.In(() => Dm.@new<mob_living_basic_mouse>(locate(6, 2, 1))), "Mouse");
        AssertFloorChanger<atom_movable_screen_floor_changer>(r, mouse, ui_floor_change);

        var guardian = Play(r, Guardian<mob_living_basic_guardian_standard>(r, bob), "Guardian");
        AssertFloorChanger<atom_movable_screen_floor_changer>(r, guardian, ui_below_throw);

        var dextrous = Play(r, Guardian<mob_living_basic_guardian_dextrous>(r, bob), "Dextrous");
        AssertFloorChanger<atom_movable_screen_floor_changer>(r, dextrous, ui_above_movement);
        Assert.IsType<atom_movable_screen_area_creator>(Button(r, dextrous, HUD_MOB_AREA_CREATOR));

        mob_living_carbon_human body = r.Join(9, 4, "Ghost");
        client ghostPlayer = r.In(() => body.client);
        r.In(() => body.ghostize(TRUE));
        r.Step(4);
        var ghost = Assert.IsType<mob_dead_observer>(r.In(() => ghostPlayer.mob));
        AssertFloorChanger<atom_movable_screen_floor_changer_vertical>(r, ghost, ui_ghost_floor_changer);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_ghost_goes_up_and_down_a_level_from_its_floor_changer()
    {
        var (r, bob) = Room(19201);
        r.In(() =>
        {
            // the toy room's second level stands over the first
            SSmapping.multiz_levels.len = 2;
            SSmapping.multiz_levels[1] = Dm.list_n(LARGEST_Z_LEVEL_INDEX);
            SSmapping.multiz_levels[2] = Dm.list_n(LARGEST_Z_LEVEL_INDEX);
            ((DmList)SSmapping.multiz_levels[1])[Z_LEVEL_UP] = TRUE;
            ((DmList)SSmapping.multiz_levels[2])[Z_LEVEL_DOWN] = TRUE;
        });
        client player = r.In(() => bob.client);
        r.In(() => bob.ghostize(TRUE));
        r.Step(4);
        var ghost = Assert.IsType<mob_dead_observer>(r.In(() => player.mob));
        atom changer = Button(r, ghost, HUD_MOB_FLOOR_CHANGER);

        // the vertical changer reads icon-y: its upper half goes up, its lower half down (screen_objects.dm:430-449)
        r.Command(() => ClientSeam.Click(player, changer, "icon-x=16;icon-y=24;left=1;button=left"));
        r.Step(4);
        Assert.Equal(2, r.In(() => Dm.num(ghost.z)));
        r.Command(() => ClientSeam.Click(player, changer, "icon-x=16;icon-y=8;left=1;button=left"));
        r.Step(4);
        Assert.Equal(1, r.In(() => Dm.num(ghost.z)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_basic_mobs_HUD_toggles_its_combat_mode_and_shows_its_stamina()
    {
        var (r, _) = Room(19202);
        var mouse = Play(r, r.In(() => Dm.@new<mob_living_basic_mouse>(locate(6, 2, 1))), "Mouse");
        client player = r.In(() => mouse.client);

        var toggle = Assert.IsType<atom_movable_screen_combattoggle_flashy>(Button(r, mouse, HUD_MOB_INTENTS));
        Assert.Equal(ui_basic_combat_toggle, r.In(() => toggle.screen_loc as string));
        bool before = r.In(() => Dm.truthy(mouse.combat_mode));
        r.Command(() => ClientSeam.Click(player, toggle, "icon-x=16;icon-y=16;left=1;button=left"));
        r.Step(2);
        Assert.NotEqual(before, r.In(() => Dm.truthy(mouse.combat_mode)));

        var stamina = Assert.IsType<atom_movable_screen_stamina>(Button(r, mouse, HUD_MOB_STAMINA));
        r.In(() => Waiting.NoSleep(mouse.adjust_stamina_loss(2)));
        r.Step(1);
        // living.dm:1467: stamina_[ceil(loss / (maxHealth * 0.2))]
        float loss = r.In(() => Dm.num(mouse.get_stamina_loss()));
        float maxHealth = r.In(() => Dm.num(mouse.maxHealth));
        Assert.True(loss > 0, "the mouse took stamina damage");
        Assert.Equal($"stamina_{(int)Math.Ceiling(loss / (maxHealth * 0.2f))}", r.In(() => stamina.icon_state as string));
        r.AssertNoRuntimes();
    }

    // A ghost of a player who joined at (x, y) and left the body.
    private static (mob_dead_observer Ghost, client Player) Ghost(AudioRoom r, mob_living_carbon_human body)
    {
        client player = r.In(() => body.client);
        r.In(() => body.ghostize(TRUE));
        r.Step(4);
        return (Assert.IsType<mob_dead_observer>(r.In(() => player.mob)), player);
    }

    [Fact]
    public void A_ghosts_HUD_boxes_stand_three_to_a_row_and_toggle_its_scanners_and_vision()
    {
        var (r, bob) = Room(19204);
        var (ghost, player) = Ghost(r, bob);

        // ghost.dm:17-19: valid_subtypesof(hudbox) in tg's order, at position_hudbox(i - 1)
        Type[] order =
        {
            typeof(atom_movable_screen_ghost_hudbox_health_scanner), typeof(atom_movable_screen_ghost_hudbox_chem_scanner),
            typeof(atom_movable_screen_ghost_hudbox_gas_scanner), typeof(atom_movable_screen_ghost_hudbox_ghost),
            typeof(atom_movable_screen_ghost_hudbox_data_huds), typeof(atom_movable_screen_ghost_hudbox_tray_icon),
            typeof(atom_movable_screen_ghost_hudbox_darkness_level),
        };
        for (int i = 1; i <= order.Length; i++)
        {
            atom box = Button(r, ghost, $"ghost_hudbox:{i}");
            Assert.IsType(order[i - 1], box);
            Assert.Equal($"SOUTH:{6 + (i - 1) / 3 * 16}, CENTER+5:{7 + (i - 1) % 3 * 15}", r.In(() => ((atom_movable)box).screen_loc as string));
            Assert.True(r.In(() => Dm.@in(box, ghost.client.screen)), $"box {i} is on the screen");
            // screen_objects/ghost.dm:82: the toggle's own picture over the box
            string picture = r.In(() => Dm.str(((atom_movable_screen_ghost_hudbox)box).hud_icon_state));
            Assert.Contains(picture, r.In(() => Dm.each(box.overlays).Select(o => o is string st ? st : Dm.str((o as IDmAppearance)?.icon_state)).ToList()));
        }

        // the health scanner box flips GHOST_HEALTH and lights up while it is on (screen_objects/ghost.dm:86-107)
        atom health = Button(r, ghost, "ghost_hudbox:1");
        bool scanning = r.In(() => Dm.truthy(Dm.bitand(ghost.ghost_hud_flags, GHOST_HEALTH)));
        r.Command(() => ClientSeam.Click(player, health, "icon-x=16;icon-y=16;left=1;button=left"));
        r.Step(2);
        Assert.NotEqual(scanning, r.In(() => Dm.truthy(Dm.bitand(ghost.ghost_hud_flags, GHOST_HEALTH))));
        Assert.Equal(scanning ? "smallbox" : "smallbox_active", r.In(() => health.icon_state as string));

        // the data HUDs box shows and hides the data HUDs (observer.dm:618)
        atom data = Button(r, ghost, "ghost_hudbox:5");
        bool huds = r.In(() => Dm.truthy(Dm.bitand(ghost.ghost_hud_flags, GHOST_DATA_HUDS)));
        Assert.Equal(huds ? "smallbox_active" : "smallbox", r.In(() => data.icon_state as string));
        r.Command(() => ClientSeam.Click(player, data, "icon-x=16;icon-y=16;left=1;button=left"));
        r.Step(2);
        Assert.NotEqual(huds, r.In(() => Dm.truthy(Dm.bitand(ghost.ghost_hud_flags, GHOST_DATA_HUDS))));
        Assert.Equal(huds ? "smallbox" : "smallbox_active", r.In(() => data.icon_state as string));

        // the darkness box cycles the lighting cutoff (observer.dm:520); the tray box runs a t-ray scan; neither ever lights up
        float cutoff = r.In(() => Dm.num(ghost.lighting_cutoff));
        atom darkness = Button(r, ghost, "ghost_hudbox:7");
        r.Command(() => ClientSeam.Click(player, darkness, "icon-x=16;icon-y=16;left=1;button=left"));
        r.Step(2);
        Assert.NotEqual(cutoff, r.In(() => Dm.num(ghost.lighting_cutoff)));
        Assert.Equal("smallbox", r.In(() => darkness.icon_state as string));
        atom tray = Button(r, ghost, "ghost_hudbox:6");
        r.Command(() => ClientSeam.Click(player, tray, "icon-x=16;icon-y=16;left=1;button=left"));
        r.Step(2);
        Assert.Equal("smallbox", r.In(() => tray.icon_state as string));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_player_slimes_HUD_shows_its_hunger_and_power()
    {
        var (r, _) = Room(19205);
        var slime = Play(r, r.In(() => Dm.@new<mob_living_basic_slime>(locate(6, 2, 1))), "Slime");
        var hunger = Assert.IsType<atom_movable_screen_hunger>(Button(r, slime, HUD_MOB_HUNGER));
        Assert.Equal(ui_slime_hunger, r.In(() => hunger.screen_loc as string));
        var power = Assert.IsType<atom_movable_screen_slime_power>(Button(r, slime, HUD_MOB_SLIME_POWER));
        Assert.Equal(ui_slime_powerlevel, r.In(() => power.screen_loc as string));
        Assert.True(r.In(() => Dm.@in(power, slime.client.screen)), "the power display is on the slime's screen");

        // life.dm:75: a change of power rewrites the display; from 7 up it shows the shock picture (screen_objects.dm:1375)
        (string text, string state) low = r.In(() =>
        {
            slime.adjust_power_level(-SLIME_MAX_POWER);
            slime.adjust_power_level(3);
            return (Dm.str(power.maptext), power.icon_state as string);
        });
        Assert.Contains($">3/{SLIME_MAX_POWER}<", low.text);
        Assert.Equal("slime_display", low.state);
        (string text, string state) high = r.In(() =>
        {
            slime.adjust_power_level(SLIME_MAX_POWER);
            return (Dm.str(power.maptext), power.icon_state as string);
        });
        Assert.Contains($">{SLIME_MAX_POWER}/{SLIME_MAX_POWER}<", high.text);
        Assert.Equal("slime_display_shock", high.state);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_soulscythe_spirits_HUD_shows_its_blood_and_its_combat_toggle()
    {
        var (r, _) = Room(19206);
        var spirit = Play(r, r.In(() => Dm.@new<mob_living_basic_soulscythe>(locate(6, 2, 1))), "Spirit");
        var blood = Assert.IsType<atom_movable_screen_blood_level>(Button(r, spirit, HUD_MOB_BLOOD_LEVEL));
        Assert.Equal(ui_blooddisplay, r.In(() => blood.screen_loc as string));
        var toggle = Assert.IsType<atom_movable_screen_combattoggle_flashy>(Button(r, spirit, HUD_MOB_INTENTS));
        Assert.Equal(ui_zonesel, r.In(() => toggle.screen_loc as string));

        // the blood display follows the spirit's blood every life tick
        r.Step(3 * Second);
        (string text, float volume) seen = r.In(() => (Dm.str(blood.maptext), Dm.num(spirit.get_blood_volume())));
        Assert.Contains($">{(int)MathF.Round(seen.volume)}<", seen.text);

        client player = r.In(() => spirit.client);
        bool before = r.In(() => Dm.truthy(spirit.combat_mode));
        r.Command(() => ClientSeam.Click(player, toggle, "icon-x=16;icon-y=16;left=1;button=left"));
        r.Step(2);
        Assert.NotEqual(before, r.In(() => Dm.truthy(spirit.combat_mode)));
        r.AssertNoRuntimes();
    }
}

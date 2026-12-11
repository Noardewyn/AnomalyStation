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
/// follows its stamina loss.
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
}

using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// The away missions' own props and mobs, in a small room: the one-way field, the thrower and the looping offset teleporter, the
/// murderdome's barricade, the Station Collision safe and its hints, the academy's wizard and trader, the museum's hidden keycard,
/// the mob buckler, and a food cart made in the round, whose packed table must not trip the icon smoothing.
/// </summary>
public class AwayMissionPropTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(13, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(2, 2, "Bob");
        r.Step(Second);
        return (r, feed, bob);
    }

    /// <summary>An atom as the map loader makes it: Initialize with mapload, then the late initializations.</summary>
    private static T Mapped<T>(AudioRoom r, int x, int y) where T : atom => r.In(() =>
    {
        float previous = SSatoms.initialized;
        SSatoms.initialized = INITIALIZATION_INNEW_MAPLOAD;
        T made = Dm.@new<T>(locate(x, y, 1));
        SSatoms.initialized = previous;
        foreach (atom late in Dm.each<atom>(SSatoms.late_loaders.Copy()))
            if (!QDELETED(late))
                late.LateInitialize();
        SSatoms.late_loaders.Cut();
        return made;
    });

    private static void MoveTo(AudioRoom r, atom_movable who, int x, int y) => r.In(() => Waiting.NoSleep(who.forceMove(locate(x, y, 1))));

    private static (float X, float Y) At(AudioRoom r, atom who) => r.In(() => (who.x, who.y));

    [Fact]
    public void A_food_cart_made_in_the_round_leaves_its_packed_table_unqueued_without_a_runtime()
    {
        var (r, _, _) = Room(18733);
        var cart = r.In(() => Dm.@new<obj_machinery_food_cart>(locate(6, 6, 1)));
        var table = r.In(() => Dm.locate<obj_structure_table_reinforced>(cart.contents));
        Assert.NotNull(table);
        r.In(() => Assert.Equal(0f, table.z));
        r.Step(Second);
        r.In(() => Assert.False(Dm.truthy(Dm.bitand(table.smoothing_flags, SMOOTH_QUEUED))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_one_way_field_lets_a_mover_in_only_from_the_side_its_direction_names()
    {
        var (r, _, bob) = Room(18734);
        var field = r.In(() => Dm.@new<obj_effect_oneway>(locate(6, 4, 1)));
        r.In(() => Waiting.NoSleep(field.setDir(NORTH)));
        r.In(() =>
        {
            // border_dir is the side the mover comes from, seen from the field's tile
            Assert.Equal(TRUE, Waiting.NoSleep(field.CanAllowThrough(bob, SOUTH)));
            Assert.Equal(FALSE, Waiting.NoSleep(field.CanAllowThrough(bob, NORTH)));
            Assert.Equal(FALSE, Waiting.NoSleep(field.CanAllowThrough(bob, EAST)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_thrower_flings_what_enters_it_its_tiles_and_lets_it_go()
    {
        var (r, _, bob) = Room(18735);
        r.In(() =>
        {
            var thrower = Dm.@new<obj_effect_step_trigger_thrower>(locate(3, 4, 1));
            thrower.direction = EAST;
            thrower.tiles = 3;
        });
        MoveTo(r, bob, 3, 4);
        r.In(() => Assert.True(HAS_TRAIT(bob, TRAIT_IMMOBILIZED)));
        r.Step(2 * Second);
        Assert.Equal((6f, 4f), At(r, bob));
        r.In(() => Assert.False(HAS_TRAIT(bob, TRAIT_IMMOBILIZED)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_offset_teleporter_carries_a_walker_around_the_loop_but_not_what_arrives_from_afar()
    {
        var (r, _, bob) = Room(18736);
        r.In(() =>
        {
            var loop = Dm.@new<obj_effect_step_trigger_teleporter_offset>(locate(8, 4, 1));
            loop.teleport_x_offset = -5;
        });
        MoveTo(r, bob, 7, 4);
        r.In(() => Waiting.Detach(bob.Move(locate(8, 4, 1), EAST)));
        r.Step(2);
        Assert.Equal((3f, 4f), At(r, bob));

        // teleported in from a tile that is not next to it: it stays
        MoveTo(r, bob, 8, 4);
        r.Step(2);
        Assert.Equal((8f, 4f), At(r, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_murderdome_barricade_leaves_a_dead_barrier_that_rebuilds_it_three_minutes_later()
    {
        var (r, _, _) = Room(18737);
        var barricade = r.In(() => Dm.@new<obj_structure_barricade_security_murderdome>(locate(6, 6, 1)));
        r.In(() =>
        {
            Waiting.NoSleep(barricade.atom_deconstruct());
            qdel(barricade);
        });
        r.Step();
        r.In(() =>
        {
            Assert.NotNull(Dm.locate<obj_effect_murderdome_dead_barricade>(locate(6, 6, 1)));
            Assert.Null(Dm.locate<obj_structure_barricade_security_murderdome>(locate(6, 6, 1)));
        });
        r.Step((int)(3 * MINUTES / Dm.num(world.tick_lag)) + 10);
        r.In(() =>
        {
            Assert.Null(Dm.locate<obj_effect_murderdome_dead_barricade>(locate(6, 6, 1)));
            Assert.NotNull(Dm.locate<obj_structure_barricade_security_murderdome>(locate(6, 6, 1)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_station_collision_safe_locks_with_the_five_digits_its_papers_hint_at()
    {
        var (r, _, _) = Room(18738);
        var safe = Mapped<obj_structure_secure_safe_sc_ssafe>(r, 6, 6); // a safe fills itself at mapload only
        var prison = r.In(() => Dm.@new<obj_item_paper_fluff_awaymissions_stationcollision_safehint_paper_prison>(locate(5, 6, 1)));
        r.In(() =>
        {
            string code = Dm.str(GLOB.sc_safecode1) + Dm.str(GLOB.sc_safecode2) + Dm.str(GLOB.sc_safecode3) + Dm.str(GLOB.sc_safecode4) + Dm.str(GLOB.sc_safecode5);
            Assert.Matches("^[0-9]{5}$", code);
            var lockable = safe.GetComponent(typeof(datum_component_lockable_storage)) as datum_component_lockable_storage;
            Assert.Equal(code, Dm.str(lockable.lock_code));
            Assert.Contains("'" + Dm.str(GLOB.sc_safecode1) + "**" + Dm.str(GLOB.sc_safecode4) + "*'", Dm.str(prison.default_raw_text));
            Assert.NotNull(Dm.locate<obj_item_gun_energy_mindflayer>(safe.contents));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_academy_wizard_holds_its_targeted_and_secondary_spells_and_a_blink_for_its_ai()
    {
        var (r, _, _) = Room(18739);
        var wizard = r.In(() => Dm.@new<mob_living_basic_wizard_classic>(locate(9, 6, 1)));
        r.Step();
        r.In(() =>
        {
            var controller = (datum_ai_controller)wizard.ai_controller;
            var targeted = Assert.IsType<datum_action_cooldown_spell_pointed_projectile_fireball_lesser>(controller.blackboard[BB_WIZARD_TARGETED_SPELL]);
            Assert.IsType<datum_action_cooldown_spell_aoe_magic_missile>(controller.blackboard[BB_WIZARD_SECONDARY_SPELL]);
            Assert.IsType<datum_action_cooldown_spell_teleport_radius_turf_blink_lesser>(controller.blackboard[BB_WIZARD_BLINK_SPELL]);
            Assert.Same(wizard, targeted.owner);
            Assert.False(Dm.truthy(Dm.bitand(targeted.spell_requirements, Dm.bitor(SPELL_REQUIRES_HUMAN, SPELL_REQUIRES_WIZARD_GARB))));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Mr_corporate_tells_a_customer_what_he_sells_and_keeps_his_shop_for_the_first_customer()
    {
        var (r, feed, bob) = Room(18740);
        var trader = r.In(() => Dm.@new<mob_living_basic_trader_mr_corporate>(locate(5, 2, 1)));
        r.Step();
        var shop = r.In(() => trader.GetComponent(typeof(datum_component_trader)) as datum_component_trader);
        Assert.NotNull(shop);
        r.In(() =>
        {
            Assert.True(Dm.truthy(length(shop.products)));
            Assert.True(Dm.truthy(length(shop.wanted_items)));
            Assert.IsType<datum_action_setup_shop>(((datum_ai_controller)trader.ai_controller).blackboard[BB_SETUP_SHOP]);
            Waiting.Detach(shop.trader_sells_what(bob));
        });
        r.Step();
        string chat = string.Join(" | ", feed.Chat.Select(c => c.Html));
        Assert.Contains("currently selling the following", chat);
        Assert.Contains("left in stock", chat);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_museum_cafeteria_keycard_hides_in_the_cistern_of_one_of_its_toilets()
    {
        var (r, _, _) = Room(18741);
        var first = Mapped<obj_structure_toilet_museum>(r, 8, 6);
        var second = Mapped<obj_structure_toilet_museum>(r, 10, 6);
        var card = Mapped<obj_item_keycard_cafeteria>(r, 9, 2);
        r.In(() =>
        {
            var toilet = Assert.IsAssignableFrom<obj_structure_toilet_museum>(card.loc);
            Assert.True(toilet == first || toilet == second);
            Assert.True(Dm.@in(card, toilet.cistern_items));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_mob_buckler_buckles_the_mobs_on_its_tile_to_the_first_seat_there()
    {
        var (r, _, _) = Room(18742);
        var chair = r.In(() => Dm.@new<obj_structure_chair>(locate(6, 6, 1)));
        var dummy = r.Dummy(6, 6);
        Mapped<obj_effect_mapping_helpers_mob_buckler>(r, 6, 6);
        r.In(() =>
        {
            Assert.Same(chair, dummy.buckled);
            Assert.Null(Dm.locate<obj_effect_mapping_helpers_mob_buckler>(locate(6, 6, 1)));
        });
        r.AssertNoRuntimes();
    }
}

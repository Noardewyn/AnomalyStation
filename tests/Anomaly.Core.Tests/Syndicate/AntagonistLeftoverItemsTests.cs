using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Syndicate;

/// <summary>
/// The syndicate's last weapons and small leftovers in a booted toy room: the bioterror dart and the ball of ants come filled;
/// the Ansem/SC's blows put lights out, its right click fires the underbarrel disruptor and it takes the disruptor with it when
/// it goes; the infected AI module makes an AI malfunction for the traitor who uses it and then is broken; the meteor ruleset
/// starts the meteor waves; the No Escape black hole stretches the flight, is announced and draws closer only while its beacon
/// rides the shuttle; the snowflake drone's camogear swaps between hat and mask; the radio recipes keep headsets out; a muzzled
/// caster's shouted spell fails.
/// </summary>
public class AntagonistLeftoverItemsTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed, bool allowAi = false)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.In(() =>
        {
            GLOB.station_levels_cache.len = 1;
            GLOB.station_levels_cache[1] = TRUE;
            (get_area(locate(5, 5, 1)) as area).requires_power = FALSE;
            if (allowAi)
            {
                // tg's shipped config allows the AI job (game_options.txt ALLOW_AI)
                Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_allow_ai), TRUE));
                SSjob.setup_occupations();
            }
        });
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Held<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item => r.In(() =>
    {
        T item = Dm.@new<T>(who.loc);
        Waiting.NoSleep(who.put_in_active_hand(item));
        return item;
    });

    [Fact]
    public void TheTypesAreLive()
    {
        foreach (Type type in new[]
        {
            typeof(obj_item_gun_ballistic_rifle_boltaction_harpoon), typeof(obj_item_gun_ballistic_automatic_pistol_clandestine_fisher),
            typeof(obj_item_ammo_casing_shotgun_dart_bioterror), typeof(obj_projectile_bullet_dart_ants), typeof(obj_item_malf_board),
            typeof(datum_dynamic_ruleset_roundstart_meteor), typeof(datum_shuttle_event_simple_spawner_black_hole_no_escape),
            typeof(obj_item_clothing_head_chameleon_drone), typeof(obj_item_clothing_mask_chameleon_drone),
            typeof(datum_action_item_action_chameleon_drone_randomise), typeof(datum_action_item_action_chameleon_drone_togglehatmask),
            typeof(datum_crafting_recipe_radio_containing), typeof(datum_crafting_recipe_radio_containing_radiogloves),
            typeof(datum_crafting_recipe_radio_containing_blackmarket_uplink),
        })
            Assert.False(Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false), type.Name + " is inert");
    }

    [Fact]
    public void TheBioterrorDartAndTheBallOfAntsComeFilled()
    {
        var (r, _, _) = Room(17115);
        r.In(() =>
        {
            var dart = Dm.@new<obj_item_ammo_casing_shotgun_dart_bioterror>(locate(5, 5, 1));
            var holder = dart.reagents as datum_reagents;
            Assert.Equal(30f, holder.maximum_volume);
            foreach (Type toxin in new[]
            {
                typeof(datum_reagent_consumable_ethanol_neurotoxin), typeof(datum_reagent_toxin_spore), typeof(datum_reagent_toxin_mutetoxin),
                typeof(datum_reagent_toxin_coniine), typeof(datum_reagent_toxin_sodium_thiopental),
            })
                Assert.Equal(6f, Dm.num(holder.get_reagent_amount(toxin)));

            var ants = Dm.@new<obj_projectile_bullet_dart_ants>(locate(5, 5, 1));
            Assert.Equal(40f, Dm.num((ants.reagents as datum_reagents).get_reagent_amount(typeof(datum_reagent_ants))));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheAnsemScsBlowsPutLightsOutAndItsRightClickFiresTheDisruptor()
    {
        var (r, feed, bob) = Room(17116);
        mob_living_carbon_human alice = r.Join(5, 4, "Alice");
        var pistol = Held<obj_item_gun_ballistic_automatic_pistol_clandestine_fisher>(r, bob);
        obj_item_gun_energy_recharge_fisher underbarrel = r.In(() => pistol.underbarrel);
        Assert.NotNull(underbarrel);
        Assert.Same(pistol, r.In(() => underbarrel.loc));

        var light = Held<obj_item_flashlight>(r, alice);
        r.Command(() => Waiting.Detach(light.toggle_light(alice)));
        r.Step(2);
        Assert.True(r.In(() => Dm.truthy(light.light_on)));
        r.Command(() => Waiting.Detach(pistol.afterattack(alice, bob)));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(light.light_on)), "a blow with the pistol disrupts the lights it hits");

        // the right click goes to the underbarrel disruptor: its charge is spent, the pistol's magazine is not
        float rounds = r.In(() => Dm.num(pistol.get_ammo(TRUE)));
        r.Command(() => Waiting.Detach(pistol.try_fire_gun(alice, bob, "right=1")));
        r.Step(Second);
        Assert.True(r.In(() => underbarrel.cell.charge < underbarrel.cell.maxcharge),
            "the disruptor fired");
        Assert.Equal(rounds, r.In(() => Dm.num(pistol.get_ammo(TRUE))));

        r.In(() => qdel(pistol));
        r.Step(2);
        Assert.True(r.In(() => QDELETED(underbarrel)), "the underbarrel goes with the pistol");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheInfectedModuleMakesAnAiMalfunctionForItsTraitorAndBreaks()
    {
        var (r, feed, bob) = Room(17117, allowAi: true);
        mob_living_carbon_human alice = r.Join(5, 5, "Alice");
        r.In(() => Waiting.Detach(alice.AIize(alice.client, FALSE)));
        r.Step(Second);
        var ai = r.In(() => Dm.each<mob_living_silicon_ai>(GLOB.ai_list).Single());
        var board = Held<obj_item_malf_board>(r, bob);

        // anyone but a traitor has no clue
        Assert.Equal(ITEM_INTERACT_BLOCKING, r.In(() => Waiting.NoSleep(board.interact_with_atom(ai, bob))));
        Assert.True(feed.Any("You have no clue how to use this thing."));
        Assert.Null(r.In(() => ai.mind.has_antag_datum(typeof(datum_antagonist_malf_ai))));

        r.In(() => Waiting.NoSleep(bob.mind.add_antag_datum(typeof(datum_antagonist_traitor))));
        r.Step(4);
        r.Command(() => Waiting.Detach(board.interact_with_atom(ai, bob)));
        r.Step(Second);
        r.In(() =>
        {
            var malf = Assert.IsType<datum_antagonist_malf_ai_infected>(ai.mind.has_antag_datum(typeof(datum_antagonist_malf_ai)));
            Assert.Same(bob.mind, malf.boss);
            Assert.Equal(100f, ai.malf_picker.processing_time);
            Assert.Equal("Broken AI Module", board.name);
            Assert.Equal("A law upload module, it is broken and non-functional.", board.desc);
        });
        Assert.True(feed.Any("You upload the virus to"));

        Assert.Equal(ITEM_INTERACT_BLOCKING, r.In(() => Waiting.NoSleep(board.interact_with_atom(ai, bob))));
        Assert.True(feed.Any("It's broken and non-functional"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheMeteorRulesetStartsTheMeteorWaves()
    {
        var (r, _, _) = Room(17118);
        r.In(() =>
        {
            GLOB.meteor_mode = null;
            var ruleset = Dm.@new<datum_dynamic_ruleset_roundstart_meteor>(SSdynamic.get_config());
            Waiting.NoSleep(ruleset.execute());
            Assert.NotNull(GLOB.meteor_mode);
            Assert.True(Dm.@in(GLOB.meteor_mode, SSprocessing.processing), "the meteor mode controller processes");
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheNoEscapeBlackHoleStretchesTheFlightAndComesOnlyWhileItsBeaconRidesTheShuttle()
    {
        var (r, feed, _) = Room(17119);
        var (port, hole) = r.In(() =>
        {
            var p = Dm.@new<obj_docking_port_mobile_emergency>(locate(2, 8, 1));
            SSshuttle.emergency = p;
            p.mode = SHUTTLE_ESCAPE;
            p.setTimer(600);
            var e = Dm.@new<datum_shuttle_event_simple_spawner_black_hole_no_escape>(p);
            e.spawning_turfs_hit = Dm.list(locate(9, 2, 1));
            e.spawning_turfs_miss = Dm.list(locate(9, 7, 1));
            return (p, e);
        });

        // activation: a minute more of flight, and the announcement five seconds later
        r.In(() => hole.event_process());
        Assert.InRange(r.In(() => Dm.num(port.timeLeft(1))), 1100f, 1200f);
        r.Step(6 * Second);
        Assert.True(feed.Any("gravitational field is affecting the region of space we are heading through"));

        // no beacon: its chance falls; a powered beacon off the escape shuttle makes it fall twice as fast
        r.In(() => hole.event_process());
        Assert.Equal(-2f, r.In(() => hole.spawn_probability_per_process));
        var beacon = r.In(() => Dm.@new<obj_machinery_power_singularity_beacon_syndicate_no_escape>(locate(8, 6, 1)));
        r.In(() =>
        {
            hole.beacon = beacon;
            beacon.active = TRUE;
            hole.event_process();
        });
        Assert.Equal(-2.25f, r.In(() => hole.spawn_probability_per_process));

        // once it rolls, the black hole comes and the event is done
        object cleared = r.In(() =>
        {
            hole.spawn_probability_per_process = 100;
            return hole.event_process();
        });
        Assert.Equal(SHUTTLE_EVENT_CLEAR, cleared);
        r.In(() =>
        {
            var singularity = Dm.each<obj_singularity_shuttle_event_no_escape>(Dm.world).Single();
            qdel(singularity);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSnowflakeDronesCamogearSwapsBetweenHatAndMask()
    {
        var (r, _, _) = Room(17120);
        var drone = r.In(() => Dm.@new<mob_living_basic_drone_snowflake>(locate(6, 6, 1)));
        r.Step(2);
        var hat = r.In(() => Assert.IsType<obj_item_clothing_head_chameleon_drone>(drone.head));
        Assert.True(r.In(() => HAS_TRAIT(hat, TRAIT_NODROP)), "the projection can't be dropped");
        var toggle = r.In(() => Dm.locate<datum_action_item_action_chameleon_drone_togglehatmask>(drone.actions) as datum_action_item_action_chameleon_drone_togglehatmask);
        Assert.NotNull(toggle);
        Assert.Equal("drone_camogear_helm", r.In(() => toggle.button_icon_state));
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(toggle.IsAvailable()))));

        r.Command(() => Waiting.Detach(toggle.do_effect()));
        r.Step(2);
        var mask = r.In(() => Assert.IsType<obj_item_clothing_mask_chameleon_drone>(drone.head));
        Assert.True(r.In(() => QDELETED(hat)), "the hat goes when it is dropped");
        var maskToggle = r.In(() => Dm.locate<datum_action_item_action_chameleon_drone_togglehatmask>(drone.actions) as datum_action_item_action_chameleon_drone_togglehatmask);
        Assert.Equal("drone_camogear_mask", r.In(() => maskToggle.button_icon_state));

        var randomise = r.In(() => Dm.locate<datum_action_item_action_chameleon_drone_randomise>(drone.actions) as datum_action_item_action_chameleon_drone_randomise);
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(randomise.do_effect()))));
        Assert.Same(mask, r.In(() => drone.head));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheRadioRecipesKeepHeadsetsAndIntercomsOut()
    {
        var (r, _, _) = Room(17121);
        r.In(() =>
        {
            var uplink = Dm.each<datum_crafting_recipe>(GLOB.crafting_recipes).OfType<datum_crafting_recipe_radio_containing_blackmarket_uplink>().Single();
            var gloves = Dm.each<datum_crafting_recipe>(GLOB.crafting_recipes).OfType<datum_crafting_recipe_radio_containing_radiogloves>().Single();
            Assert.Equal(typeof(obj_item_market_uplink_blackmarket), uplink.result);
            Assert.Same(uplink.blacklist, gloves.blacklist);
            Assert.True(Dm.truthy(uplink.blacklist[typeof(obj_item_radio_headset_syndicate)]));
            Assert.True(Dm.truthy(uplink.blacklist[typeof(obj_item_radio_intercom)]));
            Assert.False(Dm.truthy(uplink.blacklist[typeof(obj_item_radio)]));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMuzzledCastersShoutedSpellFails()
    {
        var (r, feed, bob) = Room(17122);
        datum_action_cooldown_spell_forcewall spell = null;
        r.In(() =>
        {
            var muzzle = Dm.@new<obj_item_clothing_mask_muzzle>(bob.loc);
            Waiting.NoSleep(bob.equip_to_slot_or_del(muzzle, ITEM_SLOT_MASK));
            spell = Dm.@new<datum_action_cooldown_spell_forcewall>(bob);
            spell.spell_requirements = 0; // no robes needed here
            Waiting.NoSleep(spell.Grant(bob));
        });
        float now = r.In(() => (float)Dm.world.time);
        r.Command(() => Waiting.Detach(spell.Trigger(bob)));
        r.Step(2);
        Assert.Null(r.In(() => Dm.locate<obj_effect_forcefield_wizard>(Dm.world)));
        Assert.True(feed.Any("Your mouth covering is making it difficult to say the correct words to cast"));
        // two seconds (20 deciseconds) from the failed invocation
        Assert.InRange(r.In(() => spell.next_use_time), now + 20, now + 21);
        r.AssertNoRuntimes();
    }
}

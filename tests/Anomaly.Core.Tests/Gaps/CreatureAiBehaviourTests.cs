using System;
using System.Collections.Generic;
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using Xunit;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The creatures' AI leaves: the instrument behaviours (generic_behaviors/setup_instrument.dm, play_instrument.dm,
/// keep_playing_instrument.dm) and the vibebot's song (vibebot_ai.dm:22), the ability leaf (hunt_target.dm:77, the festivus pole
/// charging an APC), the vent leaves (basic_ai_behaviors/ventcrawling.dm) and the hydroponics, stove and cultist targeting strategies.
/// </summary>
public class CreatureAiBehaviourTests
{
    private const int Second = 20;

    private static List<HeardSound> Notes(AudioRoom r, mob who) =>
        r.Sounds.Heard.Where(h => ReferenceEquals(h.Target, who) && h.File != null && h.File.Contains("instruments")).ToList();

    private static datum_ai_controller QuietController(AudioRoom r, mob_living pawn)
    {
        var controller = r.In(() => pawn.ai_controller as datum_ai_controller);
        r.In(() => Waiting.NoSleep(controller.force_ai_off()));
        return controller;
    }

    // the vibebot's piano synthesizer plays the legacy piano's note files (play_legacy.dm), which fexists finds in the host's sound
    // index: the toy room's test index lists only two of them
    private static void WithPianoNotes(AudioRoom r)
    {
        var lengths = new Dictionary<string, float>(TestSoundLengths.Lengths);
        foreach (char note in "ABCDEFG")
            foreach (string acc in new[] { "b", "n" })
                for (int oct = 1; oct <= 9; oct++)
                    lengths.TryAdd($"sound/runtime/instruments/piano/{note}{acc}{oct}.ogg", 20f);
        SoundLengths.Install(r.World, lengths);
    }

    // a switched-off bot is incapacitated (_bots.dm's on_toggle_traits) and its instrument refuses to play
    private static void SwitchOn(AudioRoom r, mob_living_basic_bot bot) => r.In(() =>
    {
        bot.bot_access_flags = Dm.bitand(bot.bot_access_flags, Dm.bitnot(BOT_COVER_LOCKED));
        bot.set_mode_flags(Dm.bitor(bot.bot_mode_flags, BOT_MODE_ON));
        bot.turn_on();
    });

    [Fact]
    public void TheVibebotPlaysItsCheerSongToItsPartyTargetAndStopsAfterTenSeconds()
    {
        var r = new AudioRoom(11, 9, seed: 16501);
        WithPianoNotes(r);
        mob_living_carbon_human bob = r.Join(5, 4, "Bob");
        var bot = r.In(() => Dm.@new<mob_living_basic_bot_vibebot>(locate(4, 4, 1)));
        r.Step(Second);
        SwitchOn(r, bot);
        var controller = QuietController(r, bot);
        var piano = r.In(() => controller.blackboard[BB_SONG_INSTRUMENT] as obj_item_instrument_piano_synth);
        Assert.NotNull(piano);
        r.Sounds.Heard.Clear();
        r.In(() => controller.set_blackboard_key(BB_VIBEBOT_PARTY_TARGET, bob));
        Assert.Equal(TRUE, r.In(() => piano.song.playing));
        string first = r.In(() => Dm.str(piano.song.lines[1]));
        Assert.StartsWith("E4/0.5,B4-G4/0.5", first); // the cheer song, its BPM line parsed out
        r.Step(3 * Second);
        Assert.True(Notes(r, bob).Count >= 3, "Bob hears the piano: " + r.Sounds.Dump());
        r.Step(8 * Second);
        Assert.Equal(FALSE, r.In(() => piano.song.playing)); // the 10 s timer stops it
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnEmaggedVibebotPlaysTheGrimSong()
    {
        var r = new AudioRoom(11, 9, seed: 16502);
        mob_living_carbon_human bob = r.Join(5, 4, "Bob");
        var bot = r.In(() => Dm.@new<mob_living_basic_bot_vibebot>(locate(4, 4, 1)));
        r.Step(Second);
        SwitchOn(r, bot);
        var controller = QuietController(r, bot);
        var piano = r.In(() => controller.blackboard[BB_SONG_INSTRUMENT] as obj_item_instrument_piano_synth);
        r.In(() =>
        {
            bot.bot_access_flags = Dm.bitor(bot.bot_access_flags, BOT_COVER_EMAGGED);
            controller.set_blackboard_key(BB_VIBEBOT_PARTY_TARGET, bob);
        });
        Assert.Equal(TRUE, r.In(() => piano.song.playing));
        Assert.StartsWith("G5/0.5,C#7-F#5/1.08", r.In(() => Dm.str(piano.song.lines[1])));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheInstrumentLeavesLoadPlayAndWatchAMouseSong()
    {
        var r = new AudioRoom(11, 9, seed: 16503);
        mob_living_carbon_human bob = r.Join(6, 4, "Bob");
        var mouse = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(4, 4, 1)));
        var synth = r.In(() => Dm.@new<obj_item_instrument_piano_synth>(locate(5, 4, 1)));
        r.Step(Second);
        var controller = QuietController(r, mouse);
        var (setup, play, keep) = r.In(() =>
        {
            controller.set_blackboard_key(BB_SONG_INSTRUMENT, synth);
            var s = Dm.@new<datum_bt_node_ai_behavior_setup_instrument>();
            s.song_instrument_key = BB_SONG_INSTRUMENT;
            s.song_lines_key = BB_SONG_LINES;
            var p = Dm.@new<datum_bt_node_ai_behavior_play_instrument>();
            p.song_instrument_key = BB_SONG_INSTRUMENT;
            var k = Dm.@new<datum_bt_node_ai_behavior_keep_playing_instrument>();
            k.song_instrument_key = BB_SONG_INSTRUMENT;
            foreach (datum_bt_node node in new datum_bt_node[] { s, p, k })
                node.owning_controller = controller;
            return (s, p, k);
        });
        Assert.NotNull(r.In(() => controller.blackboard[BB_SONG_LINES]));

        // nothing loaded yet: the watcher asks for a setup
        Assert.True(Dm.truthy(Dm.bitand(r.In(() => keep.perform(0.1f, controller)), AI_BEHAVIOR_FAILED)));
        Assert.True(Dm.truthy(Dm.bitand(r.In(() => setup.perform(0.1f, controller)), AI_BEHAVIOR_SUCCEEDED)));
        Assert.Equal(10f, r.In(() => Dm.num(synth.song.repeat)));
        Assert.Equal(r.In(() => synth.song.max_volume - 10), r.In(() => Dm.num(synth.song.volume)));
        Assert.True(r.In(() => synth.song.lines.len) > 0);
        // loaded but silent: still a failure
        Assert.True(Dm.truthy(Dm.bitand(r.In(() => keep.perform(0.1f, controller)), AI_BEHAVIOR_FAILED)));

        r.Sounds.Heard.Clear();
        Assert.True(Dm.truthy(Dm.bitand(r.In(() => play.perform(0.1f, controller)), AI_BEHAVIOR_SUCCEEDED)));
        Assert.Equal(50f, r.In(() => Dm.num(synth.song.volume)));
        Assert.Equal(TRUE, r.In(() => synth.song.playing));
        Assert.True(Dm.truthy(Dm.bitand(r.In(() => keep.perform(0.1f, controller)), AI_BEHAVIOR_SUCCEEDED)));
        r.Step(2 * Second);
        Assert.NotEmpty(Notes(r, bob));

        // the instrument is gone: the watcher forgets it
        r.In(() => qdel(synth));
        Assert.True(Dm.truthy(Dm.bitand(r.In(() => keep.perform(0.1f, controller)), AI_BEHAVIOR_FAILED)));
        Assert.Null(r.In(() => controller.blackboard[BB_SONG_INSTRUMENT]));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMouseFindsASynthOnTheFloorAndPlaysItsSong()
    {
        var r = new AudioRoom(11, 9, seed: 16509);
        r.In(() =>
        {
            // a station hallway: there tg's get_active_ai_status keeps the AI awake with no player near (as EventsE1aTests)
            GLOB.station_levels_cache.len = 1;
            GLOB.station_levels_cache[1] = TRUE;
            var hall = Dm.@new<area_station_hallway_primary_central>();
            foreach (turf t in Dm.each<turf>(block(2, 2, 1, 10, 8, 1)))
                t.change_area((area)t.loc, hall);
            hall.requires_power = FALSE;
        });
        var mouse = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(3, 4, 1)));
        var synth = r.In(() => Dm.@new<obj_item_instrument_piano_synth>(locate(6, 4, 1)));
        bool playing = false;
        for (int i = 0; i < 60 && !playing; i++)
        {
            r.Step(Second / 2);
            playing = r.In(() => Dm.truthy(synth.song.playing));
        }
        Assert.True(playing, "the mouse's tree walked to the synth and played it; instrument key "
            + r.In(() => ((datum_ai_controller)mouse.ai_controller).blackboard[BB_SONG_INSTRUMENT]) + ", mouse at "
            + r.In(() => mouse.x + "," + mouse.y) + ", lines " + r.In(() => Dm.length(synth.song.lines)) + ", ai status "
            + r.In(() => ((datum_ai_controller)mouse.ai_controller).ai_status));
        Assert.Same(synth, r.In(() => ((datum_ai_controller)mouse.ai_controller).blackboard[BB_SONG_INSTRUMENT]));
        Assert.True(r.In(() => Dm.num(synth.song.repeat)) > 0, "set up to repeat");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheFestivusPoleUsesItsAbilityToChargeAnApc()
    {
        obj_machinery_power_apc apc = null;
        var r = new AudioRoom(11, 9, seed: 16504, mapExtras: w =>
        {
            apc = Dm.@new<obj_machinery_power_apc_auto_name_directional_south>(locate(5, 4, 1));
        });
        var pole = r.In(() => Dm.@new<mob_living_basic_festivus>(locate(4, 4, 1)));
        r.Step(Second);
        var controller = QuietController(r, pole);
        r.In(() => apc.cell.charge = 0);
        var leaf = r.In(() =>
        {
            var node = Dm.@new<datum_bt_node_ai_behavior_hunt_target_use_ability_on_target>();
            node.target_key = BB_LOW_PRIORITY_HUNTING_TARGET;
            node.ability_key = BB_FESTIVE_APC;
            node.owning_controller = controller;
            controller.set_blackboard_key(BB_LOW_PRIORITY_HUNTING_TARGET, apc);
            return node;
        });
        var ability = r.In(() => controller.blackboard[BB_FESTIVE_APC] as datum_action_cooldown_mob_cooldown_charge_apc);
        Assert.NotNull(ability);
        r.In(() => leaf.perform(0.1f, controller));
        r.Step(2);
        Assert.True(r.In(() => Dm.num(apc.cell.charge)) > 0, "the pole's charge reached the APC's cell");
        Assert.True(r.In(() => Dm.num(ability.next_use_time)) > r.In(() => world.time), "the ability went on cooldown");
        Assert.True(r.In(() => Dm.truthy(leaf.async_finished)));
        r.In(() => Waiting.NoSleep(leaf.finish_action(controller, TRUE))); // the controller's part, its tree being off
        Assert.Null(r.In(() => controller.blackboard[BB_LOW_PRIORITY_HUNTING_TARGET])); // always_reset_target
        Assert.Null(r.In(() => leaf.hunt_async_ability));

        // on cooldown the leaf fails at once
        r.In(() => controller.set_blackboard_key(BB_LOW_PRIORITY_HUNTING_TARGET, apc));
        object again = r.In(() => leaf.perform(0.1f, controller));
        Assert.True(Dm.truthy(Dm.bitand(again, AI_BEHAVIOR_FAILED)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMouseCrawlsIntoOneVentAndOutOfTheOtherEndOfThePipe()
    {
        const int Y = 4;
        var r = new AudioRoom(13, 9, seed: 16505);
        r.Step(Second);
        var (entry, exit) = r.In(() =>
        {
            var a = Dm.@new<obj_machinery_atmospherics_components_unary_vent_pump_on>(locate(3, Y, 1), TRUE, EAST);
            var made = new List<object> { a };
            for (int x = 4; x <= 8; x++)
                made.Add(Dm.@new<obj_machinery_atmospherics_pipe_smart>(locate(x, Y, 1), TRUE, EAST));
            var b = Dm.@new<obj_machinery_atmospherics_components_unary_vent_pump_on>(locate(9, Y, 1), TRUE, WEST);
            made.Add(b);
            SSair.setup_template_machinery(Dm.list(made.ToArray()));
            return (a, b);
        });
        r.Step(Second);
        Assert.NotNull(r.In(() => entry.parents[1] as datum_pipeline));
        var mouse = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(3, Y + 1, 1)));
        r.Step(Second);
        var controller = QuietController(r, mouse);
        var (enter, leave) = r.In(() =>
        {
            var e = Dm.@new<datum_bt_node_ai_behavior_enter_vent>();
            var x = Dm.@new<datum_bt_node_ai_behavior_exit_vent>();
            e.owning_controller = controller;
            x.owning_controller = controller;
            controller.set_blackboard_key(BB_ENTRY_VENT_TARGET, entry);
            controller.set_blackboard_key(BB_LOWER_VENT_TIME_LIMIT, 0.5f * SECONDS);
            controller.set_blackboard_key(BB_UPPER_VENT_TIME_LIMIT, 1 * SECONDS);
            return (e, x);
        });

        object result = r.In(() => enter.perform(0.1f, controller));
        Assert.Equal(AI_BEHAVIOR_DELAY, Dm.num(result)); // the crawl runs off the tick
        Assert.NotNull(r.In(() => controller.blackboard[BB_EXIT_VENT_TARGET]));
        for (int i = 0; i < 10 * Second && !r.In(() => HAS_TRAIT(mouse, TRAIT_MOVE_VENTCRAWLING)); i++)
            r.Step(1);
        Assert.True(r.In(() => HAS_TRAIT(mouse, TRAIT_MOVE_VENTCRAWLING)), "the mouse is in the pipes");
        result = r.In(() => enter.perform(0.1f, controller));
        Assert.True(Dm.truthy(Dm.bitand(result, AI_BEHAVIOR_SUCCEEDED)));
        Assert.NotNull(r.In(() => controller.blackboard[BB_VENT_ENTRY_TIME]));
        r.In(() => Waiting.NoSleep(enter.finish_action(controller, TRUE)));

        // it waits its random stay, then climbs out of the vent it chose
        r.In(() => controller.set_blackboard_key(BB_EXIT_VENT_TARGET, exit));
        Assert.Equal(TRUE, r.In(() => Waiting.NoSleep(leave.setup(controller))));
        Assert.Equal(AI_BEHAVIOR_DELAY, Dm.num(r.In(() => leave.perform(0.1f, controller))));
        r.Step(Second + 1);
        r.In(() => leave.perform(0.1f, controller));
        for (int i = 0; i < 10 * Second && r.In(() => HAS_TRAIT(mouse, TRAIT_MOVE_VENTCRAWLING)); i++)
            r.Step(1);
        Assert.False(r.In(() => HAS_TRAIT(mouse, TRAIT_MOVE_VENTCRAWLING)), "the mouse left the pipes");
        Assert.Same(r.In(() => exit.loc), r.In(() => mouse.loc));
        Assert.True(Dm.truthy(Dm.bitand(r.In(() => leave.perform(0.1f, controller)), AI_BEHAVIOR_SUCCEEDED)));
        r.In(() => Waiting.NoSleep(leave.finish_action(controller, TRUE)));
        Assert.Null(r.In(() => controller.blackboard[BB_ENTRY_VENT_TARGET]));
        Assert.False(r.In(() => mouse.stat == DEAD));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMouseStuckInThePipesPastItsGiveUpTimeDies()
    {
        var r = new AudioRoom(11, 9, seed: 16506);
        var vent = r.In(() => Dm.@new<obj_machinery_atmospherics_components_unary_vent_pump_on>(locate(4, 4, 1)));
        var mouse = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(5, 4, 1)));
        r.Step(Second);
        var controller = QuietController(r, mouse);
        var leave = r.In(() =>
        {
            var x = Dm.@new<datum_bt_node_ai_behavior_exit_vent>();
            x.owning_controller = controller;
            controller.set_blackboard_key(BB_ENTRY_VENT_TARGET, vent);
            controller.set_blackboard_key(BB_EXIT_VENT_TARGET, vent);
            controller.set_blackboard_key(BB_VENT_ENTRY_TIME, world.time);
            controller.set_blackboard_key(BB_LOWER_VENT_TIME_LIMIT, 60 * SECONDS);
            controller.set_blackboard_key(BB_UPPER_VENT_TIME_LIMIT, 60 * SECONDS);
            controller.set_blackboard_key(BB_TIME_TO_GIVE_UP_ON_VENT_PATHING, 2 * SECONDS);
            return x;
        });
        r.In(() => Waiting.NoSleep(leave.setup(controller)));
        Assert.Equal(AI_BEHAVIOR_DELAY, Dm.num(r.In(() => leave.perform(0.1f, controller)))); // still waiting its stay out
        r.Step(3 * Second);
        object result = r.In(() => leave.perform(0.1f, controller));
        Assert.True(Dm.truthy(Dm.bitand(result, AI_BEHAVIOR_FAILED)));
        Assert.True(r.In(() => mouse.stat == DEAD || QDELETED(mouse)), "past its give-up time the client-less mouse dies (suicide_pill)");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheHydroponicsStoveAndCultistStrategiesPickTheirTargets()
    {
        var r = new AudioRoom(11, 9, seed: 16507);
        mob_living_carbon_human bob = r.Join(7, 4, "Bob");
        var mob = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(4, 4, 1)));
        var tray = r.In(() => Dm.@new<obj_machinery_hydroponics_constructable>(locate(5, 4, 1)));
        var oven = r.In(() => Dm.@new<obj_machinery_oven_range>(locate(4, 6, 1)));
        r.Step(Second);
        var controller = QuietController(r, mob);
        bool Valid<T>(atom target) where T : datum_targeting_strategy =>
            r.In(() => Dm.truthy(Waiting.NoSleep(Dm.@new<T>().is_valid_target(mob, target, 7, controller))));

        // an empty tray is no target
        Assert.False(Valid<datum_targeting_strategy_beamable_hydro>(tray));
        Assert.False(Valid<datum_targeting_strategy_sniffable_hydro>(tray));
        Assert.False(Valid<datum_targeting_strategy_treatable_hydro>(tray));
        r.In(() =>
        {
            Waiting.NoSleep(tray.set_seed(Dm.@new<obj_item_seeds_tomato>(tray)));
            tray.plant_health = tray.myseed.endurance;
            tray.waterlevel = 100;
            tray.weedlevel = 0;
            controller.set_blackboard_key(BB_WATERLEVEL_THRESHOLD, 15);
            controller.set_blackboard_key(BB_WEEDLEVEL_THRESHOLD, 3);
        });
        Assert.False(Valid<datum_targeting_strategy_beamable_hydro>(tray)); // healthy
        Assert.True(Valid<datum_targeting_strategy_sniffable_hydro>(tray));
        Assert.False(Valid<datum_targeting_strategy_treatable_hydro>(tray)); // watered and clean
        r.In(() => { tray.plant_health = 1; tray.weedlevel = 6; });
        Assert.True(Valid<datum_targeting_strategy_beamable_hydro>(tray));
        Assert.False(Valid<datum_targeting_strategy_sniffable_hydro>(tray)); // too weedy to sniff
        Assert.True(Valid<datum_targeting_strategy_treatable_hydro>(tray)); // weeds to pull
        r.In(() => { tray.weedlevel = 0; tray.waterlevel = 0; });
        Assert.False(Valid<datum_targeting_strategy_treatable_hydro>(tray)); // dry, but no watering can in paw
        r.In(() => Dm.@new<obj_item_reagent_containers_cup_watering_can>(mob));
        Assert.True(Valid<datum_targeting_strategy_treatable_hydro>(tray));

        // the stove: a closed oven whose tray holds only finished goods
        Assert.False(Valid<datum_targeting_strategy_finished_stove>(oven)); // no tray
        var baked = r.In(() =>
        {
            oven.add_tray_to_oven(Dm.@new<obj_item_plate_oven_tray>(oven)); // a mapped oven's tray
            var food = Dm.@new<obj_item_food_bread_plain>(oven.used_tray);
            oven.open = FALSE;
            return food;
        });
        Assert.True(Valid<datum_targeting_strategy_finished_stove>(oven));
        r.In(() => ADD_TRAIT(baked, TRAIT_BAKEABLE, "test"));
        Assert.False(Valid<datum_targeting_strategy_finished_stove>(oven)); // still baking

        // the cult pets' friends: a carbon cultist only
        Assert.False(Valid<datum_targeting_strategy_befriendable_cultist>(bob));
        Assert.False(Valid<datum_targeting_strategy_befriendable_cultist>(tray));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheNewLeavesAndStrategiesAreCreatedAndDestroyedCleanly()
    {
        var r = new AudioRoom(9, 9, seed: 16508);
        foreach (Type type in new[]
        {
            typeof(datum_bt_node_ai_behavior_setup_instrument), typeof(datum_bt_node_ai_behavior_play_instrument),
            typeof(datum_bt_node_ai_behavior_keep_playing_instrument), typeof(datum_bt_node_ai_behavior_hunt_target_use_ability_on_target),
            typeof(datum_bt_node_ai_behavior_enter_vent), typeof(datum_bt_node_ai_behavior_exit_vent),
            typeof(datum_targeting_strategy_beamable_hydro), typeof(datum_targeting_strategy_sniffable_hydro),
            typeof(datum_targeting_strategy_treatable_hydro), typeof(datum_targeting_strategy_befriendable_cultist),
            typeof(datum_targeting_strategy_finished_stove),
        })
        {
            datum made = r.In(() => Dm.@new(type) as datum);
            Assert.False(InertSeam.IsInertType(type), type.Name);
            r.In(() => qdel(made));
            r.Step(1);
        }
        r.AssertNoRuntimes();
    }
}

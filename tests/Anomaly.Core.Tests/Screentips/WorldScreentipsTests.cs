using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Screentips;

/// <summary>
/// tg's screentips of the world's machines, structures and turfs: each type registers its context (register_context or the tool,
/// bare-hand and item-typecheck elements) at its Initialize, and a hover asks it through the same signals tg's on_mouse_enter sends
/// (<see cref="HintExtras.Context"/>), for an empty hand and for the held tools tg names.
/// </summary>
public class WorldScreentipsTests
{
    private static readonly Type[] Tools =
    [
        typeof(obj_item_wrench), typeof(obj_item_screwdriver), typeof(obj_item_crowbar), typeof(obj_item_weldingtool),
        typeof(obj_item_wirecutters), typeof(obj_item_multitool), typeof(obj_item_shovel),
    ];

    // every type whose context these screentips register; the tram's controller needs a tram and is left to its own tests, and the
    // guideway sensor and the destination sign translate tg's add_context but, as in tg, never register it
    private static readonly Type[] WorldTypes =
    [
        typeof(obj_structure_grille), typeof(obj_structure_table), typeof(obj_structure_table_reinforced), typeof(obj_structure_sign_poster_random),
        typeof(obj_machinery_atmospherics_components_unary_outlet_injector), typeof(obj_machinery_atmospherics_components_unary_vent_pump),
        typeof(obj_machinery_airalarm), typeof(obj_machinery_portable_atmospherics_canister), typeof(obj_machinery_portable_atmospherics_pump),
        typeof(obj_machinery_atmos_shield_gen), typeof(obj_machinery_atmospherics_components_binary_crystallizer), typeof(obj_machinery_electrolyzer),
        typeof(obj_machinery_big_manipulator), typeof(obj_machinery_plumbing_buffer), typeof(obj_machinery_plumbing_disposer),
        typeof(obj_machinery_iv_drip_plumbing), typeof(obj_machinery_vending_cola), typeof(obj_structure_desk_bell), typeof(obj_structure_closet_body_bag),
        typeof(obj_structure_closet_crate_grave), typeof(obj_machinery_smoke_machine), typeof(obj_machinery_hydroponics_constructable),
        typeof(obj_machinery_seed_extractor), typeof(obj_structure_fermenting_barrel), typeof(obj_machinery_fax), typeof(obj_effect_weakpoint),
        typeof(obj_machinery_chem_heater), typeof(obj_machinery_chem_mass_spec), typeof(obj_machinery_chem_master), typeof(obj_machinery_reagentgrinder),
        typeof(obj_structure_chem_separator), typeof(obj_machinery_medipen_refiller), typeof(obj_structure_bedsheetbin), typeof(obj_machinery_conveyor),
        typeof(obj_machinery_conveyor_switch), typeof(obj_machinery_ai_law_rack), typeof(obj_machinery_transport_crossing_signal),
        typeof(obj_structure_tram), typeof(obj_structure_tram_spoiler),
        typeof(obj_structure_sign_tram_plate), typeof(obj_machinery_ltsrbt), typeof(obj_machinery_computer_camera_advanced_xenobio),
        typeof(obj_machinery_restaurant_portal_restaurant), typeof(obj_machinery_pdapainter), typeof(obj_machinery_photobooth), typeof(obj_item_surgery_tray),
        typeof(obj_machinery_air_sensor), typeof(obj_item_air_sensor), typeof(obj_structure_railing), typeof(obj_structure_safe),
        typeof(obj_machinery_power_portagrav), typeof(obj_structure_barricade_wooden), typeof(obj_machinery_space_heater), typeof(obj_machinery_light),
        typeof(obj_machinery_firealarm),
    ];

    private static string Label(DmList context, string key) => context != null && Dm.@in(key, context) ? Dm.str(context[key]) : null;

    [Fact]
    public void Every_world_type_with_screentips_answers_an_empty_hand_or_a_held_tool()
    {
        var r = new AudioRoom(7, 7, seed: 15201);
        mob_living_carbon_human user = r.Dummy(2, 2);
        var silent = new List<string>();
        r.In(() =>
        {
            DmList tools = Dm.list();
            foreach (Type tool in Tools)
                Dm.append(tools, Dm.@new(tool, locate(2, 2, 1)));
            foreach (Type type in WorldTypes)
            {
                atom target = (atom)Dm.@new(type, locate(3, 2, 1));
                Assert.True(Dm.truthy(Dm.bitand(target.flags_1, HAS_CONTEXTUAL_SCREENTIPS_1)), $"{type.Name} registered no context");
                bool answered = HintExtras.Context(target, user, null) != null;
                foreach (obj_item tool in Dm.each<obj_item>(tools))
                    answered |= HintExtras.Context(target, user, tool) != null;
                if (!answered)
                    silent.Add(type.Name);
                qdel(target);
            }
        });
        // the seed extractor answers only produce and a plant bag with seeds (seed_extractor.dm:62)
        Assert.Equal(new[] { nameof(obj_machinery_seed_extractor) }, silent);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_wall_names_its_wall_support_and_a_table_its_flip_and_tools()
    {
        var r = new AudioRoom(7, 7, seed: 15202);
        mob_living_carbon_human user = r.Dummy(2, 2);
        r.In(() =>
        {
            turf wall = locate(3, 3, 1);
            Waiting.NoSleep(wall.ChangeTurf(typeof(turf_closed_wall)));
            wall = locate(3, 3, 1);
            var rods = Dm.@new<obj_item_stack_rods>(locate(2, 2, 1));
            var welder = Dm.@new<obj_item_weldingtool>(locate(2, 2, 1));
            var wrench = Dm.@new<obj_item_wrench>(locate(2, 2, 1));
            var screwdriver = Dm.@new<obj_item_screwdriver>(locate(2, 2, 1));
            var wirecutters = Dm.@new<obj_item_wirecutters>(locate(2, 2, 1));
            Assert.Equal("Build Wall Support", Label(HintExtras.Context(wall, user, rods), SCREENTIP_CONTEXT_LMB));
            Assert.Null(HintExtras.Context(wall, user, welder)); // tg's wall names no welder action (walls.dm:63)

            var table = Dm.@new<obj_structure_table>(locate(3, 2, 1));
            Assert.Equal("Flip", Label(HintExtras.Context(table, user, null), SCREENTIP_CONTEXT_RMB));
            Assert.Equal("Deconstruct", Label(HintExtras.Context(table, user, wrench), SCREENTIP_CONTEXT_RMB));
            Assert.Equal("Disassemble", Label(HintExtras.Context(table, user, screwdriver), SCREENTIP_CONTEXT_RMB));
            qdel(table);
            var reinforced = Dm.@new<obj_structure_table_reinforced>(locate(3, 2, 1));
            Assert.Equal("Weaken", Label(HintExtras.Context(reinforced, user, welder), SCREENTIP_CONTEXT_RMB));
            Assert.Null(Label(HintExtras.Context(reinforced, user, wrench), SCREENTIP_CONTEXT_RMB)); // welded on: no deconstruction yet
            qdel(reinforced);

            var grille = Dm.@new<obj_structure_grille>(locate(3, 2, 1));
            Assert.Equal("Deconstruct", Label(HintExtras.Context(grille, user, wirecutters), SCREENTIP_CONTEXT_RMB));
            Assert.Equal("Unanchor", Label(HintExtras.Context(grille, user, screwdriver), SCREENTIP_CONTEXT_LMB));
            qdel(grille);

            var railing = Dm.@new<obj_structure_railing>(locate(3, 2, 1));
            Assert.Equal("Repair", Label(HintExtras.Context(railing, user, welder), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Anchor/Unanchor", Label(HintExtras.Context(railing, user, wrench), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Deconstruct", Label(HintExtras.Context(railing, user, wirecutters), SCREENTIP_CONTEXT_LMB));
            qdel(railing);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_machines_name_tgs_hand_and_tool_actions()
    {
        var r = new AudioRoom(7, 7, seed: 15203);
        mob_living_carbon_human user = r.Dummy(2, 2);
        r.In(() =>
        {
            var wrench = Dm.@new<obj_item_wrench>(locate(2, 2, 1));
            var screwdriver = Dm.@new<obj_item_screwdriver>(locate(2, 2, 1));
            var welder = Dm.@new<obj_item_weldingtool>(locate(2, 2, 1));
            var multitool = Dm.@new<obj_item_multitool>(locate(2, 2, 1));
            atom At<T>() where T : atom => Dm.@new<T>(locate(3, 2, 1));

            atom @switch = At<obj_machinery_conveyor_switch>();
            DmList context = HintExtras.Context(@switch, user, null);
            Assert.Equal(("Toggle forwards", "Toggle backwards"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            context = HintExtras.Context(@switch, user, multitool);
            Assert.Equal(("Set speed", "View wires"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            qdel(@switch);

            atom belt = At<obj_machinery_conveyor>();
            context = HintExtras.Context(belt, user, wrench);
            Assert.Equal(("Rotate conveyor belt clockwise", "Rotate conveyor belt counterclockwise"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            qdel(belt);

            atom master = At<obj_machinery_chem_master>();
            Assert.Equal("Remove beaker", Label(HintExtras.Context(master, user, null), SCREENTIP_CONTEXT_RMB));
            Assert.Equal("Open panel", Label(HintExtras.Context(master, user, screwdriver), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Unanchor", Label(HintExtras.Context(master, user, wrench), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Insert beaker", Label(HintExtras.Context(master, user, Dm.@new<obj_item_reagent_containers_cup_beaker>(locate(2, 2, 1))), SCREENTIP_CONTEXT_LMB));
            qdel(master);

            atom heater = At<obj_machinery_space_heater>();
            Assert.Equal("Toggle power", Label(HintExtras.Context(heater, user, null), SCREENTIP_CONTEXT_RMB));
            Assert.Equal("Open hatch", Label(HintExtras.Context(heater, user, screwdriver), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Anchor", Label(HintExtras.Context(heater, user, wrench), SCREENTIP_CONTEXT_LMB));
            qdel(heater);

            atom light = At<obj_machinery_light>();
            Assert.Equal("Remove bulb", Label(HintExtras.Context(light, user, null), SCREENTIP_CONTEXT_RMB));
            qdel(light);

            atom vent = At<obj_machinery_atmospherics_components_unary_vent_pump>();
            Assert.Equal("Log to link later with air sensor", Label(HintExtras.Context(vent, user, multitool), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Repair", Label(HintExtras.Context(vent, user, screwdriver), SCREENTIP_CONTEXT_LMB));
            qdel(vent);

            atom injector = At<obj_machinery_atmospherics_components_unary_outlet_injector>();
            context = HintExtras.Context(injector, user, null);
            Assert.Equal(("Turn on", "Maximize transfer rate"), (Label(context, SCREENTIP_CONTEXT_CTRL_LMB), Label(context, SCREENTIP_CONTEXT_ALT_LMB)));
            Assert.Equal("Log to link later with air sensor", Label(HintExtras.Context(injector, user, multitool), SCREENTIP_CONTEXT_LMB));
            qdel(injector);

            atom sensor = At<obj_machinery_air_sensor>();
            context = HintExtras.Context(sensor, user, multitool);
            Assert.Equal(("Link logged injectors/vents", "Reset all I/O ports"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            qdel(sensor);

            atom canister = At<obj_machinery_portable_atmospherics_canister>();
            context = HintExtras.Context(canister, user, welder);
            Assert.Equal(("Repair", "Dismantle"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            Assert.Equal("Open hatch", Label(HintExtras.Context(canister, user, screwdriver), SCREENTIP_CONTEXT_LMB));
            qdel(canister);

            atom fax = At<obj_machinery_fax>();
            Assert.Equal("Open interface", Label(HintExtras.Context(fax, user, null), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Rename in network", Label(HintExtras.Context(fax, user, multitool), SCREENTIP_CONTEXT_LMB));
            qdel(fax);

            atom vendor = At<obj_machinery_vending_cola>();
            Assert.Equal("Open Panel", Label(HintExtras.Context(vendor, user, screwdriver), SCREENTIP_CONTEXT_LMB));
            Assert.Null(HintExtras.Context(vendor, user, null)); // upright: the hints' own "Browse" names its click
            qdel(vendor);

            atom alarm = At<obj_machinery_airalarm>();
            // built in a round (not mapped), an air alarm is a bare frame without its circuit (_air_alarm.dm:118); tg's label keeps its typo
            Assert.Equal("Detatch Alarm", Label(HintExtras.Context(alarm, user, wrench), SCREENTIP_CONTEXT_LMB));
            qdel(alarm);

            atom painter = At<obj_machinery_pdapainter>();
            Assert.Equal("Open UI", Label(HintExtras.Context(painter, user, null), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Repair", Label(HintExtras.Context(painter, user, welder), SCREENTIP_CONTEXT_LMB));
            qdel(painter);

            atom tray = At<obj_machinery_hydroponics_constructable>();
            Assert.Equal("Activate auto-grow", Label(HintExtras.Context(tray, user, Dm.@new<obj_item_seeds_apple>(locate(2, 2, 1))), SCREENTIP_CONTEXT_CTRL_LMB));
            Assert.Equal("Plant seed", Label(HintExtras.Context(tray, user, Dm.@new<obj_item_seeds_apple>(locate(2, 2, 1))), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Clear tray", Label(HintExtras.Context(tray, user, Dm.@new<obj_item_shovel>(locate(2, 2, 1))), SCREENTIP_CONTEXT_LMB));
            qdel(tray);

            atom safe = At<obj_structure_safe>();
            Assert.Equal("Reset lock", Label(HintExtras.Context(safe, user, wrench), SCREENTIP_CONTEXT_LMB));
            qdel(safe);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Held_items_name_the_shove_the_butchering_and_the_coat_toggle()
    {
        var r = new AudioRoom(7, 7, seed: 15204);
        mob_living_carbon_human user = r.Dummy(2, 2);
        mob_living_carbon_human other = r.Dummy(3, 2);
        r.In(() =>
        {
            var shield = Dm.@new<obj_item_shield_riot>(locate(2, 2, 1));
            Assert.Equal("Shove", Label(HintExtras.Context(other, user, shield), SCREENTIP_CONTEXT_RMB));

            var knife = Dm.@new<obj_item_knife_kitchen>(locate(2, 2, 1));
            Assert.Equal("(Combat Mode) Butcher", Label(HintExtras.Context(other, user, knife), SCREENTIP_CONTEXT_RMB));

            var coat = Dm.@new<obj_item_clothing_suit_armor_vest_capcarapace_captains_formal>(locate(3, 3, 1));
            Assert.Equal("Toggle buttons", Label(HintExtras.Context(coat, user, null), SCREENTIP_CONTEXT_ALT_LMB));
        });
        r.AssertNoRuntimes();
    }
}

using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Screentips;

/// <summary>
/// tg's screentips of the items: each item registers its context (register_context, register_item_context or the tool and
/// item-typecheck elements) at its Initialize, and a hover asks it through the same signals tg's on_mouse_enter sends
/// (<see cref="HintExtras.Context"/>): the item hovered with an empty hand, with itself in hand (the held-item strip's question), with
/// the held things tg names, and the item held over the things it names.
/// </summary>
public class ItemScreentipsTests
{
    // the held things tg's item contexts name: tools, a sharp knife, paper, a pen, an ID, a plasma tank, an iron sheet, a shard, a plant
    // analyzer
    private static readonly Type[] Held =
    [
        typeof(obj_item_wrench), typeof(obj_item_screwdriver), typeof(obj_item_crowbar), typeof(obj_item_weldingtool),
        typeof(obj_item_wirecutters), typeof(obj_item_multitool), typeof(obj_item_knife_kitchen), typeof(obj_item_paper), typeof(obj_item_pen),
        typeof(obj_item_card_id_advanced), typeof(obj_item_tank_internals_plasma), typeof(obj_item_stack_sheet_iron), typeof(obj_item_shard),
        typeof(obj_item_plant_analyzer), typeof(obj_item_toy_cards_deck),
    ];

    // every item type whose context these screentips register (and the glowshroom, whose plant analyzer tip came with the seeds')
    private static readonly Type[] ItemTypes =
    [
        typeof(obj_item_stack_ducts), typeof(obj_item_clothing_accessory_armband), typeof(obj_item_clothing_head_fedora_det_hat),
        typeof(obj_item_clothing_neck_tie), typeof(obj_item_storage_fancy_cigarettes), typeof(obj_item_toy_crayon_spraycan),
        typeof(obj_item_reagent_containers_cup_glass_bottle), typeof(obj_item_camera), typeof(obj_item_barcodescanner), typeof(obj_item_plant_analyzer),
        typeof(obj_item_book), typeof(obj_item_card_id_advanced_prisoner), typeof(obj_item_card_id_advanced_plainclothes), typeof(obj_item_storage_lockbox),
        typeof(obj_item_pet_carrier), typeof(obj_item_universal_scanner), typeof(obj_item_grown_log), typeof(obj_item_storage_bag_plants_portaseeder),
        typeof(obj_item_folder), typeof(obj_item_folder_biscuit), typeof(obj_item_folder_biscuit_unsealed), typeof(obj_item_papercutter),
        typeof(obj_item_storage_toolbox_guncase_traitor), typeof(obj_item_food_pizza_margherita), typeof(obj_item_pizzabox), typeof(obj_item_earthcracker),
        typeof(obj_item_jammer), typeof(obj_item_storage_portable_chem_mixer), typeof(obj_item_bedsheet), typeof(obj_item_slimepotion_sentience),
        typeof(obj_item_transfer_valve), typeof(obj_item_food_baguette), typeof(obj_item_toy_singlecard), typeof(obj_item_toy_cards_deck), typeof(obj_item_toy_cards_cardhand),
        typeof(obj_item_syndicrate_key), typeof(obj_item_borg_cyborg_omnitool_engineering), typeof(obj_item_assembly_control_transport_remote),
        typeof(obj_item_newspaper), typeof(obj_item_clothing_shoes_sneakers_black), typeof(obj_item_clothing_under_color_grey), typeof(obj_item_boombox),
        typeof(obj_item_machine_remote), typeof(obj_item_fishing_rod), typeof(obj_item_survivalcapsule_fishing), typeof(obj_item_modular_computer_laptop),
        typeof(obj_item_stack_rods), typeof(obj_item_stack_sheet_iron), typeof(obj_item_stack_tile_iron), typeof(obj_item_restraints_handcuffs_cable),
        typeof(obj_item_holosign_creator_atmos), typeof(obj_item_seeds_apple), typeof(obj_item_graft), typeof(obj_item_poster), typeof(obj_structure_glowshroom),
    ];

    private static string Label(DmList context, string key) => context != null && Dm.@in(key, context) ? Dm.str(context[key]) : null;

    [Fact]
    public void Every_item_with_screentips_registers_them_and_answers_a_hover()
    {
        var r = new AudioRoom(7, 7, seed: 15301);
        mob_living_carbon_human user = r.Dummy(2, 2);
        var silent = new List<string>();
        r.In(() =>
        {
            DmList held = Dm.list();
            foreach (Type type in Held)
                Dm.append(held, Dm.@new(type, locate(2, 2, 1)));
            // the things the items' own contexts name when held over them
            atom[] targets =
            [
                Dm.@new<obj_item_book>(locate(3, 3, 1)), Dm.@new<obj_machinery_duct>(locate(3, 3, 1)),
                Dm.@new<obj_structure_closet_crate_secure_syndicrate>(locate(4, 3, 1)), Dm.@new<obj_item_seeds_apple>(locate(3, 3, 1)),
            ];
            foreach (Type type in ItemTypes)
            {
                atom thing = (atom)Dm.@new(type, locate(3, 2, 1)); // beside the held things, which a stack would merge into
                Assert.False(QDELETED(thing), $"{type.Name} deleted itself");
                obj_item item = thing as obj_item;
                Assert.True(Dm.truthy(Dm.bitand(thing.flags_1, HAS_CONTEXTUAL_SCREENTIPS_1)) || Dm.truthy(Dm.bitand(item?.item_flags, ITEM_HAS_CONTEXTUAL_SCREENTIPS)),
                    $"{type.Name} registered no context");
                bool answered = HintExtras.Context(thing, user, null) != null || item != null && HintExtras.Context(thing, user, item) != null;
                foreach (obj_item tool in Dm.each<obj_item>(held))
                    answered |= HintExtras.Context(thing, user, tool) != null;
                if (item != null)
                {
                    foreach (atom target in targets)
                        answered |= HintExtras.Context(target, user, item) != null;
                }
                if (!answered)
                    silent.Add(type.Name);
                qdel(thing);
            }
            // the bell picked up from a desk registers its item context for a wheelchair, which is not ported (desk_bell.dm:145)
            var bell = Dm.@new<obj_item_inhand_desk_bell>(locate(2, 2, 1), Dm.@new<obj_structure_desk_bell>(locate(2, 2, 1)));
            Assert.True(Dm.truthy(Dm.bitand(bell.item_flags, ITEM_HAS_CONTEXTUAL_SCREENTIPS)));
        });
        // tg's omnitool answers a silicon only (tools.dm:191), the machine wand only while it controls something (machine_wand.dm:52),
        // the baguette only a mime (bread.dm:370)
        Assert.Equal(new[] { nameof(obj_item_borg_cyborg_omnitool_engineering), nameof(obj_item_food_baguette), nameof(obj_item_machine_remote) }, silent.Order(StringComparer.Ordinal));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_surplus_sword_and_the_vaporizer_translate_tgs_context_but_never_register_it()
    {
        var r = new AudioRoom(7, 7, seed: 15302);
        mob_living_carbon_human user = r.Dummy(2, 2);
        r.In(() =>
        {
            var vaporizer = Dm.@new<obj_item_vaporizer_with_cell>(locate(2, 2, 1));
            var sword = Dm.@new<obj_item_melee_energy_sword_surplus>(locate(2, 2, 1));
            foreach (obj_item item in new obj_item[] { vaporizer, sword })
            {
                Assert.False(Dm.truthy(Dm.bitand(item.flags_1, HAS_CONTEXTUAL_SCREENTIPS_1)));
                Assert.Null(HintExtras.Context(item, user, null));
            }
            // asked directly, as nothing in tg asks it (vaporizer.dm:28)
            DmList context = Dm.list();
            vaporizer.add_context(vaporizer, context, Dm.@new<obj_item_screwdriver>(locate(2, 2, 1)), user);
            Assert.Equal(Dm.text("Remove []", vaporizer.cell.name), Label(context, SCREENTIP_CONTEXT_LMB));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_transfer_valve_the_iron_stacks_and_the_cable_restraints_name_tgs_lines()
    {
        var r = new AudioRoom(7, 7, seed: 15303);
        mob_living_carbon_human user = r.Dummy(2, 2);
        r.In(() =>
        {
            var welder = Dm.@new<obj_item_weldingtool>(locate(2, 2, 1));
            var valve = Dm.@new<obj_item_transfer_valve>(locate(2, 2, 1));
            var tank = Dm.@new<obj_item_tank_internals_plasma>(locate(2, 2, 1));
            Assert.Equal(Dm.text("Attach []", tank), Label(HintExtras.Context(valve, user, tank), SCREENTIP_CONTEXT_LMB));
            Assert.Null(HintExtras.Context(valve, user, valve)); // nothing attached: no line (transfer_valve.dm:53)
            Waiting.NoSleep(tank.forceMove(valve));
            valve.tank_one = tank;
            Assert.Equal(Dm.text("Remove []", tank), Label(HintExtras.Context(valve, user, valve), SCREENTIP_CONTEXT_ALT_LMB));

            DmList context = HintExtras.Context(Dm.@new<obj_item_stack_rods>(locate(3, 2, 1)), user, welder);
            Assert.Equal(("Craft iron sheets", "Craft floor tiles"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            context = HintExtras.Context(Dm.@new<obj_item_stack_sheet_iron>(locate(3, 2, 1)), user, welder);
            Assert.Equal(("Craft iron rods", "Craft floor tiles"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            context = HintExtras.Context(Dm.@new<obj_item_stack_tile_iron>(locate(3, 2, 1)), user, welder);
            Assert.Equal(("Craft iron sheets", "Craft iron rods"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            Assert.Null(HintExtras.Context(Dm.@new<obj_item_stack_rods>(locate(3, 2, 1)), user, Dm.@new<obj_item_wrench>(locate(2, 2, 1))));

            var cuffs = Dm.@new<obj_item_restraints_handcuffs_cable>(locate(3, 2, 1));
            Assert.Equal("Craft bola", Label(HintExtras.Context(cuffs, user, Dm.@new<obj_item_stack_sheet_iron>(locate(2, 2, 1))), SCREENTIP_CONTEXT_LMB));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_jumpsuit_names_its_sensors_its_style_and_the_accessory_and_shoes_their_layer()
    {
        var r = new AudioRoom(7, 7, seed: 15304);
        mob_living_carbon_human user = r.Dummy(2, 2);
        r.In(() =>
        {
            var suit = Dm.@new<obj_item_clothing_under_color_grey>(locate(3, 2, 1));
            DmList context = HintExtras.Context(suit, user, suit);
            Assert.Equal("Toggle suit sensors", Label(context, SCREENTIP_CONTEXT_RMB));
            Assert.Equal("Set suit sensors to tracking", Label(context, SCREENTIP_CONTEXT_CTRL_LMB));
            Assert.Equal("Wear casually", Label(context, SCREENTIP_CONTEXT_ALT_LMB));
            Assert.Equal("Cut suit sensors", Label(HintExtras.Context(suit, user, Dm.@new<obj_item_wirecutters>(locate(2, 2, 1))), SCREENTIP_CONTEXT_LMB));
            var armband = Dm.@new<obj_item_clothing_accessory_armband>(locate(2, 2, 1));
            Assert.Equal("Attach accessory", Label(HintExtras.Context(suit, user, armband), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Wear below suit", Label(HintExtras.Context(armband, user, armband), SCREENTIP_CONTEXT_RMB)); // worn above by default

            var shoes = Dm.@new<obj_item_clothing_shoes_sneakers_black>(locate(3, 2, 1));
            Assert.Equal("Toggle shoes under uniforms", Label(HintExtras.Context(shoes, user, null), SCREENTIP_CONTEXT_ALT_RMB));
            var tie = Dm.@new<obj_item_clothing_neck_tie>(locate(3, 2, 1));
            context = HintExtras.Context(tie, user, null);
            Assert.Equal("Wear above suit", Label(context, SCREENTIP_CONTEXT_ALT_RMB));
            Assert.Equal(Dm.truthy(tie.is_tied) ? "Untie" : "Tie", Label(context, SCREENTIP_CONTEXT_ALT_LMB));
            Assert.Equal("Candy Time", Label(HintExtras.Context(Dm.@new<obj_item_clothing_head_fedora_det_hat>(locate(3, 2, 1)), user, null), SCREENTIP_CONTEXT_ALT_LMB));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_paperwork_cards_plants_and_bedsheet_name_tgs_lines()
    {
        var r = new AudioRoom(7, 7, seed: 15305);
        mob_living_carbon_human user = r.Dummy(2, 2);
        mob_living_carbon_human other = r.Dummy(3, 3);
        r.In(() =>
        {
            var folder = Dm.@new<obj_item_folder>(locate(3, 2, 1));
            var paper = Dm.@new<obj_item_paper>(locate(3, 2, 1));
            Assert.Equal("Insert", Label(HintExtras.Context(folder, user, paper), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Insert into folder", Label(HintExtras.Context(paper, user, folder), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Rename", Label(HintExtras.Context(folder, user, Dm.@new<obj_item_pen>(locate(2, 2, 1))), SCREENTIP_CONTEXT_LMB));

            var deck = Dm.@new<obj_item_toy_cards_deck>(locate(3, 2, 1));
            DmList context = HintExtras.Context(deck, user, null);
            Assert.Equal(("Draw card", "Draw card faceup"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            context = HintExtras.Context(deck, user, deck);
            Assert.Equal(("Dealer mode", "Shuffle"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_ALT_LMB)));

            var scanner = Dm.@new<obj_item_barcodescanner>(locate(2, 2, 1));
            Assert.Equal("Check in", Label(HintExtras.Context(Dm.@new<obj_item_book>(locate(3, 2, 1)), user, scanner), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Toggle scanning mode", Label(HintExtras.Context(scanner, user, scanner), SCREENTIP_CONTEXT_LMB));
            var book = Dm.@new<obj_item_book>(locate(2, 2, 1));
            Assert.Equal("Read", Label(HintExtras.Context(book, user, book), SCREENTIP_CONTEXT_LMB));

            var analyzer = Dm.@new<obj_item_plant_analyzer>(locate(2, 2, 1));
            context = HintExtras.Context(Dm.@new<obj_structure_glowshroom>(locate(4, 2, 1)), user, analyzer);
            Assert.Equal(("Scan shroom stats", "Scan shroom chemicals"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            // the seed's element names the analyzer's clicks; the analyzer's own context passes over a seed packet, whose get_plant_seed is
            // the item's null (seeds.dm:580)
            context = HintExtras.Context(Dm.@new<obj_item_seeds_apple>(locate(3, 2, 1)), user, analyzer);
            Assert.Equal(("Scan seed stats", "Scan seed chemicals"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            Assert.Equal("Scan plant stats", Label(HintExtras.Context(Dm.@new<obj_item_food_grown_apple>(locate(3, 2, 1)), user, analyzer), SCREENTIP_CONTEXT_LMB));
            Assert.Equal("Scan graft", Label(HintExtras.Context(Dm.@new<obj_item_graft>(locate(3, 2, 1)), user, analyzer), SCREENTIP_CONTEXT_LMB));

            var sheet = Dm.@new<obj_item_bedsheet>(locate(3, 2, 1));
            context = HintExtras.Context(sheet, user, Dm.@new<obj_item_wirecutters>(locate(2, 2, 1)));
            Assert.Equal(("Shred into cloth", "Rotate"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_ALT_LMB)));
            Assert.Null(Label(HintExtras.Context(other, user, sheet), SCREENTIP_CONTEXT_RMB));
            other.body_position = LYING_DOWN;
            Assert.Equal("Cover", Label(HintExtras.Context(other, user, sheet), SCREENTIP_CONTEXT_RMB));

            var spraycan = Dm.@new<obj_item_toy_crayon_spraycan>(locate(2, 2, 1));
            context = HintExtras.Context(locate(3, 2, 1), user, spraycan);
            Assert.Equal(("Paint", "Coat with paint"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));

            var baguette = Dm.@new<obj_item_food_baguette>(locate(2, 2, 1));
            Assert.Null(HintExtras.Context(baguette, user, baguette));
            ADD_TRAIT(user, TRAIT_MIMING, "test");
            Assert.Equal("Toggle Swordplay", Label(HintExtras.Context(baguette, user, baguette), SCREENTIP_CONTEXT_LMB));

            var box = Dm.@new<obj_item_pizzabox>(locate(2, 2, 1));
            context = HintExtras.Context(box, user, box);
            Assert.Equal(("Open", "Deconstruct"), (Label(context, SCREENTIP_CONTEXT_LMB), Label(context, SCREENTIP_CONTEXT_RMB)));
            Assert.Equal("Set potion offer reason", Label(HintExtras.Context(Dm.@new<obj_item_slimepotion_sentience>(locate(3, 2, 1)), user, null), SCREENTIP_CONTEXT_ALT_LMB));
            Assert.Equal("Booby trap poster", Label(HintExtras.Context(Dm.@new<obj_item_poster>(locate(3, 2, 1)), user, Dm.@new<obj_item_shard>(locate(2, 2, 1))), SCREENTIP_CONTEXT_LMB));
        });
        r.AssertNoRuntimes();
    }
}

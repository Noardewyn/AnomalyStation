using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Clothing;

/// <summary>
/// tg's clothing and inventory elements: pepper spray and spray paint dirty a visor (clothing_dirt adds to its tint, so the wearer's
/// "tint" fullscreen darkens) until it is washed; a worn suit or helmet puts its mesh texture on a limb (equipment_bodypart_texture);
/// a spray can recolours a GAGS item through the colour menu (gags_recolorable); clothing used on another dresses them
/// (attack_equip); a worn bag is opened through the strip menu (strip_accessible_storage); a cable coil mends broken suit
/// sensors; the pearl necklace swaps the legs for a fish tail while wet; the monkey mind helmet hurts a head it does not fit.
/// </summary>
public class ClothingElementsTests
{
    private static AudioRoom Room(ulong seed)
    {
        var r = new AudioRoom(9, 9, seed: seed);
        r.Step(Second);
        return r;
    }

    private static T Give<T>(AudioRoom r, mob_living_carbon_human who, object slot) where T : obj_item => r.In(() =>
    {
        T item = Dm.@new<T>(who.loc);
        Assert.True(Dm.truthy(Waiting.NoSleep(who.equip_to_slot_if_possible(item, slot, disable_warning: TRUE, bypass_equip_delay_self: TRUE))), typeof(T).Name + " was not worn");
        return item;
    });

    private static void Pepper(AudioRoom r, atom target, float amount) => r.In(() =>
    {
        var holder = Dm.@new<datum_reagents>(100);
        Waiting.NoSleep(holder.add_reagent(typeof(datum_reagent_consumable_condensedcapsaicin), amount));
        Waiting.NoSleep(holder.expose(target, VAPOR));
    });

    private static object TintSeverity(AudioRoom r, mob who) => r.In(() => (who.screens?["tint"] as atom_movable_screen_fullscreen)?.severity);

    [Fact]
    public void PepperDirtiesAGasMasksVisorAndWashingCleansIt()
    {
        var r = Room(15501);
        var bob = r.Join(4, 4, "Bob");
        var mask = Give<obj_item_clothing_mask_gas>(r, bob, ITEM_SLOT_MASK);
        float clean = r.In(() => mask.tint);
        Assert.NotNull(r.In(() => mask.GetComponent(typeof(datum_component_clothing_dirt))));
        Assert.Null(TintSeverity(r, bob));

        // a puff of 5u: dirtiness 1 (round(5 / 5, 0.25)), under TINT_MILD, so the view is clear yet
        Pepper(r, bob, 5);
        Assert.Equal(clean + 1, r.In(() => mask.tint));
        Assert.Null(TintSeverity(r, bob));
        Assert.Contains(r.In(() => Dm.each((DmList)Waiting.NoSleep(mask.examine(bob))).Select(o => Dm.str(o)).ToList()), s => s.Contains("Any more and you might struggle to see through it.", StringComparison.Ordinal));

        // a second puff: dirtiness 2, TINT_DARKENED: the view darkens (carbon.dm:455, the impaired fullscreen at severity 2)
        Pepper(r, bob, 5);
        Assert.Equal(clean + 2, r.In(() => mask.tint));
        Assert.Equal(2f, Dm.num(TintSeverity(r, bob)));
        var dirt = r.In(() => (datum_component_clothing_dirt)mask.GetComponent(typeof(datum_component_clothing_dirt)));
        Assert.Equal("#B31008", r.In(() => dirt.dirt_color).ToUpperInvariant()); // the capsaicin's colour on the dirt overlay
        Assert.Contains(r.In(() => Dm.each((DmList)Waiting.NoSleep(mask.examine(bob))).Select(o => Dm.str(o)).ToList()), s => s.Contains("Won't see much while wearing it", StringComparison.Ordinal));

        // a big dose caps the dirt at 3: blind
        Pepper(r, bob, 50);
        Assert.Equal(clean + 3, r.In(() => mask.tint));
        Assert.True(r.In(() => Dm.truthy(bob.is_blind_from(EYES_COVERED))));

        // washing clears the dirt and the tint
        r.In(() => Waiting.NoSleep(mask.wash(CLEAN_WASH)));
        Assert.Equal(clean, r.In(() => mask.tint));
        Assert.False(r.In(() => Dm.truthy(bob.is_blind_from(EYES_COVERED))));
        Assert.Null(TintSeverity(r, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void APepperproofHelmetShieldsTheMaskAndAMaskOffTheFaceIsDirtiedWhereItLies()
    {
        var r = Room(15502);
        var bob = r.Join(4, 4, "Bob");
        var mask = Give<obj_item_clothing_mask_gas>(r, bob, ITEM_SLOT_MASK);
        float clean = r.In(() => mask.tint);
        var helmet = Give<obj_item_clothing_head_helmet_space>(r, bob, ITEM_SLOT_HEAD);
        float helmetClean = r.In(() => helmet.tint);

        // the helmet covers the mask: only the helmet's own visor takes the pepper
        Pepper(r, bob, 10);
        Assert.Equal(clean, r.In(() => mask.tint));
        Assert.Equal(helmetClean + 2, r.In(() => helmet.tint));

        // taken off, the mask listens on itself again
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(mask)));
        Pepper(r, mask, 10);
        Assert.Equal(clean + 2, r.In(() => mask.tint));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void SprayPaintInTheFaceDirtiesTheVisorInsteadOfTheEyes()
    {
        var r = Room(15503);
        var alice = r.Join(3, 4, "Alice");
        var bob = r.Join(4, 4, "Bob");
        var mask = Give<obj_item_clothing_mask_gas>(r, bob, ITEM_SLOT_MASK);
        float clean = r.In(() => mask.tint);
        var feed = Listen(r);
        var can = r.In(() =>
        {
            var c = Dm.@new<obj_item_toy_crayon_spraycan>(alice.loc);
            c.is_capped = FALSE;
            return c;
        });
        r.In(() => World.Current.Rng.Reseed(15503, 1));
        object result = r.In(() => Waiting.NoSleep(can.use_on(bob, alice, Dm.list())));
        Assert.Equal((float)ITEM_INTERACT_BLOCKING, Dm.num(result));
        float added = r.In(() => mask.tint) - clean;
        Assert.InRange(added, 2, 3); // rand(2, 3)
        Assert.True(feed.Any("sprays"), "no spraying message");
        Assert.Null(r.In(() => bob.has_status_effect(typeof(datum_status_effect_eye_blur)))); // COMPONENT_CANCEL_SPRAYPAINT
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASpaceSuitPutsItsMeshOnTheChestWhileWorn()
    {
        var r = Room(15504);
        var bob = r.Join(4, 4, "Bob");
        bool Meshed(string zone) => r.In(() => Dm.each(((obj_item_bodypart)bob.get_bodypart(zone)).bodypart_textures).Any(t => t is datum_bodypart_texture_mesh_space));

        Assert.False(Meshed(BODY_ZONE_CHEST));
        var suit = Give<obj_item_clothing_suit_space>(r, bob, ITEM_SLOT_OCLOTHING);
        Assert.True(Meshed(BODY_ZONE_CHEST));
        var helmet = Give<obj_item_clothing_head_helmet_space>(r, bob, ITEM_SLOT_HEAD);
        Assert.True(Meshed(BODY_ZONE_HEAD));

        r.In(() => Waiting.NoSleep(bob.dropItemToGround(helmet)));
        Assert.False(Meshed(BODY_ZONE_HEAD));

        r.In(() => Waiting.NoSleep(bob.dropItemToGround(suit)));
        Assert.False(Meshed(BODY_ZONE_CHEST));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheMeshTextureFiltersTheLimbsOverlaysButNotTheLimb()
    {
        var r = Room(15505);
        r.In(() =>
        {
            var mesh = Dm.@new<datum_bodypart_texture_mesh_space>();
            Assert.NotNull(mesh.cached_displacement_icon);
            Assert.NotNull(mesh.cached_lighting_icon);

            var limb = Dm.@new<image>(Dm.resource("icons/mob/human/bodyparts_greyscale.dmi"), "human_chest_m");
            mesh.modify_bodypart_appearance(limb, LIMB_OVERLAY_CORE);
            Assert.Equal(0, Dm.length(limb.filters));

            var tail = Dm.@new<image>(Dm.resource("icons/mob/human/bodyparts_greyscale.dmi"), "human_chest_m");
            mesh.modify_bodypart_appearance(tail, LIMB_OVERLAY_TEXTURED);
            Assert.Equal(COLOR_WHITE, Dm.str(tail.color));
            // the outline, and for each of the four icon squares (0 to 32 by 32 on each axis) the texture's layering filter
            // (BLEND_INSET_OVERLAY), the displacement and the lighting (BLEND_MULTIPLY)
            Assert.Equal(13, Dm.length(tail.filters));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ClothingUsedOnAnotherDressesThemUnlessInCombatModeOrAimedElsewhere()
    {
        var r = Room(15506);
        var alice = r.Join(3, 4, "Alice");
        var bob = r.Join(4, 4, "Bob");
        var feed = Listen(r);
        var shoes = r.In(() =>
        {
            var s = Dm.@new<obj_item_clothing_shoes_sneakers_black>(alice.loc);
            Waiting.NoSleep(alice.put_in_hands(s));
            return s;
        });
        Assert.Null(r.In(() => bob.shoes));

        // aimed at the chest: the shoes do not belong there, the attack goes on as a hit
        r.In(() => alice.zone_selected = BODY_ZONE_CHEST);
        Assert.NotEqual((float)COMPONENT_CANCEL_ATTACK_CHAIN, r.In(() => Dm.num(shoes._SendSignal(COMSIG_ITEM_ATTACK, Dm.list(shoes, bob, alice, Dm.list(), null)))));

        // in combat mode the feet get hit, not dressed
        r.In(() => alice.zone_selected = BODY_ZONE_L_LEG);
        r.In(() => alice.set_combat_mode(TRUE, silent: TRUE));
        Assert.NotEqual((float)COMPONENT_CANCEL_ATTACK_CHAIN, r.In(() => Dm.num(shoes._SendSignal(COMSIG_ITEM_ATTACK, Dm.list(shoes, bob, alice, Dm.list(), null)))));

        // aimed at a leg out of combat mode: Alice puts them on Bob after the shoes' equip_delay_other
        r.In(() => alice.set_combat_mode(FALSE, silent: TRUE));
        Assert.Equal((float)COMPONENT_CANCEL_ATTACK_CHAIN, r.In(() => Dm.num(shoes._SendSignal(COMSIG_ITEM_ATTACK, Dm.list(shoes, bob, alice, Dm.list(), null)))));
        Assert.True(feed.Any("tries to put"), "no start message");
        r.Step((int)(r.In(() => shoes.equip_delay_other) / 10f * Second) + Second);
        Assert.Same(shoes, r.In(() => bob.shoes));
        Assert.Null(r.In(() => alice.get_active_held_item()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheStripMenuReachesIntoAWornBackpack()
    {
        var r = Room(15507);
        var alice = r.Join(3, 4, "Alice");
        var bob = r.Join(4, 4, "Bob");
        var feed = Listen(r);
        var pack = Give<obj_item_storage_backpack>(r, bob, ITEM_SLOT_BACK);
        var back = r.In(() => GLOB.strippable_human_items[STRIPPABLE_ITEM_BACK] as datum_strippable_item);
        Assert.Contains("access_storage", r.In(() => Dm.each((DmList)back.get_alternate_actions(bob, alice, pack)).Select(o => Dm.str(o)).ToList()));
        Assert.True(r.In(() => HAS_TRAIT(pack, TRAIT_SKIP_BASIC_REACH_CHECK)));

        r.In(() => Waiting.Detach(back.perform_alternate_action(bob, alice, "access_storage", pack)));
        Assert.True(feed.Any("You try to open"), "no start message");
        Assert.False(r.In(() => Dm.@in(alice, pack.atom_storage.is_using)));
        r.Step((int)((r.In(() => pack.strip_delay) + 10) / 10f * Second) + Second);
        Assert.True(r.In(() => Dm.@in(alice, pack.atom_storage.is_using)), "the backpack did not open for Alice");

        // a wallet takes the element too, a belt both
        Assert.True(r.In(() => HAS_TRAIT(Dm.@new<obj_item_storage_wallet>(alice.loc), TRAIT_SKIP_BASIC_REACH_CHECK)));
        Assert.True(r.In(() => HAS_TRAIT(Dm.@new<obj_item_storage_belt_utility>(alice.loc), TRAIT_SKIP_BASIC_REACH_CHECK)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASprayCanRecoloursAGagsItemThroughTheColourMenu()
    {
        var r = Room(15508);
        var alice = r.Join(4, 4, "Alice");
        var shoes = r.In(() => Dm.@new<obj_item_clothing_shoes_glow>(alice.loc));
        var can = r.In(() =>
        {
            var c = Dm.@new<obj_item_toy_crayon_spraycan>(alice.loc);
            Waiting.NoSleep(alice.put_in_hands(c));
            return c;
        });
        var feed = Listen(r);

        // capped: the menu does not open
        r.In(() => can.is_capped = TRUE);
        Assert.Equal((float)ITEM_INTERACT_BLOCKING, r.In(() => Dm.num(Waiting.NoSleep(shoes.base_item_interaction(alice, can, Dm.list())))));
        Assert.True(feed.Any("take the cap off first!"));

        r.In(() => can.is_capped = FALSE);
        float charges = r.In(() => Dm.num(can.charges_left));
        Assert.Equal((float)ITEM_INTERACT_SUCCESS, r.In(() => Dm.num(Waiting.NoSleep(shoes.base_item_interaction(alice, can, Dm.list())))));
        r.Step(2);
        var menu = r.In(() => Dm.each<datum_tgui>(alice.tgui_open_uis).Select(ui => ui.src_object).OfType<datum_greyscale_modify_menu_spray_paint>().SingleOrDefault());
        Assert.NotNull(menu);
        Assert.Same(can, r.In(() => menu.spraycan));
        Assert.Equal((float)UI_INTERACTIVE, r.In(() => Dm.num(Waiting.NoSleep(menu.ui_status(alice, null)))));

        r.In(() =>
        {
            menu.split_colors[1] = "#ff0000";
            Waiting.NoSleep(menu.apply_callback.Invoke(menu));
        });
        Assert.StartsWith("#ff0000", r.In(() => Dm.str(shoes.greyscale_colors)).ToLowerInvariant());
        Assert.True(r.In(() => Dm.num(can.charges_left)) < charges, "no charge was used");
        Assert.Contains(r.In(() => Dm.each((DmList)Waiting.NoSleep(shoes.examine_more(alice))).Select(o => Dm.str(o)).ToList()), s => s.Contains("PPP recolouring", StringComparison.Ordinal));

        // the can put down: the menu closes
        r.In(() => Waiting.NoSleep(alice.dropItemToGround(can)));
        Assert.Equal((float)UI_CLOSE, r.In(() => Dm.num(Waiting.NoSleep(menu.ui_status(alice, null)))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACableCoilMendsBrokenSuitSensors()
    {
        var r = Room(15509);
        var alice = r.Join(3, 4, "Alice");
        var bob = r.Join(4, 4, "Bob");
        var suit = Give<obj_item_clothing_under_color_grey>(r, bob, ITEM_SLOT_ICLOTHING);
        r.In(() => suit.set_has_sensor(BROKEN_SENSORS));
        var coil = r.In(() => Dm.@new<obj_item_stack_cable_coil>(alice.loc));
        Assert.Equal((float)ITEM_INTERACT_SUCCESS, r.In(() => Dm.num(Waiting.NoSleep(coil.interact_with_atom(bob, alice, Dm.list())))));
        Assert.Equal((float)HAS_SENSORS, r.In(() => Dm.num(suit.has_sensor)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ThePearlNecklaceSwapsTheLegsForATailWhileWet()
    {
        var r = Room(15510);
        var bob = r.Join(4, 4, "Bob");
        var pearl = Give<obj_item_clothing_neck_necklace_pearl>(r, bob, ITEM_SLOT_NECK);
        Assert.NotNull(r.In(() => bob.get_bodypart(BODY_ZONE_L_LEG)));
        Assert.NotNull(r.In(() => pearl.ephemeral_tail));

        r.In(() => ADD_TRAIT(bob, TRAIT_IS_WET, "test"));
        r.Step(1);
        Assert.Null(r.In(() => bob.get_bodypart(BODY_ZONE_L_LEG)));
        Assert.Null(r.In(() => bob.get_bodypart(BODY_ZONE_R_LEG)));
        Assert.IsAssignableFrom<obj_item_organ_tail_fish_cerulean>(r.In(() => bob.get_organ_slot(ORGAN_SLOT_EXTERNAL_TAIL)));

        r.In(() => REMOVE_TRAIT(bob, TRAIT_IS_WET, "test"));
        r.Step(1);
        Assert.NotNull(r.In(() => bob.get_bodypart(BODY_ZONE_L_LEG)));
        Assert.NotNull(r.In(() => bob.get_bodypart(BODY_ZONE_R_LEG)));
        Assert.Null(r.In(() => bob.get_organ_slot(ORGAN_SLOT_EXTERNAL_TAIL)));

        // taken off wet: the legs come back and the fake tail goes
        r.In(() => ADD_TRAIT(bob, TRAIT_IS_WET, "test"));
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(pearl)));
        Assert.NotNull(r.In(() => bob.get_bodypart(BODY_ZONE_L_LEG)));
        Assert.Null(r.In(() => bob.get_organ_slot(ORGAN_SLOT_EXTERNAL_TAIL)));
        Assert.Null(r.In(() => pearl.ephemeral_tail));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheMonkeyMindHelmetStabsAHeadItDoesNotFit()
    {
        var r = Room(15511);
        var bob = r.Join(4, 4, "Bob");
        float before = r.In(() => Dm.num(((obj_item_bodypart)bob.get_bodypart(BODY_ZONE_HEAD)).brute_dam));
        var helmet = Give<obj_item_clothing_head_helmet_monkey_sentience>(r, bob, ITEM_SLOT_HEAD);
        Assert.Equal(before + 5, r.In(() => Dm.num(((obj_item_bodypart)bob.get_bodypart(BODY_ZONE_HEAD)).brute_dam)));
        Assert.Null(r.In(() => helmet.magnification));
        Assert.Matches("^monkeymind[123]$", r.In(() => Dm.str(helmet.icon_state)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheTrailwardenTunicTakesAnEtherealsColour()
    {
        var r = Room(15512);
        var bob = r.Join(4, 4, "Bob");
        r.In(() => bob.set_species(typeof(datum_species_ethereal)));
        string colour = r.In(() => (bob.dna.species as datum_species).fixed_mut_color);
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(bob.w_uniform)));
        var tunic = Give<obj_item_clothing_under_ethereal_tunic_trailwarden>(r, bob, ITEM_SLOT_ICLOTHING);
        Assert.Equal(colour.ToLowerInvariant(), r.In(() => Dm.str(tunic.greyscale_colors)).ToLowerInvariant());
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheTypesMadeLiveAreMadeAndDestroyed()
    {
        var r = Room(15513);
        var bob = r.Join(4, 4, "Bob");
        Type[] items =
        {
            typeof(obj_item_clothing_neck_tie_disco), typeof(obj_item_clothing_head_helmet_monkey_sentience),
            typeof(obj_item_clothing_neck_necklace_pearl), typeof(obj_item_clothing_neck_necklace_pearl_abyss),
            typeof(obj_item_clothing_neck_necklace_pearl_skeleton), typeof(obj_item_clothing_suit_hooded_ethereal_raincoat),
            typeof(obj_item_clothing_suit_hooded_ethereal_raincoat_trailwarden), typeof(obj_item_clothing_head_hooded_ethereal_rainhood_trailwarden),
            typeof(obj_item_clothing_under_ethereal_tunic), typeof(obj_item_clothing_under_ethereal_tunic_trailwarden),
            typeof(obj_item_clothing_head_bio_hood), typeof(obj_item_clothing_suit_bio_suit), typeof(obj_item_clothing_suit_utility_fire),
            typeof(obj_item_clothing_head_utility_bomb_hood), typeof(obj_item_clothing_suit_utility_bomb_suit),
            typeof(obj_item_clothing_head_utility_radiation), typeof(obj_item_clothing_suit_utility_radiation),
            typeof(obj_item_clothing_head_utility_hardhat_welding_atmos), typeof(obj_item_clothing_suit_armor_riot),
            typeof(obj_item_clothing_suit_armor_heavy), typeof(obj_item_clothing_suit_armor_bone), typeof(obj_item_clothing_suit_hooded_cloak_drake),
            typeof(obj_item_clothing_shoes_glow), typeof(obj_item_clothing_under_dress_striped), typeof(obj_item_clothing_under_costume_gi),
            typeof(mob_living_basic_tie),
        };
        foreach (Type t in items)
        {
            Assert.False(InertSeam.IsInertType(t), t.Name + " is inert");
            r.In(() =>
            {
                var made = (atom)Dm.@new(t, bob.loc);
                Assert.False(QDELETED(made), t.Name);
                qdel(made);
            });
        }
        r.In(() =>
        {
            foreach (Type t in new[] { typeof(datum_bodypart_texture_checkered), typeof(datum_bodypart_texture_mesh_black), typeof(datum_bodypart_texture_mesh_drake), typeof(datum_bodypart_texture_mesh_firesuit), typeof(datum_bodypart_texture_mesh_space) })
                qdel(Dm.@new(t));
            Waiting.NoSleep(Dm.@new<datum_action_innate_change_name>(bob).Grant(bob));
        });
        r.Step(Second);
        r.AssertNoRuntimes();
    }
}

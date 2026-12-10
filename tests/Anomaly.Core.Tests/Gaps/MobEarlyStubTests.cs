using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The carbon, human and living procs left from the first port of the mob tree: a dropped accident, throwing up a bite without
/// a stomach, the footprint sprite, touching acid and burning things, the hand of a held item, the scars' save string and its
/// loading, the item heal of a limb, the reagents' readout of the death log, the skeleton, the slap's glove, the relic mobs'
/// count and a gas mixture's string (tg's carbon.dm, human_helpers.dm, human/death.dm, living_defense.dm, subsystem/mobs.dm,
/// gas_mixture.dm); the camera tracking, the error room, escaping a storage, the experience list, the tram's slam, the ominous
/// nosebleed, a shot's block and the painful scream (living.dm, human.dm); the bags' collection (storage.dm), the skittish
/// element (elements/skittish.dm) and the blood of other biotypes (blood.dm).
/// </summary>
public class MobEarlyStubTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(9, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item
    {
        T thing = r.In(() => Dm.@new<T>(who.loc));
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(who.put_in_active_hand(thing)))));
        return thing;
    }

    [Fact]
    public void AnAccidentDropsTheHeldItemButNotOneThatCannotBeDropped()
    {
        var (r, _, bob) = Room(17201);
        var toolbox = Hold<obj_item_storage_toolbox>(r, bob);
        r.In(() => Waiting.NoSleep(bob.accident(toolbox)));
        r.Step(Second);
        Assert.False(r.In(() => Dm.truthy(bob.is_holding(toolbox))), "the accident drops it");
        Assert.True(r.In(() => toolbox.loc is turf), "it lands on the floor");

        var glued = Hold<obj_item_storage_toolbox>(r, bob);
        r.In(() => ADD_TRAIT(glued, TRAIT_NODROP, "test"));
        r.In(() => Waiting.NoSleep(bob.accident(glued)));
        r.Step(2);
        Assert.True(r.In(() => Dm.truthy(bob.is_holding(glued))), "an undroppable item stays");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ABiteThatCannotBeKeptDownIsThrownUpOnTheFloor()
    {
        var (r, feed, bob) = Room(17202);
        r.Join(5, 4, "Alice"); // a witness for the bystanders' line
        r.Step(2);
        var bottle = r.In(() => Dm.@new<obj_item_reagent_containers_cup_glass_waterbottle>(bob.loc));
        r.Step(2);
        r.In(() => Waiting.NoSleep(bob.expel_ingested(bottle, 5)));
        r.Step(2);
        Assert.True(r.In(() => Dm.locate<obj_effect_decal_cleanable_vomit>(bob.loc) != null), "the vomit on the floor");
        Assert.True(feed.Any("throws up all over"), "the bystanders' line: " + string.Join(" | ", feed.Chat.Select(c => c.Html)));
        Assert.True(feed.Any("without a stomach"), "the eater's line");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheFootprintSpriteIsTheShoesThenTheLegsThenPawsOrClaws()
    {
        var (r, _, bob) = Room(17203);
        Assert.Equal(FOOTPRINT_SPRITE_SHOES, r.In(() => bob.get_footprint_sprite()));
        var drone = r.In(() => Dm.@new<mob_living_carbon_alien_adult_drone>(locate(2, 2, 1)));
        r.Step(2);
        Assert.Equal(FOOTPRINT_SPRITE_CLAWS, r.In(() => drone.get_footprint_sprite()));
        var monkey = r.In(() => Dm.@new<mob_living_carbon_human_species_monkey>(locate(6, 6, 1)));
        r.Step(2);
        Assert.Equal(FOOTPRINT_SPRITE_PAWS, r.In(() => monkey.get_footprint_sprite()));
        var shoes = r.In(() => bob.get_item_by_slot(ITEM_SLOT_FEET) as obj_item_clothing_shoes);
        if (shoes != null)
        {
            r.In(() => shoes.footprint_sprite = "test_shoes");
            Assert.Equal("test_shoes", r.In(() => bob.get_footprint_sprite()));
        }
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AcidAndBurningThingsAreTouchedOnlyWhenWornWeakOrHeatResistant()
    {
        var (r, _, bob) = Room(17204);
        var worn = r.In(() => bob.get_item_by_slot(ITEM_SLOT_ICLOTHING) as obj_item);
        var floor_item = r.In(() => Dm.@new<obj_item_storage_toolbox>(bob.loc));
        r.Step(2);
        r.In(() =>
        {
            if (worn != null)
                Assert.True(Dm.truthy(bob.can_touch_acid(worn, 100, 100)), "one's own clothes");
            Assert.True(Dm.truthy(bob.can_touch_acid(bob, 100, 100)), "oneself");
            Assert.True(Dm.truthy(bob.can_touch_acid(floor_item, 4, 4)), "weak acid (16 under 20)");
            Assert.False(Dm.truthy(bob.can_touch_acid(floor_item, 5, 4)), "strong acid (20)");
            Assert.False(Dm.truthy(bob.can_touch_burning(floor_item)), "a burning thing");
            ADD_TRAIT(bob, TRAIT_RESISTHEATHANDS, "test");
            Assert.True(Dm.truthy(bob.can_touch_burning(floor_item)), "heat-resistant hands");
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheHandOfAHeldItemIsTheArmHoldingIt()
    {
        var (r, _, bob) = Room(17205);
        var toolbox = Hold<obj_item_storage_toolbox>(r, bob);
        r.In(() =>
        {
            var arm = bob.get_hand_of_item(toolbox) as obj_item_bodypart;
            Assert.NotNull(arm);
            Assert.Equal(bob.get_hand_zone_of_item(toolbox), arm.body_zone);
            // an item not held has no hand zone, and get_bodypart's null zone defaults to the chest (helpers.dm:14)
            Assert.IsAssignableFrom<obj_item_bodypart_chest>(bob.get_hand_of_item(Dm.@new<obj_item_storage_toolbox>(bob.loc)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AScarLineLoadsOntoItsLimbAndFormatsBackWithTheAmputations()
    {
        var (r, _, bob) = Room(17206);
        string line = Dm.text("[]|[]|a jagged line|across the knuckles|[]|[]|1|0", SCAR_CURRENT_VERSION, BODY_ZONE_R_ARM, WOUND_SEVERITY_MODERATE, BIO_STANDARD_UNJOINTED);
        r.In(() =>
        {
            Assert.Null(bob.format_scars());
            Assert.Null(bob.load_scar("4|r_arm|too short"));
            Assert.Null(bob.load_scar(Dm.text("3|[]|old|x|1|[]|1|0", BODY_ZONE_R_ARM, BIO_STANDARD_UNJOINTED)));
            Assert.NotNull(bob.load_scar(line));
            Assert.Equal(1, Dm.length(bob.all_scars));
            // tg's load does not keep check_any_biostates on the scar, so it formats back empty (_scars.dm:109-140, :192)
            Assert.Equal(line[..^1] + ";", bob.format_scars());
        });

        r.In(() => Waiting.NoSleep(((obj_item_bodypart)bob.get_bodypart(BODY_ZONE_L_LEG)).dismember()));
        r.Step(2);
        string scars = r.In(() => Dm.str(bob.format_scars()));
        Assert.Contains(Dm.text("[]|[]|", SCAR_CURRENT_VERSION, BODY_ZONE_L_LEG), scars);
        Assert.Contains("|amputated|", scars);
        Assert.EndsWith(line[..^1] + ";", scars);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnItemHealMendsTheChosenLimbOrSaysItIsFine()
    {
        var (r, feed, bob) = Room(17207);
        r.In(() => bob.zone_selected = BODY_ZONE_R_ARM);
        r.In(() => Assert.False(Dm.truthy(Waiting.NoSleep(bob.item_heal(bob, 15, 15, "dents", "burnt wires", BODYTYPE_ORGANIC)))));
        Assert.True(feed.Any("is already in good condition!"));

        r.In(() => Waiting.NoSleep(bob.apply_damage(20, BRUTE, BODY_ZONE_R_ARM, wound_bonus: CANT_WOUND)));
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.item_heal(bob, 15, 15, "dents", "burnt wires", BODYTYPE_ORGANIC)))));
        Assert.Equal(5f, r.In(() => ((obj_item_bodypart)bob.get_bodypart(BODY_ZONE_R_ARM)).brute_dam), 2);
        Assert.True(feed.Any("You fix some of the dents on your human right arm."), "the healer's line: " + string.Join(" | ", feed.Chat.Select(c => c.Html)));

        r.In(() => Assert.False(Dm.truthy(Waiting.NoSleep(bob.item_heal(bob, 15, 15, "dents", "burnt wires", BODYTYPE_ROBOTIC)))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheDeathLogsReadoutListsTheBloodstreamAndTheStomach()
    {
        var (r, _, bob) = Room(17208);
        r.In(() => Waiting.NoSleep(((datum_reagents)bob.reagents).add_reagent(typeof(datum_reagent_water), 10)));
        r.Step(1);
        string readout = r.In(() => Dm.str(bob.reagents_readout()));
        Assert.Contains("stream:", readout);
        Assert.Contains("units of Water", readout);
        Assert.Contains("<br>Stomach:", readout);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void MakeSkeletonTurnsTheBodyToBonesWithADisfiguredHead()
    {
        var (r, _, bob) = Room(17209);
        r.In(() => Assert.True(Dm.truthy(bob.makeSkeleton())));
        r.Step(2);
        r.In(() =>
        {
            Assert.IsAssignableFrom<datum_species_skeleton>(bob.dna.species);
            Assert.True(HAS_TRAIT(bob.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart, TRAIT_DISFIGURED));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASlapShowsTheGloveOverTheSlappedHead()
    {
        var (r, _, bob) = Room(17210);
        var alice = r.Dummy(5, 4);
        r.Step(2);
        r.In(() => Waiting.NoSleep(bob.do_slap_animation(alice)));
        var glove = r.In(() => Dm.each_cast<atom>(alice.vis_contents).OfType<atom_movable_flick_visual>().FirstOrDefault());
        Assert.NotNull(glove);
        Assert.Equal("slapglove", r.In(() => ((IDmAppearance)glove.appearance).icon_state));
        r.Step(Second * 2);
        Assert.Empty(r.In(() => Dm.each_cast<atom>(alice.vis_contents).OfType<atom_movable_flick_visual>().ToList()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ARelicMobIsCountedUntilItIsDeleted()
    {
        var (r, _, _) = Room(17211);
        var corgi = r.In(() => Dm.@new<mob_living_basic_pet_dog_corgi>(locate(2, 2, 1)));
        r.Step(2);
        r.In(() => SSmobs.register_relic_mob(corgi));
        Assert.Equal(1, r.In(() => datum_controller_subsystem_mobs.relicmobs.Count));
        r.In(() => qdel(corgi));
        r.Step(2);
        Assert.Equal(0, r.In(() => datum_controller_subsystem_mobs.relicmobs.Count));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AGasMixtureWritesItsGasesAndTemperatureAsAString()
    {
        var (r, _, _) = Room(17212);
        r.In(() =>
        {
            var mix = Dm.@new<datum_gas_mixture>();
            mix.temperature = 180.004f;
            Assert.Equal("TEMP=180", mix.to_string());
            mix.assert_gas(typeof(datum_gas_oxygen));
            mix.assert_gas(typeof(datum_gas_nitrogen));
            mix.moles[typeof(datum_gas_oxygen)] = 22f;
            mix.moles[typeof(datum_gas_nitrogen)] = 82.126f;
            Assert.Equal("o2=22;n2=82.13;TEMP=180", mix.to_string());
            mix.moles[typeof(datum_gas_nitrogen)] = 0.001f;
            Assert.Equal("o2=22;TEMP=180", mix.to_string());
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AFullHumanCopyHasTheNameTheSpeciesAndTheJobsClothes()
    {
        var (r, _, bob) = Room(17213);
        r.In(() => bob.job = "Assistant");
        var clone = r.In(() => Waiting.NoSleep(bob.make_full_human_copy(locate(2, 2, 1) as turf)) as mob_living_carbon_human);
        r.Step(2);
        Assert.NotNull(clone);
        r.In(() =>
        {
            Assert.Equal(bob.dna.real_name, clone.real_name);
            Assert.Equal(bob.dna.species.GetType(), clone.dna.species.GetType());
            Assert.Equal(bob.age, clone.age);
            Assert.NotNull(clone.get_item_by_slot(ITEM_SLOT_ICLOTHING));
            Assert.Null(clone.mind);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMobSeenByACameraCanBeTrackedButNotByItselfOrInAContainer()
    {
        var r = new AudioRoom(13, 9, seed: 17214);
        r.In(() => (get_area(locate(6, 5, 1)) as area).requires_power = FALSE);
        r.In(() => Dm.@new<obj_machinery_camera>(locate(2, 5, 1)));
        r.Step(Second);
        mob_living_carbon_human bob = r.Dummy(8, 5);
        mob_living_carbon_human alice = r.Dummy(9, 5);
        r.Step(Second);
        Assert.True(r.In(() => Dm.truthy(alice.can_track(bob))), "a camera sees her");
        Assert.False(r.In(() => Dm.truthy(alice.can_track(alice))), "nobody tracks themselves");
        r.In(() => alice.SetInvisibility(INVISIBILITY_ABSTRACT, "test"));
        Assert.False(r.In(() => Dm.truthy(alice.can_track(bob))), "an invisible mob is cloaked");
        r.In(() => alice.RemoveInvisibility("test"));
        var closet = r.In(() => Dm.@new<obj_structure_closet>(locate(10, 5, 1)));
        r.Step(2);
        r.In(() => Waiting.NoSleep(alice.forceMove(closet)));
        Assert.False(r.In(() => Dm.truthy(alice.can_track(bob))), "a mob in a closet is not on a turf");
        r.In(() => Waiting.NoSleep(alice.forceMove(locate(9, 5, 1))));
        Assert.True(r.In(() => Dm.truthy(alice.can_track(bob))), "out again, she is seen");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMobWithNoPlaceGoesToTheErrorLandmark()
    {
        var (r, _, bob) = Room(17215);
        var landmark = r.In(() => Dm.@new<obj_effect_landmark_error>(locate(7, 7, 1)));
        r.Step(2);
        r.In(() => Waiting.NoSleep(bob.move_to_error_room()));
        Assert.Same(r.In(() => landmark.loc), r.In(() => bob.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AHeldHumanEscapesAStorageButAMouseDoesNot()
    {
        var (r, _, bob) = Room(17216);
        var mouse = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(2, 2, 1)));
        r.Step(2);
        Assert.True(r.In(() => Dm.truthy(bob.will_escape_storage())));
        Assert.False(r.In(() => Dm.truthy(mouse.will_escape_storage())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheExperienceListCountsTheSpecialRolesAndTheAntagonists()
    {
        var (r, _, bob) = Room(17217);
        r.In(() =>
        {
            if (bob.mind == null)
                Waiting.NoSleep(bob.mind_initialize());
            var role = Dm.@new<datum_job>();
            role.title = ROLE_LIFEBRINGER;
            bob.mind.assigned_role = role;
        });
        var exp = r.In(() => bob.get_exp_list(30) as DmList);
        Assert.Equal(30f, r.In(() => Dm.num(exp[ROLE_LIFEBRINGER])));
        Assert.Equal(1, r.In(() => (int)length(exp)));
        r.In(() => bob.mind.assigned_role.title = "Some Odd Job");
        Assert.Equal(0, r.In(() => (int)length(bob.get_exp_list(30))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATramSlamThroughPlatingAndALatticeBreaksBothAndHurtsTheChest()
    {
        var (r, feed, bob) = Room(17218);
        r.Join(5, 4, "Alice");
        r.Step(2);
        Assert.Equal(0f, r.In(() => Dm.num(bob.get_brute_loss())));
        r.In(() => Waiting.NoSleep(bob.tram_slam_land()));
        Assert.Equal(0f, r.In(() => Dm.num(bob.get_brute_loss()))); // a plain floor holds

        r.In(() => Waiting.NoSleep((bob.loc as turf).ChangeTurf(typeof(turf_open_floor_plating))));
        var lattice = r.In(() => Dm.@new<obj_structure_lattice>(bob.loc));
        r.Step(2);
        r.In(() => Waiting.NoSleep(bob.tram_slam_land()));
        r.Step(2);
        float brute = r.In(() => Dm.num(bob.get_brute_loss()));
        Assert.InRange(brute, 10f, 30f);
        Assert.False(r.In(() => isplatingturf(bob.loc)), "the plating is smashed through");
        Assert.True(r.In(() => QDELETED(lattice)), "the lattice is smashed through");
        Assert.True(feed.Any("smashing through it"), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnOminousNosebleedBleedsTheHeadOrGivesAHeadacheOrNausea()
    {
        var (r, feed, bob) = Room(17219);
        var head = r.In(() => bob.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart);
        float before = r.In(() => Dm.num(head.generic_bleedstacks));
        r.In(() => bob.ominous_nosebleed());
        Assert.Equal(before + 5, r.In(() => Dm.num(head.generic_bleedstacks)));
        Assert.True(feed.Any("You get a nosebleed."));

        r.In(() => ADD_TRAIT(bob, TRAIT_NOBLOOD, "test"));
        r.In(() => bob.ominous_nosebleed());
        Assert.True(feed.Any("You get a headache."));

        var mouse = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(2, 2, 1)));
        r.Step(2);
        r.In(() => mouse.ominous_nosebleed()); // no client: the line goes nowhere, but the proc runs
        r.AssertNoRuntimes();
    }

    [Fact]
    public void BlockingAShotFlashesAnOverlayWithAFwooshForAMoment()
    {
        var (r, _, bob) = Room(17220);
        r.Join(5, 4, "Alice");
        r.Step(2);
        r.In(() => Waiting.NoSleep(bob.block_projectile_effects()));
        r.Step(1);
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_BLOCKING_PROJECTILES)), "a block is under way");
        Assert.Single(BlockOverlays(r, bob));
        Assert.NotEmpty(r.Sounds.Of(bob, "sound/items/weapons/fwoosh.ogg"));
        r.Step(Second);
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_BLOCKING_PROJECTILES)), "the next shot can be blocked again");
        Assert.Empty(BlockOverlays(r, bob));
        r.AssertNoRuntimes();
    }

    // blocking.dmi's three states, one of which a block flashes over the mob
    private static List<string> BlockOverlays(AudioRoom r, mob who) => r.In(() => Dm.each(who.overlays)
        .Select(o => Dm.str(o is IDmAppearance a ? a.icon_state : o))
        .Where(state => state is "wow" or "nice" or "good").ToList());

    [Fact]
    public void APainfulScreamIsHeldBackByAnalgesia()
    {
        var (r, _, bob) = Room(17221);
        r.In(() => ADD_TRAIT(bob, TRAIT_ANALGESIA, "test"));
        r.In(() => bob.painful_scream());
        r.Step(Second);
        // forcing it past painful_scream's own check still meets the scream emote's (emote.dm:469: no unintentional scream
        // under analgesia)
        r.In(() => bob.painful_scream(TRUE));
        r.Step(Second);
        Assert.DoesNotContain(r.Sounds.Heard, h => h.File != null && h.File.Contains("/scream/", StringComparison.Ordinal));
        r.In(() => REMOVE_TRAIT(bob, TRAIT_ANALGESIA, "test"));
        r.In(() => bob.painful_scream());
        r.Step(Second);
        Assert.Contains(r.Sounds.Heard, h => h.File != null && h.File.Contains("/scream/", StringComparison.Ordinal));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATrashBagCollectsEveryItemOnTheClickedTurfWithARustle()
    {
        var (r, _, bob) = Room(17222);
        var bag = Hold<obj_item_storage_bag_trash>(r, bob);
        turf pile = r.In(() => locate(4, 5, 1));
        obj_item first = r.In(() => (obj_item)Dm.@new<obj_item_pen>(pile));
        obj_item second = r.In(() => (obj_item)Dm.@new<obj_item_trash_chips>(pile));
        obj_item third = r.In(() => (obj_item)Dm.@new<obj_item_pen>(pile));
        r.Step(2);
        r.In(() => Waiting.NoSleep(bag.melee_attack_chain(bob, first)));
        r.Step(2 * Second);
        Assert.True(r.In(() => first.loc == bag && second.loc == bag && third.loc == bag), "the whole pile is in the bag");
        Assert.Contains(r.Sounds.Heard, h => h.File != null && h.File.Contains("rustle", StringComparison.Ordinal));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASameTypeCollectionLeavesTheOtherItemsOnTheTurf()
    {
        var (r, _, bob) = Room(17223);
        var bag = Hold<obj_item_storage_bag_trash>(r, bob);
        r.In(() => bag.atom_storage.collection_mode = COLLECT_SAME);
        turf pile = r.In(() => locate(4, 5, 1));
        obj_item pen = r.In(() => (obj_item)Dm.@new<obj_item_pen>(pile));
        obj_item other_pen = r.In(() => (obj_item)Dm.@new<obj_item_pen>(pile));
        obj_item chips = r.In(() => (obj_item)Dm.@new<obj_item_trash_chips>(pile));
        r.Step(2);
        r.In(() => Waiting.NoSleep(bag.melee_attack_chain(bob, pen)));
        r.Step(2 * Second);
        Assert.True(r.In(() => pen.loc == bag && other_pen.loc == bag), "both pens are collected");
        Assert.True(r.In(() => chips.loc == pile), "the chips stay");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASkittishRunnerDivesIntoALockerAndAWalkerDoesNot()
    {
        var (r, _, bob) = Room(17224);
        var closet = r.In(() => Dm.@new<obj_structure_closet>(locate(4, 5, 1)));
        r.Step(2);
        r.In(() => ADD_TRAIT(bob, TRAIT_SKITTISH, "test"));
        r.In(() => bob.move_intent = MOVE_INTENT_WALK);
        r.In(() => Waiting.NoSleep(bob.Move(get_step(bob, NORTH), NORTH)));
        r.Step(2);
        Assert.True(r.In(() => bob.loc is turf), "a walker only bumps the locker");

        r.In(() => bob.move_intent = MOVE_INTENT_RUN);
        r.In(() => Waiting.NoSleep(bob.Move(get_step(bob, NORTH), NORTH)));
        r.Step(2);
        Assert.True(r.In(() => bob.loc == closet), "a runner dives in");
        Assert.False(r.In(() => Dm.truthy(closet.opened)), "and the door shuts behind him");
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_IMMOBILIZED)), "he stays put for a moment");

        r.In(() => REMOVE_TRAIT(bob, TRAIT_SKITTISH, "test")); // detaches the element
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMobBleedsTheBloodOfItsBiotype()
    {
        var (r, _, _) = Room(17225);
        var mouse = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(2, 2, 1)));
        r.Step(2);
        Type BloodOf(int biotypes) => r.In(() =>
        {
            mouse.living_flags = Dm.num(Dm.bitor(mouse.living_flags, LIVING_CAN_HAVE_BLOOD));
            mouse.mob_biotypes = biotypes;
            return mouse.get_bloodtype()?.GetType();
        });
        Assert.Equal(typeof(datum_blood_type_slime), BloodOf(MOB_ORGANIC | MOB_SLIME));
        Assert.Equal(typeof(datum_blood_type_water), BloodOf(MOB_ORGANIC | MOB_PLANT));
        Assert.Equal(typeof(datum_blood_type_lizard), BloodOf(MOB_ORGANIC | MOB_REPTILE));
        Assert.Equal(typeof(datum_blood_type_oil), BloodOf(MOB_ROBOTIC));
        Assert.Equal(typeof(datum_blood_type_animal), BloodOf(MOB_ORGANIC | MOB_BEAST)); // blood.dm:529, the rest
        r.AssertNoRuntimes();
    }
}

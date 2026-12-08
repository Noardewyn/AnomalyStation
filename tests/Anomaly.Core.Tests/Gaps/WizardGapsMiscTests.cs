using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

// The Wizard's procs and its helpers' procs that the Wizard review found untranslated (group (c)).
public class WizardGapsMiscTests
{
    static turf LoadLair(AudioRoom room) => room.In(() =>
    {
        // The isolated world supplies a loaded lair, as WizardPersonalityAdmissionTests does.
        var lair = locate(7, 7, 1);
        SSmapping.loaded_lazy_templates ??= Dm.list();
        SSmapping.loaded_lazy_templates[LAZY_TEMPLATE_KEY_WIZARDDEN] = Dm.TRUE;
        var reservations = Dm.list();
        reservations.Add(new object[] { null });
        ((datum_lazy_template)GLOB.lazy_templates[LAZY_TEMPLATE_KEY_WIZARDDEN]).reservations = reservations;
        Dm.@new<obj_effect_landmark_start_wizard>(lair);
        return (turf)lair;
    });

    [Fact]
    public void NewWizardSeesTilesBlessedBeforeTheirGain()
    {
        var room = new AudioRoom(9, 9);
        var wizard = room.Join(3, 3, "Seer");
        room.In(() =>
        {
            var tile = locate(5, 5, 1) as turf;
            Waiting.NoSleep(tile.AddElement(typeof(datum_element_blessed_turf)));
            var blessing = Assert.IsType<datum_atom_hud_alternate_appearance_basic_blessed_aware>(tile.alternate_appearances["blessing"]);
            Assert.False(Dm.truthy(blessing.hud_users_all_z_levels[wizard]));
            var role = Dm.@new<datum_antagonist_wizard>();
            role.move_to_lair = FALSE;
            role.give_objectives = FALSE;
            role.allow_rename = FALSE;
            Waiting.NoSleep(wizard.mind.add_antag_datum(role));
            Assert.True(Dm.truthy(blessing.hud_users_all_z_levels[wizard]));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void AdminSendToLairAndRespawnPlaceTheWizardInTheLair()
    {
        var room = new AudioRoom(9, 9);
        var wizard = room.Join(3, 3, "Magus");
        var lair = LoadLair(room);
        room.In(() =>
        {
            var role = Dm.@new<datum_antagonist_wizard>();
            role.move_to_lair = FALSE;
            role.give_objectives = FALSE;
            role.allow_rename = FALSE;
            Waiting.NoSleep(wizard.mind.add_antag_datum(role));
            Assert.NotSame(lair, get_turf(wizard));
            var send = Assert.IsType<datum_callback>(((DmList)role.get_admin_commands())["Send to Lair"]);
            Waiting.NoSleep(send.Invoke());
            Assert.Same(lair, get_turf(wizard));
            Waiting.NoSleep(wizard.forceMove(locate(2, 2, 1)));
            Assert.True(Dm.truthy(Waiting.NoSleep(role.on_respawn(wizard))));
            Assert.Same(lair, get_turf(wizard));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void LaughterDemonDeathRevivesItsGuestsWithoutTheStatChangeEjection()
    {
        var room = new AudioRoom(9, 7);
        var feed = GapsHarness.Listen(room);
        room.Join(5, 3, "Witness");
        var guest = room.Dummy(3, 3);
        room.In(() =>
        {
            var tile = get_turf(guest);
            var demon = Dm.@new<mob_living_basic_demon_slaughter_laughter>(tile);
            var spell = Assert.IsType<datum_action_cooldown_spell_jaunt_bloodcrawl_slaughter_demon_funny>(
                Dm.locate_type(typeof(datum_action_cooldown_spell_jaunt_bloodcrawl_slaughter_demon_funny), demon.actions));
            Waiting.NoSleep(guest.death());
            Waiting.NoSleep(guest.forceMove(demon));
            spell.on_victim_consumed(guest, demon);
            Waiting.NoSleep(demon.death());
            Assert.Same(tile, guest.loc);
            Assert.False(Dm.eq(guest.stat, DEAD));
        });
        // tg unregisters the guest's signals before reviving, so on_victim_statchange never ejects it a second time.
        Assert.False(feed.Any("falls out of the air"));
        room.AssertNoRuntimes();
    }

    [Theory]
    [InlineData(EXPLODE_HEAVY, 60)]
    [InlineData(EXPLODE_LIGHT, 30)]
    public void LaughterDemonTakesTgsFlatExplosionDamage(int severity, int brute)
    {
        var room = new AudioRoom(7, 7);
        room.In(() =>
        {
            var demon = Dm.@new<mob_living_basic_demon_slaughter_laughter>(locate(3, 3, 1));
            Assert.True(Dm.truthy(demon.ex_act(severity)));
            Assert.Equal(brute, Dm.num(demon.get_brute_loss()));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void LaughterDemonDiesToADevastatingExplosion()
    {
        var room = new AudioRoom(7, 7);
        room.In(() =>
        {
            var demon = Dm.@new<mob_living_basic_demon_slaughter_laughter>(locate(3, 3, 1));
            demon.ex_act(EXPLODE_DEVASTATE);
            Assert.True(Dm.eq(demon.stat, DEAD));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void ContractFrogIsLiveAndHoldsStillOnlyWhileLeaping()
    {
        var room = new AudioRoom(9, 7);
        room.In(() =>
        {
            var frog = Dm.@new<mob_living_basic_leaper>(locate(3, 3, 1));
            Assert.False(InertSeam.IsInert(frog));
            Assert.NotNull(frog.ai_controller as datum_ai_controller);
            Assert.NotNull(Dm.locate_type(typeof(datum_action_cooldown_mob_cooldown_belly_flop), frog.actions));
            Waiting.Detach(frog.throw_at(locate(6, 3, 1), 3, 1));
            Assert.True(HAS_TRAIT_FROM(frog, TRAIT_IMMOBILIZED, LEAPING_TRAIT));
            frog.throw_impact(locate(6, 3, 1));
            Assert.False(HAS_TRAIT_FROM(frog, TRAIT_IMMOBILIZED, LEAPING_TRAIT));
        });
        room.AssertNoRuntimes();
    }

    // DEVIATION(DV1025): with no client the prompts end at once; the contract stays in the player's hands and nothing else is left.
    [Fact]
    public void FrogContractWithoutAClientStaysWithThePlayerAndDropsTheUnfinishedFrog()
    {
        var room = new AudioRoom(7, 7);
        var user = room.Dummy(3, 3);
        room.In(() =>
        {
            var contract = Dm.@new<obj_item_frog_contract>(user.loc);
            Waiting.NoSleep(user.put_in_hands(contract));
            Waiting.NoSleep(contract.create_frog(user));
            Assert.False(QDELETED(contract));
            Assert.Same(user, contract.loc);
            Assert.Null(Dm.locate_type(typeof(obj_item_frog_statue), user.contents));
            Assert.Null(Dm.locate_type(typeof(mob_living_basic_leaper), user.loc.contents));
        });
        room.AssertNoRuntimes();
    }

    // DEVIATION(DV1025): with no client and the contract gone, the frog is still delivered, with its default name and colour.
    [Fact]
    public void FrogContractGoneWithoutAClientStillDeliversTheStatue()
    {
        var room = new AudioRoom(7, 7);
        var user = room.Dummy(3, 3);
        room.In(() =>
        {
            var contract = Dm.@new<obj_item_frog_contract>(user.loc);
            Waiting.NoSleep(user.put_in_hands(contract));
            qdel(contract);
            Waiting.NoSleep(contract.create_frog(user));
            var statue = Assert.IsType<obj_item_frog_statue>(Dm.locate_type(typeof(obj_item_frog_statue), user.contents));
            Assert.Same(user, statue.loc);
            var frog = Assert.IsType<mob_living_basic_leaper>(statue.contained_frog);
            Assert.Same(statue, frog.loc);
            Assert.Equal("leaper", frog.name);
        });
        room.AssertNoRuntimes();
    }
    [Fact]
    public void FrogStatueTellsOnlyAWizardWhatUsingItWillDo()
    {
        var room = new AudioRoom(7, 7);
        var wizard = room.Join(3, 3, "Keeper");
        var bystander = room.Dummy(4, 3);
        room.In(() =>
        {
            var statue = Dm.@new<obj_item_frog_statue>(wizard.loc);
            var role = Dm.@new<datum_antagonist_wizard>();
            role.move_to_lair = FALSE;
            role.give_objectives = FALSE;
            role.allow_rename = FALSE;
            Waiting.NoSleep(wizard.mind.add_antag_datum(role));
            static string Text(object lines) => string.Join("\n", Dm.each<object>((DmList)lines).Select(Dm.str));
            Assert.Contains("no frogs linked", Text(Waiting.NoSleep(statue.examine(wizard))));
            Assert.DoesNotContain("no frogs linked", Text(Waiting.NoSleep(statue.examine(bystander))));
            statue.set_new_frog(Dm.@new<mob_living_basic_leaper>(statue));
            Assert.Contains("release", Text(Waiting.NoSleep(statue.examine(wizard))));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void NecromanticStoneDressesItsServantInTheRomanOutfit()
    {
        var room = new AudioRoom(7, 7);
        var body = room.Dummy(3, 3);
        room.In(() =>
        {
            var stone = Dm.@new<obj_item_necromantic_stone>(body.loc);
            Waiting.NoSleep(stone.equip_revived_servant(body));
            Assert.IsAssignableFrom<obj_item_clothing_under_costume_roman>(body.w_uniform);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void RunicVendorFlickersAwayWhenDeconstructed()
    {
        var room = new AudioRoom(9, 9);
        var feed = GapsHarness.Listen(room);
        room.Join(3, 3, "Witness");
        room.In(() =>
        {
            var vendor = Dm.@new<obj_machinery_vending_runic_vendor>(locate(4, 4, 1));
            Waiting.NoSleep(vendor.deconstruct(FALSE));
            Assert.True(QDELETED(vendor));
        });
        Assert.True(feed.Any("flickers and disappears!"));
        room.AssertNoRuntimes();
    }

    [Fact]
    public void RunicVendorOffersTheScepterItsScreentips()
    {
        var room = new AudioRoom(9, 9);
        var user = room.Dummy(3, 3);
        room.In(() =>
        {
            var vendor = Dm.@new<obj_machinery_vending_runic_vendor>(locate(4, 4, 1));
            var context = Dm.list();
            var scepter = Dm.@new<obj_item_runic_vendor_scepter>(user.loc);
            Assert.Equal(CONTEXTUAL_SCREENTIP_SET, vendor.add_context(vendor, context, scepter, user));
            Assert.Equal("Detonate", Dm.str(context[SCREENTIP_CONTEXT_LMB]));
            Assert.Equal("Force push", Dm.str(context[SCREENTIP_CONTEXT_RMB]));
        });
        room.AssertNoRuntimes();
    }

    // The contract frog's abilities, riding and pet commands, live with the leaper (leaper_abilities.dm, leaper_ai.dm, riding_mob.dm).
    static void RunFor(AudioRoom room, float deciseconds)
    {
        float end = room.In(() => world.time) + deciseconds;
        while (room.In(() => world.time) < end)
            room.Step();
    }

    static mob_living_basic_leaper StillLeaper(AudioRoom room, int x, int y) => room.In(() =>
    {
        var frog = Dm.@new<mob_living_basic_leaper>(locate(x, y, 1));
        ADD_TRAIT(frog, TRAIT_AI_PAUSED, MAGIC_TRAIT);
        return frog;
    });

    [Fact]
    public void LeaperBubblePoisonsAndPinsWhoeverStepsIntoItThenPops()
    {
        var room = new AudioRoom(9, 7);
        var victim = room.Dummy(3, 3);
        var frog = StillLeaper(room, 2, 3);
        room.In(() =>
        {
            var tile = locate(4, 3, 1) as turf;
            var bubble = Dm.@new<obj_structure_leaper_bubble>(tile);
            Waiting.NoSleep(frog.forceMove(tile));
            Assert.False(QDELETED(bubble));
            Waiting.NoSleep(victim.forceMove(tile));
            Assert.True(QDELETED(bubble));
            Assert.True(Dm.truthy(victim.IsParalyzed()));
            Assert.Equal(5, Dm.num(((datum_reagents)victim.reagents).get_reagent_amount(typeof(datum_reagent_toxin_leaper_venom))));
            Assert.NotNull(Dm.locate_type(typeof(obj_effect_temp_visual_leaper_projectile_impact), tile));
            Assert.NotNull(Dm.locate_type(typeof(obj_effect_decal_cleanable_leaper_sludge), tile));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void LeaperBubbleShotLeavesABubbleWhereItRunsOut()
    {
        var room = new AudioRoom(7, 7);
        room.In(() =>
        {
            var tile = locate(3, 3, 1) as turf;
            var shot = Dm.@new<obj_projectile_leaper>(tile);
            Waiting.NoSleep(shot.on_range());
            Assert.True(QDELETED(shot));
            Assert.NotNull(Dm.locate_type(typeof(obj_structure_leaper_bubble), tile));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void LeaperVenomHurtsOnlyAboveFiveUnits()
    {
        var room = new AudioRoom(7, 7);
        var victim = room.Dummy(3, 3);
        room.In(() =>
        {
            var holder = (datum_reagents)victim.reagents;
            Waiting.NoSleep(holder.add_reagent(typeof(datum_reagent_toxin_leaper_venom), 5));
            var venom = Assert.IsType<datum_reagent_toxin_leaper_venom>(holder.has_reagent(typeof(datum_reagent_toxin_leaper_venom)));
            Assert.Null(Waiting.NoSleep(venom.on_mob_life(victim, 2, 1)));
            Assert.Equal(0, Dm.num(victim.get_tox_loss()));
            venom.volume = 10;
            Assert.Equal(UPDATE_MOB_HEALTH, Waiting.NoSleep(venom.on_mob_life(victim, 2, 1)));
            Assert.Equal(2.5f, Dm.num(victim.get_tox_loss()));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void BloodRainDropsEightBubblesAroundTheLeaper()
    {
        var room = new AudioRoom(13, 13);
        var frog = StillLeaper(room, 6, 6);
        room.In(() =>
        {
            var rain = Assert.IsType<datum_action_cooldown_mob_cooldown_blood_rain>(Dm.locate_type(typeof(datum_action_cooldown_mob_cooldown_blood_rain), frog.actions));
            Assert.True(Dm.truthy(Waiting.NoSleep(rain.Activate(null))));
            Assert.NotNull(Dm.locate_type(typeof(obj_effect_temp_visual_blood_drop_rising), get_turf(frog)));
        });
        RunFor(room, 4 * SECONDS);
        Assert.Equal(8, room.In(() => Dm.each<turf>(block(1, 1, 1, 13, 13, 1)).Count(tile => Dm.locate_type(typeof(obj_structure_leaper_bubble), tile) != null)));
        room.AssertNoRuntimes();
    }

    [Fact]
    public void BellyFlopLandsOnTheTargetAndThrowsThoseBesideIt()
    {
        var room = new AudioRoom(13, 9);
        var feed = GapsHarness.Listen(room);
        room.Join(10, 6, "Witness");
        var victim = room.Dummy(7, 4);
        // a 35-point hit can roll a wound, whose determination reagent then heals the chest: keep the damage exact
        room.In(() => ADD_TRAIT(victim, TRAIT_NEVER_WOUNDED, "test"));
        var frog = StillLeaper(room, 2, 4);
        room.In(() =>
        {
            var flop = Assert.IsType<datum_action_cooldown_mob_cooldown_belly_flop>(Dm.locate_type(typeof(datum_action_cooldown_mob_cooldown_belly_flop), frog.actions));
            Assert.True(Dm.truthy(Waiting.NoSleep(flop.Activate(locate(6, 4, 1)))));
        });
        RunFor(room, 2 * SECONDS);
        room.In(() =>
        {
            Assert.Same(locate(6, 4, 1), frog.loc);
            Assert.False(HAS_TRAIT_FROM(frog, TRAIT_IMMOBILIZED, LEAPING_TRAIT));
            Assert.Equal(35, Dm.num(victim.get_brute_loss()));
        });
        // The throw goes a random way (pick(GLOB.alldirs)) and may be blocked by the leaper itself; the message follows it.
        Assert.True(feed.Any("is thrown clear of"));
        room.AssertNoRuntimes();
    }

    [Fact]
    public void LeaperPetCommandsSayWhatTheLeaperWillDo()
    {
        var room = new AudioRoom(7, 7);
        var frog = StillLeaper(room, 3, 3);
        room.In(() =>
        {
            var target = locate(4, 3, 1) as atom;
            Assert.Null(Dm.@new<datum_pet_command_use_ability_bubble>().retrieve_command_text(frog, null));
            Assert.Contains("to shoot a bubble towards", Dm.str(Dm.@new<datum_pet_command_use_ability_bubble>().retrieve_command_text(frog, target)));
            Assert.Contains("to unleash a volley of rain!", Dm.str(Dm.@new<datum_pet_command_untargeted_ability_blood_rain>().retrieve_command_text(frog, null)));
            Assert.Contains("to summon some explosive frogs!", Dm.str(Dm.@new<datum_pet_command_untargeted_ability_summon_toad>().retrieve_command_text(frog, null)));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void LeaperCarriesItsFriendAndListensToTheirPointing()
    {
        var room = new AudioRoom(9, 7);
        var rider = room.Join(4, 3, "Rider");
        var frog = StillLeaper(room, 3, 3);
        room.In(() =>
        {
            Waiting.NoSleep(frog.befriend(rider));
            Waiting.NoSleep(frog.buckle_mob(rider, TRUE));
            Assert.Same(frog, rider.buckled);
            var riding = Assert.IsType<datum_component_riding_creature_leaper>(frog.GetComponent(typeof(datum_component_riding_creature_leaper)));
            Assert.NotNull(rider._listen_lookup?[COMSIG_MOVABLE_POINTED]);
            Assert.Equal(MOB_ABOVE_PIGGYBACK_LAYER, Dm.num(((DmList)riding.get_parent_offsets_and_layers()[TEXT_EAST])[3]));
            Assert.Equal(51, Dm.num(((DmList)riding.get_rider_offsets_and_layers()[TEXT_SOUTH])[2]));
            // Pointing at an open floor is not an attack.
            riding.attack_pointed(rider, locate(5, 3, 1));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void SummonedToadsTakeTheLeapersSide()
    {
        var room = new AudioRoom(7, 7);
        var frog = StillLeaper(room, 3, 3);
        room.In(() =>
        {
            frog.set_faction(Dm.list("leaper_pack"));
            var toads = Assert.IsType<datum_action_cooldown_spell_conjure_limit_summons_create_suicide_toads>(
                Dm.locate_type(typeof(datum_action_cooldown_spell_conjure_limit_summons_create_suicide_toads), frog.actions));
            var toad = Dm.@new<mob_living_basic_frog_suicide>(locate(4, 3, 1));
            Waiting.NoSleep(toads.post_summon(toad, null));
            Assert.True(Dm.@in("leaper_pack", toad.get_faction()));
        });
        room.AssertNoRuntimes();
    }
}

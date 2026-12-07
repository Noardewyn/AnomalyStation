using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

public class WizardEquipmentTests
{
    [Theory]
    [InlineData(typeof(obj_item_teleport_rod), true)]
    [InlineData(typeof(obj_item_teleport_rod_admin), false)]
    public void TeleportRodFloorPickupUsesActualActiveHand(Type rodType, bool causesFlux)
    {
        var room = new AudioRoom(7, 7);
        var holder = room.Join(3, 3, "Holder");
        room.Step(10);
        var rod = room.In(() => (obj_item_teleport_rod)Dm.@new(rodType, holder.loc));
        room.In(() =>
        {
            Assert.Same(holder.loc, rod.loc);
            Assert.Null(holder.get_active_held_item());
            Assert.False(HAS_MIND_TRAIT(holder, TRAIT_MAGICALLY_GIFTED));
            Assert.Null(holder.has_status_effect(typeof(datum_status_effect_teleport_flux_perma)));
            Assert.False(InertSeam.HasUndeclaredOverride(rod, "equipped"));
        });
        GapsHarness.Click(room, holder, rod);
        room.Step(4);
        room.In(() =>
        {
            Assert.Same(rod, holder.get_active_held_item());
            Assert.Same(holder, rod.loc);
            Assert.Equal(causesFlux, holder.has_status_effect(typeof(datum_status_effect_teleport_flux_perma)) != null);
        });
        room.AssertNoRuntimes();
    }

    [Theory]
    [MemberData(nameof(EquipmentRows))]
    public void NativeItemPurchaseSpendsPointsAndCreatesMarkedEquipment(Type rowType)
    {
        var room = new AudioRoom(7, 7);
        var buyer = room.Join(3, 3, "Purchaser");
        room.In(() =>
        {
            var book = Dm.@new<obj_item_spellbook>(buyer.loc);
            var entry = (datum_spellbook_entry_item)Dm.@new(rowType);
            var before = book.uses;
            Assert.True(Dm.truthy(Waiting.NoSleep(book.purchase_entry(entry, buyer))));
            Assert.Equal(before - entry.cost, book.uses);
            Assert.Equal(1, entry.times);
            var equipment = Dm.locate_type(entry.item_path, buyer.contents) as obj_item
                ?? Dm.locate_type(entry.item_path, buyer.loc.contents) as obj_item;
            Assert.NotNull(equipment);
            Assert.True(HAS_TRAIT(equipment, TRAIT_CONTRABAND));
            Assert.False(Dm.truthy(entry.refundable));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void ChaosStaffSelectsAPinnedProjectileAndRechambersIt()
    {
        var room = new AudioRoom(11, 7);
        var wizard = room.Join(3, 3, "Chaos");
        var target = room.Dummy(7, 3);
        room.In(() =>
        {
            ADD_TRAIT(wizard, TRAIT_MAGICALLY_GIFTED, "test");
            var staff = (obj_item_gun_magic_staff_chaos)Waiting.NoSleep(
                Dm.@new<datum_spellbook_entry_item_staffchaos>().buy_spell(wizard, null, FALSE));
            var charges = staff.charges;
            Waiting.Detach(staff.process_fire(target, wizard));
            Assert.Equal(charges - 1, staff.charges);
            Assert.True(Dm.@in(staff.chambered.projectile_type, staff.allowed_projectile_types));
            Assert.Equal(staff.chambered.projectile_type, staff.chambered.loaded_projectile.GetType());
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void NecromanticStoneRaisesAConnectedCorpse()
    {
        var room = new AudioRoom(9, 7);
        var wizard = room.Join(3, 3, "Raiser");
        var body = room.Join(4, 3, "Servant");
        room.In(() =>
        {
            var stone = (obj_item_necromantic_stone)Waiting.NoSleep(
                Dm.@new<datum_spellbook_entry_item_necrostone>().buy_spell(wizard, null, FALSE));
            Waiting.NoSleep(body.death());
            Waiting.NoSleep(stone.attack__proc(body, wizard));
            Assert.False(Dm.eq(body.stat, DEAD));
            Assert.True(Dm.@in(body, stone.spooky_scaries));
            Assert.Equal(stone.applied_species, body.dna.species.GetType());
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void PurchasedHealingStaffCanBePickedUpAndRevivesThroughGunUse()
    {
        var room = new AudioRoom(11, 7);
        var user = room.Join(3, 3, "Healer");
        var feed = GapsHarness.Listen(room);
        var target = room.Dummy(6, 3);
        var staff = room.In(() =>
        {
            var book = Dm.@new<obj_item_spellbook>(user.loc);
            Waiting.NoSleep(user.put_in_hands(Dm.@new<obj_item_crowbar>(user.loc)));
            Waiting.NoSleep(user.put_in_hands(Dm.@new<obj_item_wrench>(user.loc)));
            var row = Dm.@new<datum_spellbook_entry_item_staffhealing>();
            Assert.True(Dm.truthy(Waiting.NoSleep(book.purchase_entry(row, user))));
            var item = Assert.IsType<obj_item_gun_magic_staff_healing>(Dm.locate_type(row.item_path, user.loc.contents));
            Assert.False(InertSeam.HasUndeclaredOverride(item, "pickup"));
            Waiting.NoSleep(user.dropItemToGround((obj_item)user.get_active_held_item()));
            return item;
        });
        GapsHarness.Click(room, user, staff);
        room.Step(4);
        Assert.True(feed.Any("The staff feels weaker as you touch it"), string.Join("\n", feed.Chat.Select(message => message.Html)));
        room.In(() =>
        {
            Assert.Same(staff, user.get_active_held_item());
            ADD_TRAIT(user, TRAIT_MAGICALLY_GIFTED, "test");
            Waiting.NoSleep(target.death());
            Assert.True(Dm.eq(target.stat, DEAD));
        });
        room.Step(24);
        var charges = staff.charges;
        GapsHarness.Click(room, user, target);
        room.Step(20);
        room.In(() =>
        {
            Assert.False(Dm.eq(target.stat, DEAD));
            Assert.Equal(charges - 1, staff.charges);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void ScepterEquipAppliesFluxOnlyToUngiftedHandsAndDropClearsIt()
    {
        var room = new AudioRoom(7, 7);
        var person = room.Dummy(3, 3);
        room.In(() =>
        {
            var item = Dm.@new<obj_item_teleport_rod>(person.loc);
            Assert.IsType<particles_teleport_flux_small>(item.particles);
            Assert.False(InertSeam.HasUndeclaredOverride(item, "equipped"));
            Waiting.NoSleep(person.put_in_active_hand(item));
            Assert.NotNull(person.has_status_effect(typeof(datum_status_effect_teleport_flux_perma)));
            Waiting.NoSleep(person.dropItemToGround(item));
            Assert.NotNull(person.has_status_effect(typeof(datum_status_effect_teleport_flux_perma)));
        });
        var ticks = room.In(() => (int)Math.Ceiling(Dm.num(Dm.initial(typeof(datum_status_effect_teleport_flux), (datum_status_effect e) => e.duration)) / Dm.world.tick_lag));
        room.Step(ticks + 4);
        room.In(() => Assert.Null(person.has_status_effect(typeof(datum_status_effect_teleport_flux_perma))));
        room.AssertNoRuntimes();
    }

    public static TheoryData<Type> EquipmentRows => new()
    {
        typeof(datum_spellbook_entry_item_staffanimation),
        typeof(datum_spellbook_entry_item_soulstones),
        typeof(datum_spellbook_entry_item_necrostone),
        typeof(datum_spellbook_entry_item_contract),
        typeof(datum_spellbook_entry_item_guardian),
        typeof(datum_spellbook_entry_item_bloodbottle),
        typeof(datum_spellbook_entry_item_hugbottle),
        typeof(datum_spellbook_entry_item_vendormancer),
        typeof(datum_spellbook_entry_item_staffhealing),
        typeof(datum_spellbook_entry_item_lockerstaff),
        typeof(datum_spellbook_entry_item_scryingorb),
        typeof(datum_spellbook_entry_item_wands),
        typeof(datum_spellbook_entry_item_wands_discount),
        typeof(datum_spellbook_entry_item_armor),
        typeof(datum_spellbook_entry_item_warpwhistle),
        typeof(datum_spellbook_entry_item_staffdoor),
        typeof(datum_spellbook_entry_item_teleport_rod),
        typeof(datum_spellbook_entry_item_staffchaos),
        typeof(datum_spellbook_entry_item_staffchange),
        typeof(datum_spellbook_entry_item_mjolnir),
        typeof(datum_spellbook_entry_item_singularity_hammer),
        typeof(datum_spellbook_entry_item_spellblade),
        typeof(datum_spellbook_entry_item_highfrequencyblade),
        typeof(datum_spellbook_entry_item_frog_contract),
        typeof(datum_spellbook_entry_item_staffshrink),
    };

    [Fact]
    public void WizardDeckAllowsMultipleGuardians()
    {
        var room = new AudioRoom(9, 7);
        var wizard = room.Join(3, 3, "GuardianMaster");
        var volunteer = room.Join(4, 3, "GuardianSpirit");
        room.In(() =>
        {
            var candidate = Assert.IsType<mob_dead_observer>(volunteer.ghostize(TRUE));
            var deck = (obj_item_guardian_creator_wizard)Waiting.NoSleep(Dm.@new<datum_spellbook_entry_item_guardian>().buy_spell(wizard, null, FALSE));
            var body = Assert.IsAssignableFrom<mob_living_basic_guardian>(
                Waiting.NoSleep(deck.spawn_guardian(wizard, candidate, typeof(mob_living_basic_guardian_standard))));
            Assert.True(Dm.@in(body, wizard.get_all_linked_holoparasites()));
            Assert.True(Dm.truthy(deck.allow_multiple));
        });
        room.AssertNoRuntimes();
    }

    [Theory]
    [InlineData(APPRENTICE_DESTRUCTION, typeof(datum_action_cooldown_spell_pointed_projectile_fireball))]
    [InlineData(APPRENTICE_BLUESPACE, typeof(datum_action_cooldown_spell_jaunt_ethereal_jaunt))]
    [InlineData(APPRENTICE_HEALING, typeof(datum_action_cooldown_spell_charge))]
    [InlineData(APPRENTICE_ROBELESS, typeof(datum_action_cooldown_spell_pointed_mind_transfer))]
    public void ContractDeliversTheSelectedSchool(string school, Type expectedSpell)
    {
        var room = new AudioRoom(9, 7);
        var wizard = room.Join(3, 3, "Teacher");
        var volunteer = room.Join(4, 3, "Pupil");
        room.In(() =>
        {
            var client = volunteer.client;
            var tile = get_turf(wizard);
            var contract = (obj_item_antag_spawner_contract)Waiting.NoSleep(Dm.@new<datum_spellbook_entry_item_contract>().buy_spell(wizard, null, FALSE));
            Waiting.NoSleep(contract.spawn_antag(client, tile, school, wizard.mind));
            var pupil = Assert.IsType<mob_living_carbon_human>(client.mob);
            Assert.NotSame(volunteer, pupil);
            var apprentice = Assert.IsType<datum_antagonist_wizard_apprentice>(pupil.mind.has_antag_datum(typeof(datum_antagonist_wizard_apprentice)));
            Assert.Same(wizard.mind, apprentice.master);
            Assert.Equal(school, apprentice.school);
            Assert.True(HAS_TRAIT(pupil, TRAIT_INTROVERT));
            Assert.True(Dm.@in(typeof(datum_personality_callous), pupil.personalities));
            Assert.NotNull(Dm.locate_type(expectedSpell, pupil.actions));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void UsedContractCannotBeRefunded()
    {
        var room = new AudioRoom(7, 7);
        var buyer = room.Dummy(3, 3);
        room.In(() =>
        {
            var book = Dm.@new<obj_item_spellbook>(buyer.loc);
            var entry = Dm.@new<datum_spellbook_entry_item_contract>();
            book.entries.Add(entry);
            entry.times = 1;
            var tool = (obj_item_antag_spawner_contract)Waiting.NoSleep(entry.buy_spell(buyer, book, FALSE));
            tool.used = TRUE;
            Assert.True(Dm.eq(ITEM_INTERACT_BLOCKING, Waiting.NoSleep(book.item_interaction(buyer, tool))));
            Assert.False(QDELETED(tool));
            Assert.Equal(1, entry.times);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void ArmorPurchaseMovesThePackContentsAndStartsTheSuit()
    {
        var room = new AudioRoom(7, 7);
        var user = room.Dummy(3, 3);
        room.In(() =>
        {
            var oldPack = Dm.@new<obj_item_storage_backpack>(user.loc);
            var cargo = Dm.@new<obj_item_crowbar>(oldPack);
            Waiting.NoSleep(user.equip_to_slot_if_possible(oldPack, ITEM_SLOT_BACK));
            // The pinned proc removes the outer suit and headgear before activating the MOD.
            Waiting.NoSleep(user.equip_to_slot_if_possible(Dm.@new<obj_item_clothing_suit_wizrobe>(user.loc), ITEM_SLOT_OCLOTHING));
            Waiting.NoSleep(user.equip_to_slot_if_possible(Dm.@new<obj_item_clothing_head_wizard>(user.loc), ITEM_SLOT_HEAD));
            var mod = (obj_item_mod_control_pre_equipped_enchanted)Waiting.NoSleep(
                Dm.@new<datum_spellbook_entry_item_armor>().buy_spell(user, null, FALSE));
            Assert.Same(mod, user.back);
            Assert.IsAssignableFrom<obj_item_mod_module_storage>(cargo.loc);
            Assert.True(Dm.truthy(mod.active));
            Assert.NotNull(Dm.locate_type(typeof(obj_item_mod_module_energy_shield_wizard), mod.modules));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void DemonBottleSpawnsItsOwnBodyAndGrantsBloodCrawl()
    {
        var room = new AudioRoom(7, 7);
        var volunteer = room.Join(3, 3, "Volunteer");
        room.In(() =>
        {
            var tile = get_turf(volunteer);
            var bottle = Dm.@new<obj_item_antag_spawner_slaughter_demon>(tile);
            var client = volunteer.client;
            Waiting.NoSleep(bottle.spawn_antag(client, tile));
            var demon = Assert.IsType<mob_living_basic_demon_slaughter>(client.mob);
            Assert.NotNull(demon.mind.has_antag_datum(typeof(datum_antagonist_slaughter)));
            room.AssertNoRuntimes();
            Assert.NotNull(Dm.locate_type(typeof(datum_action_cooldown_spell_jaunt_bloodcrawl_slaughter_demon), demon.actions));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void WizardScepterTeleportsToTargetAndSecondUseDealsFluxDamage()
    {
        var room = new AudioRoom(12, 9);
        var user = room.Dummy(4, 4);
        room.In(() =>
        {
            ADD_TRAIT(user, TRAIT_MAGICALLY_GIFTED, "test");
            var rod = (obj_item_teleport_rod)Waiting.NoSleep(Dm.@new<datum_spellbook_entry_item_teleport_rod>().buy_spell(user, null, FALSE));
            var start = get_turf(user);
            var dest = locate(6, 4, 1);
            Assert.True(Dm.eq(ITEM_INTERACT_SUCCESS, Waiting.NoSleep(rod.ranged_interact_with_atom(dest, user))));
            Assert.Same(dest, get_turf(user));
            Assert.NotNull(user.has_status_effect(typeof(datum_status_effect_teleport_flux)));
            var before = Dm.num(user.get_brute_loss());
            Assert.True(Dm.eq(ITEM_INTERACT_SUCCESS, Waiting.NoSleep(rod.ranged_interact_with_atom(start, user))));
            Assert.True(Dm.num(user.get_brute_loss()) > before);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void WhistleCallsOnlyOneTornadoAndClearsItsHolderOnDeletion()
    {
        var room = new AudioRoom(19, 7);
        var user = room.Dummy(9, 4);
        room.In(() =>
        {
            var whistle = (obj_item_warp_whistle)Waiting.NoSleep(Dm.@new<datum_spellbook_entry_item_warpwhistle>().buy_spell(user, null, FALSE));
            Waiting.NoSleep(whistle.attack_self(user));
            Waiting.NoSleep(whistle.attack_self(user));
            Assert.Same(user, whistle.whistler);
            var tornado = Assert.Single(Dm.each<obj_effect_temp_visual_teleporting_tornado>(range(8, user)));
            room.AssertNoRuntimes();
            Assert.Same(whistle, tornado.whistle);
            qdel(tornado);
            Assert.Null(whistle.whistler);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void SoulstoneKitIncludesShardsAndGrantsTheConstructSpell()
    {
        var room = new AudioRoom(7, 7);
        var wizard = room.Dummy(3, 3);
        room.In(() =>
        {
            var kit = (obj_item_storage_belt_soulstone_full)Waiting.NoSleep(Dm.@new<datum_spellbook_entry_item_soulstones>().buy_spell(wizard, null, FALSE));
            Assert.NotEmpty(Dm.each<obj_item_soulstone>(kit.contents));
            var spell = Assert.IsType<datum_action_cooldown_spell_conjure_construct>(Dm.locate_type(typeof(datum_action_cooldown_spell_conjure_construct), wizard.actions));
            Waiting.NoSleep(spell.cast(wizard));
            Assert.NotNull(Dm.locate_type(typeof(obj_structure_constructshell), get_turf(wizard).contents));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void PurchasedStaffAnimatesAnItemAndLeavesBlacklistedTableAlone()
    {
        var room = new AudioRoom(7, 7);
        var wizard = room.Dummy(3, 3);
        room.In(() =>
        {
            var tile = get_turf(wizard);
            var staff = (obj_item_gun_magic_staff_animate)Waiting.NoSleep(Dm.@new<datum_spellbook_entry_item_staffanimation>().buy_spell(wizard, null, FALSE));
            room.AssertNoRuntimes();
            var bolt = Assert.IsType<obj_projectile_magic_animate>(staff.chambered.loaded_projectile);
            bolt.firer = wizard;
            var table = Dm.@new<obj_structure_table>(tile);
            Waiting.NoSleep(bolt.on_hit(table, 0));
            Assert.Null(Dm.locate_type(typeof(mob_living_basic_mimic_copy), tile.contents));
            var item = Dm.@new<obj_item_crowbar>(tile);
            Waiting.NoSleep(bolt.on_hit(item, 0));
            Assert.NotNull(Dm.locate_type(typeof(mob_living_basic_mimic_copy), tile.contents));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void SpellbladeCannotParryAProjectile()
    {
        var room = new AudioRoom(7, 7);
        var wizard = room.Dummy(3, 3);
        room.In(() =>
        {
            var blade = (obj_item_gun_magic_staff_spellblade)Waiting.NoSleep(Dm.@new<datum_spellbook_entry_item_spellblade>().buy_spell(wizard, null, FALSE));
            room.AssertNoRuntimes();
            Assert.IsType<obj_projectile_magic_spellblade>(blade.chambered.loaded_projectile);
            Assert.True(Dm.truthy(Waiting.NoSleep(blade.hit_reaction(wizard, final_block_chance: 100, attack_type: MELEE_ATTACK))));
            Assert.False(Dm.truthy(Waiting.NoSleep(blade.hit_reaction(wizard, final_block_chance: 100, attack_type: PROJECTILE_ATTACK))));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void MjollnirOnlyShocksOnAWieldedMeleeHit()
    {
        var room = new AudioRoom(11, 7);
        var buyer = room.Dummy(4, 3);
        var target = room.Dummy(5, 3);
        room.In(() =>
        {
            var hammer = Assert.IsType<obj_item_mjollnir>(Waiting.NoSleep(Dm.@new<datum_spellbook_entry_item_mjolnir>().buy_spell(buyer, null, FALSE)));
            Waiting.NoSleep(hammer.afterattack(target, buyer));
            Assert.False(Dm.truthy(target.IsStun()));
            Waiting.NoSleep(hammer.attack_self(buyer));
            room.AssertNoRuntimes();
            Assert.True(HAS_TRAIT(hammer, TRAIT_WIELDED));
            Waiting.Detach(hammer.afterattack(target, buyer));
            Assert.True(Dm.truthy(target.IsStun()));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void LockerBoltTrapsAndWeldsItsVictim()
    {
        var room = new AudioRoom(9, 7);
        var target = room.Dummy(4, 3);
        room.In(() =>
        {
            var tile = get_turf(target);
            var bolt = Dm.@new<obj_projectile_magic_locker>(tile);
            room.AssertNoRuntimes();
            Assert.True(Dm.eq(PROJECTILE_PIERCE_PHASE, Waiting.NoSleep(bolt.prehit_pierce(target))));
            Assert.Same(bolt, target.loc);
            Waiting.NoSleep(bolt.on_hit(tile, 0));
            var locker = Assert.IsType<obj_structure_closet_decay>(target.loc);
            Assert.True(Dm.truthy(locker.welded));
            qdel(bolt);
            Assert.Same(tile, get_turf(locker));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void WandBeltReordersPreserveContentsInBandolier()
    {
        var room = new AudioRoom(7, 7);
        var buyer = room.Dummy(3, 3);
        room.In(() =>
        {
            Waiting.NoSleep(buyer.equip_to_slot_if_possible(Dm.@new<obj_item_clothing_under_color_grey>(buyer.loc), ITEM_SLOT_ICLOTHING));
            var entry = Dm.@new<datum_spellbook_entry_item_wands>();
            var first = (obj_item)Waiting.NoSleep(entry.buy_spell(buyer, null, FALSE));
            Assert.Same(first, buyer.belt);
            Waiting.NoSleep(entry.buy_spell(buyer, null, FALSE));
            var bandolier = Dm.locate_type(typeof(obj_item_storage_belt_wand_bandolier), buyer.contents) as obj_item
                ?? Dm.locate_type(typeof(obj_item_storage_belt_wand_bandolier), buyer.loc.contents) as obj_item;
            Assert.NotNull(bandolier);
            Assert.Equal(7, Dm.each<obj_item_gun_magic_wand>(bandolier.contents).Count());
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void NecromanticStoneDeclinesABodyWithoutASoul()
    {
        var room = new AudioRoom(9, 7);
        var buyer = room.Dummy(3, 3);
        var body = room.Dummy(4, 3);
        room.In(() =>
        {
            var stone = (obj_item_necromantic_stone)Waiting.NoSleep(Dm.@new<datum_spellbook_entry_item_necrostone>().buy_spell(buyer, null, FALSE));
            Waiting.NoSleep(body.death());
            Waiting.NoSleep(stone.attack__proc(body, buyer));
            Assert.True(Dm.eq(body.stat, DEAD));
            Assert.Equal(0, stone.spooky_scaries.len);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void LaughterDemonReleasesAPartyGuestOnDeath()
    {
        var room = new AudioRoom(9, 7);
        var guest = room.Dummy(3, 3);
        room.In(() =>
        {
            var tile = get_turf(guest);
            var demon = Dm.@new<mob_living_basic_demon_slaughter_laughter>(tile);
            room.AssertNoRuntimes();
            var spell = Assert.IsType<datum_action_cooldown_spell_jaunt_bloodcrawl_slaughter_demon_funny>(
                Dm.locate_type(typeof(datum_action_cooldown_spell_jaunt_bloodcrawl_slaughter_demon_funny), demon.actions));
            Waiting.NoSleep(guest.death());
            Waiting.NoSleep(guest.forceMove(demon));
            spell.on_victim_consumed(guest, demon);
            Assert.True(Dm.@in(guest, spell.consumed_mobs));
            Waiting.NoSleep(demon.death());
            Assert.Same(tile, guest.loc);
            Assert.False(Dm.eq(guest.stat, DEAD));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void BoltOfHealingRevivesTheVictim()
    {
        var room = new AudioRoom(7, 7);
        var victim = room.Dummy(4, 4);
        room.In(() =>
        {
            Waiting.NoSleep(victim.death());
            Assert.True(Dm.eq(victim.stat, DEAD));
            var bolt = Dm.@new<obj_projectile_magic_resurrection>(victim.loc);
            Waiting.NoSleep(bolt.on_hit(victim, 0));
            Assert.False(Dm.eq(victim.stat, DEAD));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void ChangeBoltCarriesItsStaffPresetAndReplacesTheBody()
    {
        var room = new AudioRoom(7, 7);
        var victim = room.Dummy(4, 4);
        room.In(() =>
        {
            var tile = get_turf(victim);
            var staff = Dm.@new<obj_item_gun_magic_staff_change>(tile);
            staff.preset_wabbajack_type = WABBAJACK_MONKEY;
            room.AssertNoRuntimes();
            var casing = Assert.IsType<obj_item_ammo_casing_magic_change>(staff.chambered);
            var bolt = Assert.IsType<obj_projectile_magic_change>(casing.loaded_projectile);
            Waiting.NoSleep(casing.ready_proj(victim, victim, fired_from: staff));
            Assert.True(Dm.eq(WABBAJACK_MONKEY, bolt.set_wabbajack_effect));
            Waiting.NoSleep(bolt.on_hit(victim, 0));
            Assert.True(QDELETED(victim));
            Assert.NotNull(Dm.locate_type(typeof(mob_living_carbon_human_species_monkey), tile.contents));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void DoorBoltOpensAnAirlock()
    {
        var room = new AudioRoom(7, 7);
        room.In(() =>
        {
            var tile = locate(4, 4, 1);
            var airlock = Dm.@new<obj_machinery_door_airlock>(tile);
            var bolt = Dm.@new<obj_projectile_magic_door>(tile);
            airlock.@lock();
            Assert.True(Dm.truthy(airlock.locked));
            Waiting.Detach(bolt.on_hit(airlock, 0));
            Assert.False(Dm.truthy(airlock.locked));
        });
        room.Step(20);
        room.AssertNoRuntimes();
    }

    [Fact]
    public void FrogStatueReleasesItsLinkedFrog()
    {
        var room = new AudioRoom(7, 7);
        var user = room.Dummy(3, 3);
        room.In(() =>
        {
            var statue = Dm.@new<obj_item_frog_statue>(user);
            var frog = Dm.@new<mob_living_basic_leaper>(statue);
            statue.set_new_frog(frog);
            ADD_TRAIT(frog, TRAIT_AI_PAUSED, MAGIC_TRAIT);
            Waiting.NoSleep(statue.attack_self(user));
            room.AssertNoRuntimes();
            Assert.IsAssignableFrom<turf>(frog.loc);
            Assert.False(HAS_TRAIT(frog, TRAIT_AI_PAUSED));
            Waiting.NoSleep(statue.attack_self(user));
            room.AssertNoRuntimes();
            Assert.IsAssignableFrom<turf>(frog.loc);
        });
        room.AssertNoRuntimes();
    }

    [Theory]
    [InlineData(typeof(datum_spellbook_entry_item_wands), 7)]
    [InlineData(typeof(datum_spellbook_entry_item_wands_discount), 6)]
    public void WandAssortmentDeliversUsableWands(Type entryType, int count)
    {
        var room = new AudioRoom(7, 7);
        var user = room.Dummy(3, 3);
        room.In(() =>
        {
            var row = (datum_spellbook_entry_item)Dm.@new(entryType);
            var belt = Assert.IsAssignableFrom<obj_item_storage_belt_wands>(Waiting.NoSleep(row.buy_spell(user, null, FALSE)));
            var wands = Dm.each<obj_item_gun_magic_wand>(belt.contents).ToArray();
            Assert.Equal(count, wands.Length);
            Assert.All(wands, wand => Assert.True(HAS_TRAIT(wand, TRAIT_CONTRABAND)));
            if (entryType != typeof(datum_spellbook_entry_item_wands))
                return;
            var wand = Assert.Single(wands.OfType<obj_item_gun_magic_wand_door>());
            var charges = wand.charges;
            Waiting.NoSleep(wand.try_fire_gun(user, user));
            Assert.Equal(charges - 1, wand.charges);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void WieldGateAndDamageUseThePurchasedHammer()
    {
        var room = new AudioRoom(13, 9);
        var buyer = room.Dummy(4, 4);
        var target = room.Dummy(5, 4);
        room.In(() =>
        {
            var entry = Dm.@new<datum_spellbook_entry_item_singularity_hammer>();
            var hammer = Assert.IsType<obj_item_singularityhammer>(Waiting.NoSleep(entry.buy_spell(buyer, null, FALSE)));
            Waiting.NoSleep(hammer.afterattack(target, buyer));
            Assert.True(Dm.truthy(hammer.charged));
            Waiting.NoSleep(hammer.attack_self(buyer));
            room.AssertNoRuntimes();
            Assert.True(HAS_TRAIT(hammer, TRAIT_WIELDED));
            Waiting.NoSleep(hammer.afterattack(target, buyer));
            Assert.False(Dm.truthy(hammer.charged));
            Assert.True(Dm.num(target.get_brute_loss()) >= 20);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void ShrinkComponentRestoresDensityAndResistance()
    {
        var room = new AudioRoom(9, 9);
        var victim = room.Dummy(4, 4);
        room.In(() =>
        {
            var baseResistance = victim.damage_resistance;
            var ray = Dm.@new<obj_projectile_magic_shrink>(victim.loc);
            Waiting.NoSleep(ray.on_hit(victim, 0));
            Assert.True(HAS_TRAIT(victim, TRAIT_UNDENSE));
            Assert.Equal(baseResistance - 100, victim.damage_resistance);
            var component = Assert.IsType<datum_component_shrink>(victim.GetComponent(typeof(datum_component_shrink)));
            qdel(component);
            Assert.False(HAS_TRAIT(victim, TRAIT_UNDENSE));
            Assert.Equal(baseResistance, victim.damage_resistance);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void WizardBladeOnlyWieldsForTheGifted()
    {
        var room = new AudioRoom(7, 7);
        var user = room.Dummy(3, 3);
        room.In(() =>
        {
            var blade = Assert.IsType<obj_item_highfrequencyblade_wizard>(Waiting.NoSleep(
                Dm.@new<datum_spellbook_entry_item_highfrequencyblade>().buy_spell(user, null, FALSE)));
            Waiting.NoSleep(blade.attack_self(user));
            Assert.False(HAS_TRAIT(blade, TRAIT_WIELDED));
            ADD_TRAIT(user, TRAIT_MAGICALLY_GIFTED, "test");
            Waiting.NoSleep(blade.attack_self(user));
            Assert.True(HAS_TRAIT(blade, TRAIT_WIELDED));
            Assert.True(Dm.truthy(Waiting.NoSleep(blade.hit_reaction(user, attack_type: PROJECTILE_ATTACK))));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void RuneVendorConsumesItsChargeAfterTheChannel()
    {
        var room = new AudioRoom(9, 9);
        var user = room.Dummy(3, 3);
        var scepter = room.In(() => (obj_item_runic_vendor_scepter)Waiting.NoSleep(
            Dm.@new<datum_spellbook_entry_item_vendormancer>().buy_spell(user, null, FALSE)));
        var tile = room.In(() => locate(6, 6, 1));
        room.In(() => Waiting.Detach(scepter.ranged_interact_with_atom(tile, user)));
        room.Step(20);
        room.In(() =>
        {
            Assert.NotNull(Dm.locate_type(typeof(obj_machinery_vending_runic_vendor), tile.contents));
            Assert.Equal(2, scepter.summon_vendor_charges);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void OrbPurchaseMarksContrabandAndVisionFollowsPossession()
    {
        var room = new AudioRoom(7, 7);
        var buyer = room.Dummy(3, 3);
        var next = room.Dummy(4, 3);
        room.In(() =>
        {
            var row = Dm.@new<datum_spellbook_entry_item_scryingorb>();
            var orb = Assert.IsType<obj_item_scrying>(Waiting.NoSleep(row.buy_spell(buyer, null, FALSE)));
            Assert.Same(buyer, orb.loc);
            Assert.True(HAS_TRAIT(orb, TRAIT_CONTRABAND));
            orb.process();
            Assert.True(HAS_TRAIT(buyer, TRAIT_XRAY_VISION));
            Waiting.NoSleep(orb.forceMove(next));
            orb.process();
            Assert.False(HAS_TRAIT(buyer, TRAIT_XRAY_VISION));
            Assert.True(HAS_TRAIT(next, TRAIT_SIXTHSENSE));
            Waiting.NoSleep(orb.forceMove(next.loc));
            orb.process();
            Assert.False(HAS_TRAIT(next, TRAIT_SIXTHSENSE));
        });
        room.AssertNoRuntimes();
    }

    [Theory]
    [InlineData(typeof(datum_spellbook_entry_item_contract))]
    [InlineData(typeof(datum_spellbook_entry_item_bloodbottle))]
    [InlineData(typeof(datum_spellbook_entry_item_hugbottle))]
    public void FeedingUnusedSpawnerToBookReturnsItsOwnCost(Type entryType)
    {
        var room = new AudioRoom(7, 7);
        var buyer = room.Dummy(3, 3);
        room.In(() =>
        {
            var book = Dm.@new<obj_item_spellbook>(buyer.loc);
            var entry = Dm.locate_type(entryType, book.entries) as datum_spellbook_entry_item;
            if (entry == null)
            {
                entry = (datum_spellbook_entry_item)Dm.@new(entryType);
                book.entries.Add(entry);
            }
            entry.times = 1;
            var tool = (obj_item)Waiting.NoSleep(entry.buy_spell(buyer, book, FALSE));
            var before = book.uses;
            book.refunds_allowed = FALSE;
            Assert.True(Dm.eq(ITEM_INTERACT_BLOCKING, Waiting.NoSleep(book.item_interaction(buyer, tool))));
            Assert.Equal(before, book.uses);
            book.refunds_allowed = TRUE;
            Assert.True(Dm.eq(ITEM_INTERACT_SUCCESS, Waiting.NoSleep(book.item_interaction(buyer, tool))));
            Assert.Equal(before + entry.cost, book.uses);
            Assert.Equal(0, entry.times);
            Assert.True(QDELETED(tool));
        });
        room.AssertNoRuntimes();
    }
}

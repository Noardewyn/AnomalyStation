using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Defines;
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;

namespace Anomaly.Core.Tests.Tg;

public class GrandRitualTests
{
    [Fact]
    public void MovingDuringInvocationPreservesCompletedStagesAndAllowsRetry()
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        DmTask invocation;
        obj_effect_grand_rune rune;
        using (fixture.World.Enter())
        {
            var floor = Builtins.locate(1, 1, 1);
            var caster = Dm.@new<mob_living>(floor);
            caster.cached_multiplicative_actions_slowdown = 1;
            rune = Dm.@new<obj_effect_grand_rune>(floor);
            rune.times_invoked = 1;
            rune.invoke_time = 5;
            invocation = rune.invoke_rune(caster);
            Assert.False(invocation.IsCompleted);
            caster._SendSignal(COMSIG_MOVABLE_MOVED, Dm.list(caster, Builtins.locate(2, 1, 1), Dm.EAST, Dm.FALSE, null, Dm.TRUE));
        }
        fixture.World.Step();
        Waiting.NoSleep(invocation);
        Assert.Equal(1, rune.times_invoked);
        Assert.Equal(0, rune.is_in_use);
    }

    [Fact]
    public void ReportLedgerAggregatesRepeatedEntriesAndSeparatesWizards()
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        using var world = fixture.World.Enter();
        var entry = new datum_spellbook_entry_fireball();
        entry.log_purchase("first");
        entry.log_purchase("first");
        entry.log_purchase("second");
        var first = (DmList)GLOB.wizard_spellbook_purchases_by_key["first"];
        var second = (DmList)GLOB.wizard_spellbook_purchases_by_key["second"];
        Assert.Equal(1, first.len);
        Assert.Equal(2f, Dm.num(((DmList)first[1])[LOG_SPELL_AMOUNT]));
        Assert.Equal(1f, Dm.num(((DmList)second[1])[LOG_SPELL_AMOUNT]));
        var role = new datum_antagonist_wizard
        {
            owner = new datum_mind { key = "first", name = "Fixture wizard", assigned_role = new datum_job_unassigned() },
            ritual = new datum_action_cooldown_grand_ritual { times_completed = 7 },
            objectives = Dm.list(new datum_objective_custom { completed = Dm.TRUE, explanation_text = "Fixture victory" }),
        };
        var report = Assert.IsType<string>(role.roundend_report());
        Assert.Contains("Grand Rituals completed:</B> 7", report);
        Assert.Contains("Fixture victory", report);
        Assert.Contains("2x Fireball", report);
    }
    [Fact]
    public void DrainedKnowledgeUnlocksBladesOnlyAboveTheThreshold()
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        using var world = fixture.World.Enter();
        var caster = Dm.@new<mob_living>(Builtins.locate(1, 1, 1));
        var mind = new datum_mind();
        mind.set_current(caster);
        var role = new datum_antagonist_heretic { owner = mind, points_to_aura = 2, knowledge_points = 0, knowledge_gained = 0 };
        Waiting.NoSleep(role.adjust_knowledge_points(2, Dm.FALSE));
        Assert.False(Dm.truthy(role.unlimited_blades));
        Waiting.NoSleep(role.adjust_knowledge_points(1, Dm.FALSE));
        Assert.True(Dm.truthy(role.unlimited_blades));
        Assert.Equal(3f, role.knowledge_gained);
    }

    [Fact]
    public void DrainingARuneTearCreatesTheVisibleTearOnTheSameTile()
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        using var world = fixture.World.Enter();
        var tile = Builtins.locate(1, 1, 1);
        Assert.Contains("strings/" + HERETIC_INFLUENCE_FILE, TgStrings.Files);
        Assert.Equal(1, TgStrings.Mount(DmWorldState.Of(fixture.World).Files, Tools.TgClone.Root, ["strings/" + HERETIC_INFLUENCE_FILE]));
        var tear = Dm.@new<obj_effect_heretic_influence>(tile);
        Assert.True(Dm.@in(tear, GLOB.reality_smash_track.smashes));
        tear.after_drain();
        Assert.Equal(1, GLOB.reality_smash_track.num_drained);
        Assert.NotNull(Dm.locate_type(typeof(obj_effect_visible_heretic_influence), tile.contents));
    }
    [Theory]
    [InlineData(5, 50, 0, typeof(obj_effect_grand_rune))]
    [InlineData(6, 49, 0, typeof(obj_effect_grand_rune_finale))]
    [InlineData(6, 50, 0, typeof(obj_effect_grand_rune_finale_cheesy))]
    [InlineData(6, 50, 1, typeof(obj_effect_grand_rune))]
    [InlineData(7, 0, 1, typeof(obj_effect_grand_rune))]
    public void SelectsRuneFromPriorDraws(int completed, int cheese, int drewFinale, Type expected)
    {
        using var world = new World().Enter();
        var action = new datum_action_cooldown_grand_ritual
        {
            times_completed = completed, total_cheese_sacrificed = cheese, drew_finale = drewFinale,
        };
        Assert.Equal(expected, action.get_appropriate_rune_typepath());
    }

    [Fact]
    public void FinaleUsesSelectedDuration()
    {
        using var world = new World().Enter();
        var rune = new obj_effect_grand_rune_finale { potency = 6 };
        Assert.Equal(190f, rune.get_invoke_time());
        rune.finale_effect = new datum_grand_finale_armageddon();
        Assert.Equal(600f, rune.get_invoke_time());
    }

    [Theory]
    [InlineData(typeof(datum_grand_finale_all_access), 0, 300)]
    [InlineData(typeof(datum_grand_finale_midas), 0, 300)]
    [InlineData(typeof(datum_grand_finale_usurp), 0, 300)]
    [InlineData(typeof(datum_grand_finale_clown), 0, 300)]
    [InlineData(typeof(datum_grand_finale_magic), 0, 300)]
    [InlineData(typeof(datum_grand_finale_immortality), 18000, 300)]
    [InlineData(typeof(datum_grand_finale_cheese), 27000, 300)]
    [InlineData(typeof(datum_grand_finale_armageddon), 54000, 600)]
    public void MinimumRoundAgeIsExclusive(Type variant, int threshold, int duration)
    {
        using var world = new World().Enter();
        var effect = (datum_grand_finale)Activator.CreateInstance(variant)!;
        Assert.False(Dm.truthy(effect.available_after(threshold)));
        Assert.True(Dm.truthy(effect.available_after(threshold + 1)));
        Assert.Equal(duration, effect.ritual_invoke_time);
    }

    [Fact]
    public void CheeseNeverAppearsInOrdinaryRadialChoices()
    {
        using var world = new World().Enter();
        Assert.Null(new datum_grand_finale_cheese().get_radial_choice());
        Assert.Null(new datum_grand_finale().get_radial_choice());
    }

    [Fact]
    public void AcademyAndApprenticeReceiveNoRitual()
    {
        using var world = new World().Enter();
        foreach (var role in new datum_antagonist_wizard[] { new datum_antagonist_wizard_apprentice(), new datum_antagonist_wizard_academy() })
        {
            role.assign_ritual();
            Assert.Null(role.ritual);
        }
    }

    [Fact]
    public void SpuriousCompletionCannotIncreaseProgress()
    {
        using var world = new World().Enter();
        var action = new datum_action_cooldown_grand_ritual { times_completed = 6 };
        action.on_rune_complete(null!, 50);
        action.on_rune_complete(new obj_effect_grand_rune(), 50);
        Assert.Equal(6, action.times_completed);
        Assert.Equal(0, action.total_cheese_sacrificed);
    }

    [Theory]
    [InlineData(typeof(area_station_engineering), true)]
    [InlineData(typeof(area_station_engineering_supermatter), false)]
    [InlineData(typeof(area_station_maintenance), false)]
    [InlineData(typeof(area_station_maintenance_radshelter), true)]
    [InlineData(typeof(area_station_security_prison_safe), false)]
    [InlineData(typeof(area_station_science_ordnance_freezerchamber), false)]
    public void NexusSelectionRespectsInclusionAndExclusion(Type area, bool eligible)
    {
        using var world = new World().Enter();
        Assert.Equal(eligible, Dm.truthy(datum_action_cooldown_grand_ritual.is_nexus_area(area)));
    }

    [Fact]
    public void SeventhRuneReplacesObjectivesOnceAndIgnoresReplay()
    {
        using var world = new World().Enter();
        AtomsStandIn.Install();
        GLOB.the_station_areas = Dm.list();
        var role = new datum_antagonist_wizard { owner = new datum_mind(), objectives = Dm.list(new datum_objective_escape()) };
        role.assign_ritual();
        var action = role.ritual;
        var rune = Dm.@new<obj_effect_grand_rune>();
        action.times_completed = 6;
        action.rune = (datum_weakref)WEAKREF(rune);
        action.RegisterSignal(rune, COMSIG_GRAND_RUNE_COMPLETE, nameof(action.on_rune_complete));

        rune.SEND_SIGNAL(COMSIG_GRAND_RUNE_COMPLETE, Dm.list(rune, 0));
        var victory = Assert.IsType<datum_objective_custom>(role.objectives[1]);
        Assert.Same(role.owner, victory.owner);
        Assert.True(Dm.truthy(victory.completed));
        Assert.Equal(7, action.times_completed);
        Assert.Null(action.rune);

        rune.SEND_SIGNAL(COMSIG_GRAND_RUNE_COMPLETE, Dm.list(rune, 3));
        action.on_rune_complete(rune, 3);
        Assert.Same(victory, role.objectives[1]);
        Assert.Equal(7, action.times_completed);
        Assert.Equal(0, action.total_cheese_sacrificed);
    }

    [Fact]
    public void UsedAndBusyRunesCannotAdvanceAgain()
    {
        using var world = new World().Enter();
        var user = new mob_living_carbon_human();
        var rune = new obj_effect_grand_rune { is_in_use = 1, times_invoked = 1 };
        Waiting.NoSleep(rune.invoke_rune(user));
        Assert.Equal(1, rune.times_invoked);
        rune.is_in_use = 0;
        rune.times_invoked = 3;
        Waiting.NoSleep(rune.invoke_rune(user));
        Assert.Equal(3, rune.times_invoked);
    }

    [Fact]
    public void ImmortalityIgnoresLivingOrPermanentlyMortalTargets()
    {
        using var world = new World().Enter();
        var effect = new datum_grand_finale_immortality();
        var target = new mob_living_carbon_human();
        Waiting.NoSleep(effect.something_died(null!, target, 0));
        target.stat = DEAD;
        ADD_TRAIT(target, TRAIT_PERMANENTLY_MORTAL, "fixture");
        Waiting.NoSleep(effect.something_died(null!, target, 0));
        Assert.Equal(DEAD, target.stat);
    }

    [Theory]
    [InlineData(0, false, true)]
    [InlineData(3, false, true)]
    [InlineData(4, true, true)]
    [InlineData(7, true, true)]
    [InlineData(8, false, false)]
    public void RegisteredWizardEventsRespectPotencyAndEventGuards(int potency, bool robesEligible, bool improvedEligible)
    {
        using var world = new World().Enter();
        SSticker = new datum_controller_subsystem_ticker();
        var robes = new datum_round_event_control_wizard_robelesscasting { earliest_start = -1 };
        var improved = new datum_round_event_control_wizard_improvedcasting { earliest_start = -1 };
        var exhausted = new datum_round_event_control_wizard_ghost { earliest_start = -1, max_occurrences = 0 };
        SSevents = new datum_controller_subsystem_events { control = Dm.list(robes, improved, exhausted) };
        var rune = new obj_effect_grand_rune { potency = potency };
        var options = rune.eligible_events(100);
        Assert.Equal(robesEligible, Dm.@in(robes, options));
        Assert.Equal(improvedEligible, Dm.@in(improved, options));
        Assert.False(Dm.@in(exhausted, options));
        Assert.Equal(0, SSevents.wizardmode);
    }

    [Fact]
    public void EvolutionUsesTheSpellbookDistributionControllerWithTwentyPercentSurvivalists()
    {
        using var world = new World().Enter();
        SSchat = new datum_controller_subsystem_chat();
        SSdcs = new datum_controller_subsystem_processing_dcs();
        GLOB.admins = Dm.list();
        GLOB.manifest = new datum_manifest { locked = Dm.list() };
        logger = Dm.@new<datum_log_holder>();
        var caster = new mob_living { real_name = "Fixture wizard" };
        Waiting.NoSleep(new datum_grand_finale_magic().trigger(caster));
        Assert.Equal(20, GLOB.summon_magic.survivor_probability);
        Assert.Equal(1, GLOB.summon_magic.num_to_give_to_latejoiners);
        Assert.Null(GLOB.summon_guns);
    }

    [Fact]
    public void WabbajackExtendsTheChaosProjectilePool()
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        using var world = fixture.World.Enter();
        Assert.False(InertSeam.IsInertType(typeof(obj_item_gun_magic_staff_chaos_true_wabbajack)));
        var staff = Dm.@new<obj_item_gun_magic_staff_chaos_true_wabbajack>(Builtins.locate(1, 1, 1));
        Assert.True(Dm.@in(typeof(obj_projectile_meteor), staff.allowed_projectile_types));
        Assert.True(Dm.@in(typeof(obj_projectile_magic_fireball), staff.allowed_projectile_types));
        Assert.True(Dm.truthy(staff.allow_intruder_use));
    }

    [Theory]
    [InlineData(typeof(obj_item_clothing_under_rank_civilian_clown_magic))]
    [InlineData(typeof(obj_item_clothing_under_plasmaman_clown_magic))]
    public void EachClownUniformGrantsItsEnchantedPockets(Type uniform)
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        using var world = fixture.World.Enter();
        var suit = (obj_item)Dm.@new(uniform, Builtins.locate(1, 1, 1));
        Assert.NotNull(Dm.locate_type(typeof(datum_action_cooldown_spell_conjure_item_clown_pockets_enchantment), suit.actions));
    }

    [Fact]
    public void RemovingTheCheeseBlessingRestoresPhysiologyAndMovement()
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        using var world = fixture.World.Enter();
        var caster = Dm.@new<mob_living>(Builtins.locate(1, 1, 1));
        var blessing = new datum_status_effect_blessing_of_insanity { owner = caster };
        Waiting.NoSleep(blessing.on_apply());
        Assert.True(HAS_TRAIT(caster, TRAIT_FREE_HYPERSPACE_MOVEMENT));
        Assert.Equal(0.5f, Dm.num(caster.physiology[BRUTE]));
        Waiting.NoSleep(blessing.on_remove());
        Assert.False(HAS_TRAIT(caster, TRAIT_FREE_HYPERSPACE_MOVEMENT));
        Assert.Null(caster.physiology?[BRUTE]);
    }
    private sealed class EventProbe : datum_round_event_control
    {
        public object Cause;
        public override object can_spawn_event(object players_amt = null, float? allow_magic = null) => allow_magic;
        public override DmTask<object> run_event(float? random = null, object announce_chance_override = null, float? admin_forced = null, object event_cause = null)
        {
            Cause = event_cause;
            return DmTask<object>.FromResult(null);
        }
    }

    [Fact]
    public void ContinuationRunsAnEligibleOrdinaryRuneEvent()
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        using var world = fixture.World.Enter();
        var control = new EventProbe { min_wizard_trigger_potency = 0, max_wizard_trigger_potency = 7 };
        SSevents = new datum_controller_subsystem_events { control = Dm.list(control) };
        var rune = new obj_effect_grand_rune_finale { chosen_effect = 1, potency = 6 };
        Waiting.NoSleep(rune.summon_round_event(new mob_living()));
        Assert.Equal("a Grand Ritual Rune", control.Cause);
    }

    [Fact]
    public void ClosingAnExistingRadialLeavesTheFinaleUnchosen()
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        using var world = fixture.World.Enter();
        SSticker = new datum_controller_subsystem_ticker();
        var user = Dm.@new<mob_living>(Builtins.locate(1, 1, 1));
        var menu = new datum_radial_menu();
        GLOB.radial_menus[Dm.text("defmenu_[]_[]", REF(user), REF(user))] = menu;
        var rune = new obj_effect_grand_rune_finale();
        Waiting.NoSleep(rune.select_finale(user));
        Assert.True(Dm.truthy(menu.finished));
        Assert.False(Dm.truthy(rune.chosen_effect));
        Assert.Null(rune.finale_effect);
    }

    private sealed class CorpseProbe : mob_living
    {
        public float? Flags;
        public override DmTask<object> revive(float? full_heal_flags = null, float? excess_healing = null, float? force_grab_ghost = null)
        {
            Flags = full_heal_flags;
            return DmTask<object>.FromResult(Dm.TRUE);
        }
    }

    private sealed class SpectreProbe : obj_effect_spectre_of_resurrection
    {
        public void Hold(mob_living body) => stored_corpse = body;
    }

    [Fact]
    public void LosingTheMindStillRevivesTheStoredBodyWithFullHealing()
    {
        using var world = new World().Enter();
        var spectre = new SpectreProbe { dead_mind = new datum_mind() };
        var body = new CorpseProbe();
        spectre.Hold(body);
        spectre.on_mind_lost(spectre.dead_mind);
        Waiting.NoSleep(spectre.revive());
        Assert.Null(spectre.dead_mind);
        Assert.Equal(HEAL_ALL, body.Flags);
    }
    private sealed class DoorProbe : obj_machinery_door
    {
        public bool Unlocked;
        public bool Opened;
        public override void unlock() => Unlocked = true;
        public override DmTask<object> open(float? forced = null, mob_living opener = null)
        {
            Opened = true;
            return DmTask<object>.FromResult(Dm.TRUE);
        }
    }

    [Fact]
    public void ConnectionClearsBothAccessListsAndOpensTheDoor()
    {
        using var world = new World().Enter();
        var door = new DoorProbe { req_access = Dm.list(1), req_one_access = Dm.list(3) };
        new datum_grand_finale_all_access().unlock_door(door);
        Assert.True(door.Unlocked);
        Assert.True(door.Opened);
        Assert.Equal(0, door.req_access.len);
        Assert.Equal(0, door.req_one_access.len);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 3)]
    public void AnnihilationExcludesMeteorsOnPlanetaryMaps(bool planetary, int count)
    {
        using var world = new World().Enter();
        var choices = new datum_grand_finale_armageddon().doom_options(planetary ? Dm.TRUE : Dm.FALSE);
        Assert.Equal(count, choices.len);
        Assert.True(Dm.@in("singularity", choices));
        Assert.True(Dm.@in("tesla", choices));
        Assert.Equal(!planetary, Dm.@in("meteors", choices));
    }

    [Theory]
    [InlineData("singularity", 300)]
    [InlineData("tesla", 200)]
    public void AnnihilationSpawnsTheChosenHazardWithPinnedEnergy(string choice, int energy)
    {
        using var world = new World().Enter();
        var tile = new turf_open_floor_iron();
        Waiting.NoSleep(new datum_grand_finale_armageddon().unleash_doom(choice, tile));
        var actual = choice == "singularity"
            ? Dm.each<obj_singularity>(tile.contents).Single().energy
            : Dm.each<obj_energy_ball>(tile.contents).Single().energy;
        Assert.Equal((float)energy, Dm.num(actual));
    }
    private sealed class ThemeProbe : datum_dimension_theme
    {
        public DmList Received;
        public override DmTask apply_theme_to_list_of_turfs(DmList all_turfs = null)
        {
            Received = all_turfs;
            return DmTask.CompletedTask;
        }
    }

    [Fact]
    public void TransformationAppliesChosenThemeToTheScheduledRing()
    {
        using var world = new World().Enter();
        var theme = new ThemeProbe();
        var finale = new datum_grand_finale_midas { chosen_theme = theme };
        var ring = Dm.list(new turf_open_floor_iron(), new turf_open_floor_iron());
        Waiting.NoSleep(finale.transform_area(ring));
        Assert.Same(ring, theme.Received);
    }

    private sealed class CrewmateProbe : mob_living_carbon_human
    {
        public float Knockout;
        public override DmTask<object> Unconscious(object amount = null, float? ignore_canstun = null)
        {
            Knockout = Dm.num(amount);
            return DmTask<object>.FromResult(null);
        }
    }

    [Fact]
    public void JubilationKnocksOutEvenMindlessBystandersWithoutDressingThem()
    {
        using var world = new World().Enter();
        var bystander = new CrewmateProbe();
        GLOB.human_list = Dm.list(bystander);
        Waiting.NoSleep(new datum_grand_finale_clown().trigger(new mob_living()));
        Assert.Equal(3 * SECONDS, bystander.Knockout);
        Assert.Null(bystander.get_item_by_slot(ITEM_SLOT_MASK));
    }

    private sealed class CaptainProbe : mob_living_carbon_human
    {
        public object Outfit;
        public override object get_item_by_slot(object slot_id = null) => null;
        public override DmTask<object> equipOutfit(object outfit = null, float? visuals_only = null)
        {
            Outfit = outfit;
            return DmTask<object>.FromResult(null);
        }
    }

    [Fact]
    public void UsurpationEquipsTheWizardCaptainOutfit()
    {
        using var world = new World().Enter();
        var candidate = new CaptainProbe();
        Waiting.NoSleep(new datum_grand_finale_usurp().dress_candidate(candidate));
        Assert.Equal(typeof(datum_outfit_job_wizard_captain), candidate.Outfit);
    }

    private sealed class HallucinatingCrewProbe : mob_living_carbon_human
    {
        public Type Cured;
        public object Resilience;
        public override object has_trauma_type(object brain_trauma_type = null, object resilience = null) => Dm.TRUE;
        public override object has_quirk(object quirktype = null) => Dm.FALSE;
        public override object cure_trauma_type(Type brain_trauma_type = null, object resilience = null)
        {
            Cured = brain_trauma_type;
            Resilience = resilience;
            return Dm.TRUE;
        }
    }

    [Fact]
    public void CheeseAbsolvesCrewAlreadySufferingHallucinations()
    {
        using var world = new World().Enter();
        SSchat = new datum_controller_subsystem_chat();
        var recipient = new HallucinatingCrewProbe { mind = new datum_mind() };
        Waiting.NoSleep(new datum_grand_finale_cheese().afflict_crewmate(recipient, new mob_living()));
        Assert.Equal(typeof(datum_brain_trauma_mild_hallucinations), recipient.Cured);
        Assert.Equal(TRAUMA_RESILIENCE_ABSOLUTE, Dm.num(recipient.Resilience));
        Assert.Null(recipient.mind.has_antag_datum(typeof(datum_antagonist_wizard_prank_vendetta)));
    }
}

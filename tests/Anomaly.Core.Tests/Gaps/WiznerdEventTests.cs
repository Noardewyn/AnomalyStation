using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

public class WiznerdEventTests
{
    [Fact]
    public void ImposterAdmissionAndRemovalKeepOnlyTheTeamMinds()
    {
        using var scope = new World(seed: 24).Enter();
        logger = Dm.@new<datum_log_holder>();
        GLOB.antagonist_teams = Dm.list();
        var original = new datum_mind { current = new mob_living_carbon_human() };
        var master = new datum_antagonist_wizard { owner = original };
        master.create_wiz_team();
        var clone = new datum_mind { current = new mob_living_carbon_human() };
        GLOB.current_living_antags = Dm.list(clone.current);
        GLOB.antagonists = Dm.list();
        var imposter = Dm.@new<RosterImposter>();
        imposter.master = original;
        imposter.wiz_team = master.wiz_team;
        imposter.silent = Dm.TRUE;

        Assert.Same(imposter, Waiting.NoSleep(clone.add_antag_datum(imposter)));
        Assert.Equal(new object[] { original, clone }, Dm.each(master.wiz_team.members).ToArray());
        Waiting.NoSleep(imposter.on_removal());
        Assert.Equal(new object[] { original }, Dm.each(master.wiz_team.members).ToArray());
    }

    // Keep the fixture on the team lifecycle, outside spell grants and Wizard equipment setup.
    private sealed class RosterImposter : datum_antagonist_wizard_apprentice_imposter
    {
        public override DmTask on_gain() => DmTask.CompletedTask;
    }
    [Theory]
    [InlineData("dna")]
    [InlineData("location")]
    [InlineData("body")]
    [InlineData("role")]
    [InlineData("ghost")]
    public void ImposterPollRejectsStaleParticipantsBeforeSpawning(string change)
    {
        using var scope = new World(seed: 23).Enter();
        var room = new turf();
        var wizard = new mob_living_carbon_human { loc = room, dna = new datum_dna() };
        var mind = new datum_mind { current = wizard };
        wizard.mind = mind;
        var master = new datum_antagonist_wizard { owner = mind };
        mind.antag_datums = Dm.list(master);
        GLOB.antagonists = Dm.list(master);
        var ghost = new mob_dead_observer { key = "volunteer", client = new client() };
        var poll = new ImposterPoll(() =>
        {
            switch (change)
            {
                case "dna": wizard.dna = null; break;
                case "location": wizard.loc = null; break;
                case "body": mind.current = new mob_living_carbon_human(); break;
                case "role": mind.antag_datums = Dm.list(); break;
                case "ghost": ghost.client = null; break;
            }
            return ghost;
        });
        SSpolling = poll;

        Waiting.NoSleep(new datum_round_event_wizard_imposter().start());

        Assert.Equal(1, poll.Calls);
        Assert.Null(master.wiz_team);
        Assert.DoesNotContain(Dm.each<mob_living_carbon_human>(room.contents), h => h != wizard);
        Assert.Empty(Dm.each<obj_effect_particle_effect_fluid_smoke>(room.contents));
    }

    private sealed class ImposterPoll(Func<mob_dead_observer> respond) : datum_controller_subsystem_polling
    {
        public int Calls { get; private set; }

        public override async DmTask<object> poll_ghost_candidates(object question = null, object role = null,
            object check_jobban = null, float? poll_time = null, object ignore_category = null,
            float? flashwindow = null, object alert_pic = null, object jump_target = null, object role_name_text = null,
            DmList custom_response_messages = null, float? start_signed_up = null, float? amount_to_pick = null,
            object chat_text_border_icon = null, float? announce_chosen = null)
        {
            Calls++;
            return respond();
        }
    }
    [Fact]
    public void SchedulerUsesOneModeAndMagicBypassesOnlyTheModeGuard()
    {
        using var scope = new World(seed: 14).Enter();
        SSevents = new datum_controller_subsystem_events();
        SSticker = new datum_controller_subsystem_ticker();
        var magic = new datum_round_event_control_wizard_improvedcasting { earliest_start = -1 };
        var ordinary = new datum_round_event_control_wisdomcow { earliest_start = -1 };
        Assert.False(Dm.truthy(magic.can_spawn_event(100)));
        Assert.True(Dm.truthy(ordinary.can_spawn_event(100)));
        SSevents.wizardmode = Dm.TRUE;
        Assert.True(Dm.truthy(magic.can_spawn_event(100)));
        Assert.False(Dm.truthy(ordinary.can_spawn_event(100)));
        Assert.True(Dm.truthy(ordinary.can_spawn_event(100, Dm.TRUE)));
        magic.occurrences = magic.max_occurrences;
        Assert.False(Dm.truthy(magic.can_spawn_event(100, Dm.TRUE)));
    }

    [Fact]
    public void RepeatedRitualReschedulesAndClampsAtOneMinute()
    {
        using var scope = new World(seed: 12).Enter();
        SSchat = new datum_controller_subsystem_chat();
        SSevents = new datum_controller_subsystem_events();
        GLOB.admins = Dm.list();
        logger = Dm.@new<datum_log_holder>();
        for (int upper = 5; upper >= 0; upper--)
        {
            summon_events();
            Assert.Equal(Dm.TRUE, SSevents.wizardmode);
            Assert.Equal(MINUTES, SSevents.frequency_lower);
            Assert.Equal(Math.Max(1, upper) * MINUTES, SSevents.frequency_upper);
            Assert.InRange(SSevents.scheduled - Dm.world.time, MINUTES, SSevents.frequency_upper);
        }
    }

    [Fact]
    public void EveryPinnedWizardControlHasACallableEvent()
    {
        using var scope = new World(seed: 7).Enter();
        var controls = typeof(datum_round_event_control_wizard).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(datum_round_event_control_wizard)))
            .Select(t => (datum_round_event_control)Activator.CreateInstance(t))
            .ToArray();
        Assert.Equal(32, controls.Length);
        Assert.All(controls, c =>
        {
            Assert.Equal(Dm.TRUE, c.wizardevent);
            Assert.False(InertSeam.IsInertType(c.GetType()), c.GetType().Name);
            Assert.False(InertSeam.IsInertType(c.typepath), c.typepath.Name);
        });
        Assert.Equal(2, controls.Count(c => c.weight == 0));
    }

    [Fact]
    public void RobelessCastingChangesOnlyTheGarbBit()
    {
        using var scope = new World(seed: 9).Enter();
        SSchat = new datum_controller_subsystem_chat();
        var spell = new datum_action_cooldown_spell { spell_requirements = SPELL_REQUIRES_WIZARD_GARB | SPELL_REQUIRES_HUMAN };
        var caster = new mob_living { actions = Dm.list(spell) };
        GLOB.mob_living_list = Dm.list(caster);
        Waiting.NoSleep(new datum_round_event_wizard_robelesscasting().start());
        Assert.Equal(SPELL_REQUIRES_HUMAN, spell.spell_requirements);
        Assert.False(InertSeam.IsInertType(typeof(datum_round_event_wizard_robelesscasting)));
    }

    [Fact]
    public void PointyAndStickyShareTheSameExclusion()
    {
        using var scope = new World(seed: 11).Enter();
        SSevents = new datum_controller_subsystem_events { wizardmode = Dm.TRUE };
        SSticker = new datum_controller_subsystem_ticker();
        var pointy = new datum_round_event_control_wizard_embedpocalypse { earliest_start = -1 };
        var sticky = new datum_round_event_control_wizard_embedpocalypse_sticky { earliest_start = -1 };
        Assert.True(Dm.truthy(pointy.can_spawn_event(1)));
        Assert.True(Dm.truthy(sticky.can_spawn_event(1)));
        GLOB.global_funny_embedding = new datum_global_funny_embedding_pointy();
        Assert.False(Dm.truthy(pointy.can_spawn_event(1)));
        Assert.False(Dm.truthy(sticky.can_spawn_event(1, Dm.TRUE)));
    }

    [Fact]
    public void GhostEventSetsTheDefaultForFutureObserversAndPossessionGrantsExistingGhostsTheVerbs()
    {
        using var scope = new World(seed: 10).Enter();
        SSchat = new datum_controller_subsystem_chat();
        GLOB.player_list = Dm.list();
        GLOB.observer_default_invisibility = 60;
        Waiting.NoSleep(new datum_round_event_wizard_ghost().start());
        Assert.Equal(0, Dm.num(GLOB.observer_default_invisibility));

        var ghost = new mob_dead_observer();
        GLOB.player_list.Add(ghost);
        Waiting.NoSleep(new datum_round_event_wizard_possession().start());
        Assert.True(Dm.truthy(ghost.fun_verbs));
    }
}

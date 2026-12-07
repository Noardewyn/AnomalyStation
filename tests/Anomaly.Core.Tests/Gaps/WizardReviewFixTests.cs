using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>Behaviour fixed after the independent Wizard review (F11, N11, N12, N19, DV1019).</summary>
public class WizardReviewFixTests
{
    [Fact]
    public void EveryConstructIgnoresElectrocution()
    {
        var room = new AudioRoom(7, 7);
        room.In(() =>
        {
            var proteon = Dm.@new<mob_living_basic_construct_proteon>(locate(3, 3, 1));
            var health = proteon.health;
            Assert.Equal(FALSE, Waiting.NoSleep(proteon.electrocute_act(40, null)));
            Assert.Equal(health, proteon.health);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void LichdomCompletesWhenThePhylacteryHasNoMindToBind()
    {
        var room = new AudioRoom(7, 7);
        var caster = room.Dummy(3, 3);
        var spell = room.In(() =>
        {
            var vessel = Dm.@new<obj_item>(caster.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(caster.put_in_hands(vessel))));
            var lichdom = Dm.@new<datum_action_cooldown_spell_lichdom>(caster);
            Waiting.Detach(lichdom.cast(caster));
            return lichdom;
        });
        room.Step(120);
        room.In(() =>
        {
            Assert.IsType<datum_species_skeleton>(caster.dna.species);
            Assert.True(HAS_TRAIT(caster, TRAIT_NO_SOUL));
            Assert.True(QDELETED(spell));
        });
        // As in /tg/: phylactery.dm stack-traces the missing mind, then _component.dm stack-traces the incompatible component.
        Assert.All(room.Room.RuntimeText, line => Assert.True(line.Contains("no target lich mind") || line.Contains("Incompatible"), line));
    }

    [Fact]
    public void SummonGunsArmsALateJoinerOncePerCast()
    {
        var room = new AudioRoom(9, 7);
        var late = room.Join(4, 3, "Latecomer");
        room.Step(10);
        room.In(() =>
        {
            summon_guns();
            summon_guns();
            Assert.Equal("/proc/give_guns", GLOB.summon_guns.give_proc_path);
            Assert.Equal(2f, GLOB.summon_guns.num_to_give_to_latejoiners);
            GLOB.summon_guns.on_latejoin(null, late, null);
        });
        room.Step(4);
        room.In(() =>
        {
            var guns = Dm.each<obj_item>(late.contents).Concat(Dm.each<obj_item>(late.loc.contents))
                .Count(item => Dm.@in(item.type, GLOB.summoned_guns));
            Assert.Equal(2, guns);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void ContinuationFinaleRuneCompletesAsAPlainRune()
    {
        var room = new AudioRoom(7, 7);
        var wizard = room.Dummy(3, 3);
        var rune = room.In(() =>
        {
            var mind = new datum_mind();
            mind.set_current(wizard);
            wizard.mind = mind;
            mind.antag_datums = Dm.list(new datum_antagonist_wizard());
            var finale = Dm.@new<obj_effect_grand_rune_finale>(locate(3, 4, 1));
            finale.potency = 0;
            finale.chosen_effect = TRUE;
            finale.finale_effect = null;
            finale.times_invoked = 2;
            finale.invoke_time = 5;
            Waiting.Detach(finale.interact(wizard));
            return finale;
        });
        room.Step(40);
        room.In(() =>
        {
            Assert.Equal(3, rune.times_invoked);
            Assert.True(QDELETED(rune));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void SeparatistFluffDrawsFromAllNineOfTgsObjectives()
    {
        var room = new AudioRoom(5, 5);
        var texts = room.In(() => Enumerable.Range(0, 400)
            .Select(_ => Dm.@new<datum_objective_separatist_fluff>(null, "Cargonia").explanation_text)
            .ToHashSet());
        Assert.Equal(9, texts.Count);
        Assert.Contains("Cargonia must be absolutely blinged out.", texts);
        room.AssertNoRuntimes();
    }
}

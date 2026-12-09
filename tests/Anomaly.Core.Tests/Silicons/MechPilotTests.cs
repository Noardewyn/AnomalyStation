using System.Text.RegularExpressions;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Silicons;

/// <summary>
/// tg's exosuit pilots that are not a body (mecha_ai_interaction.dm, mecha_mob_interaction.dm:63-110, mecha_wreckage.dm): an intelliCard
/// uploads an AI into a Ripley MK-II (the MK-I is not AI_COMPATIBLE), the AI drives it, and the card takes it back out through the open maintenance panel; a malfunctioning
/// AI with mech domination takes an occupied exosuit its cameras see, throws its pilot out and goes back to the core it left; an MMI
/// pilots an exosuit and drives it; a wreck holds its AI behind the recovery beacon until a card recovers it.
/// </summary>
public class MechPilotTests
{
    private const int Second = 20;

    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(12, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 5, "Bob");
        r.In(() =>
        {
            // the toy room has no APC: free power; the AI job is allowed as tg's shipped config does (AiTests)
            (get_area(locate(5, 5, 1)) as area).requires_power = FALSE;
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_allow_ai), TRUE));
            SSjob.setup_occupations();
        });
        r.Step(Second);
        return (r, feed, bob);
    }

    private static mob_living_silicon_ai Aiize(AudioRoom r, mob_living_carbon_human who)
    {
        r.In(() => Waiting.Detach(who.AIize(who.client, FALSE)));
        r.Step(Second);
        return r.In(() => Dm.each<mob_living_silicon_ai>(GLOB.ai_list).Single());
    }

    [Fact]
    public void AnAiCardedIntoARipleyDrivesItAndIsCardedBackOut()
    {
        var (r, feed, bob) = Room(16701);
        var card = r.In(() => Dm.@new<obj_item_aicard>(locate(4, 5, 1)));
        var mech = r.In(() => Dm.@new<obj_vehicle_sealed_mecha_ripley_mk2>(locate(5, 4, 1)));
        mob_living_carbon_human carol = r.Join(4, 4, "Carol");
        var ai = Aiize(r, bob);
        r.In(() => Waiting.NoSleep(carol.put_in_hands(card)));
        r.Command(() => Waiting.Detach(card.interact_with_atom(ai, carol)));
        r.Step(Second);
        Assert.Same(card, r.In(() => ai.loc));

        // the card uploads the AI into the exosuit (AI_TRANS_FROM_CARD)
        r.Command(() => Waiting.Detach(card.interact_with_atom(mech, carol)));
        r.Step(Second);
        Assert.True(r.In(() => ai.loc == mech), string.Join(" | ", feed.Chat.TakeLast(4).Select(c => c.Html)) + " || " + string.Join("\n", r.Room.RuntimeText));
        r.In(() =>
        {
            Assert.Same(mech, ai.loc);
            Assert.Null(card.AI);
            Assert.True(Dm.@in(ai, mech.occupants), "the AI is an occupant");
            Assert.True(Dm.truthy(Dm.bitand(mech.mecha_flags, SILICON_PILOT)), "the exosuit has a silicon pilot");
            Assert.Same(mech, ai.remote_control);
            Assert.Same(mech, ai.controlled_equipment);
            Assert.Same(mech, ai.eyeobj.loc); // the eye rides inside
            Assert.True(Dm.truthy(ai.radio_enabled));
            Assert.False(Dm.truthy(ai.control_disabled));
        });
        Assert.True(feed.Any("installed and executed successfully"), "the card says the upload worked");
        Assert.True(feed.Any("You have been uploaded to the exosuits onboard computer."), "the AI is told");

        // the AI's movement keys drive the exosuit (client/Move: remote_control.relaymove)
        int startX = r.In(() => (int)mech.x);
        for (int i = 0; i < 3; i++)
        {
            r.Command(() => Waiting.Detach(ai.client.Move(get_step(mech, EAST), EAST)));
            r.Step(Second);
        }
        Assert.True(r.In(() => (int)mech.x) > startX, "the AI drove the Ripley east");
        Assert.Same(mech, r.In(() => ai.loc));

        // the panel shut: no transfer; open (maintenance protocols): the card takes the AI back
        r.In(() => Waiting.NoSleep(carol.forceMove(get_step(mech, WEST))));
        r.Command(() => Waiting.Detach(card.interact_with_atom(mech, carol)));
        r.Step(Second);
        Assert.True(feed.Any("must have maintenance protocols active"), "a shut panel refuses the transfer");
        Assert.Same(mech, r.In(() => ai.loc));
        r.In(() => Dm.combine(ref mech.mecha_flags, PANEL_OPEN));
        r.Command(() => Waiting.Detach(card.interact_with_atom(mech, carol)));
        r.Step(Second);
        r.In(() =>
        {
            Assert.Same(card, ai.loc);
            Assert.Same(ai, card.AI);
            Assert.Equal(0, (int)Dm.num(LAZYLEN(mech.occupants)));
            Assert.False(Dm.truthy(Dm.bitand(mech.mecha_flags, SILICON_PILOT)), "no silicon pilot is left");
            Assert.Null(ai.remote_control);
            Assert.Null(ai.controlled_equipment);
            Assert.True(Dm.truthy(ai.control_disabled), "a carded AI has no wireless control");
        });
        Assert.True(feed.Any("removed from"), "the card says the download worked");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMalfAiDominatesAnOccupiedMechItsCamerasSeeAndReturnsToItsCore()
    {
        var (r, feed, bob) = Room(16702);
        var mech = r.In(() => Dm.@new<obj_vehicle_sealed_mecha_ripley>(locate(8, 5, 1)));
        r.In(() => Dm.@new<obj_machinery_camera>(locate(7, 5, 1)));
        mob_living_carbon_human dave = r.Join(8, 4, "Dave");
        var ai = Aiize(r, bob);
        r.Step(Second); // SScameras updates the chunks around the new camera
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(mech.mob_enter(dave)))));
        Assert.Same(mech, r.In(() => dave.loc));

        // without beacons nor domination the AI cannot interface it
        r.Command(() => Waiting.Detach(mech.attack_ai(ai)));
        r.Step(1);
        Assert.True(feed.Any("You cannot interface this exosuit without tracking beacons installed."));

        // the malf upgrade: the status report offers the override
        r.In(() => ai.can_dominate_mechs = TRUE);
        r.Command(() => Waiting.Detach(mech.attack_ai(ai)));
        r.Step(1);
        string report = r.In(() => string.Join("\n", feed.Chat.Where(c => c.Target == ai).Select(c => c.Html)));
        Match link = Regex.Match(report, "href='(byond://\\?[^']*ai_take_control=[^']*)'");
        Assert.True(link.Success, report);
        Assert.Contains("INITIALIZE CONTROL OVERRIDE", report, StringComparison.Ordinal);

        turf coreTurf = r.In(() => ai.loc as turf);
        r.Command(() => ClientSeam.Topic(ai.client, link.Groups[1].Value));
        r.Step(Second);
        r.In(() =>
        {
            Assert.Same(mech, ai.loc);
            Assert.NotSame(mech, dave.loc); // forcibly ejected
            Assert.False(Dm.@in(dave, mech.occupants));
            Assert.NotNull(ai.linked_core);
            Assert.Same(coreTurf, ai.linked_core.loc); // the inactive core left where the AI stood
            Assert.Same(mech, ai.remote_control);
        });
        Assert.True(feed.Any("Occupants detected! Forced ejection initiated!"));
        Assert.True(feed.Any("You have been forcibly ejected!"));
        Assert.True(feed.Any("Do not attempt to leave the station sector."));

        // leaving the exosuit takes the AI back to its core, which turns back into the AI
        var core = r.In(() => ai.linked_core);
        r.Command(() => Waiting.Detach(mech.mob_exit(ai)));
        r.Step(Second);
        r.In(() =>
        {
            Assert.Same(coreTurf, ai.loc);
            Assert.Null(ai.linked_core);
            Assert.True(QDELETED(core));
            Assert.Null(ai.remote_control);
            Assert.False(Dm.truthy(Dm.bitand(mech.mecha_flags, SILICON_PILOT)));
            Assert.Same(coreTurf, get_turf(ai.eyeobj)); // the eye is back at the core
        });
        Assert.True(feed.Any("Returning to core..."));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnMmiPilotsAnOdysseusAndDrivesIt()
    {
        var (r, feed, bob) = Room(16703);
        var mech = r.In(() => Dm.@new<obj_vehicle_sealed_mecha_odysseus>(locate(6, 5, 1)));
        mob_living_carbon_human carol = r.Join(5, 5, "Carol");
        var mmi = r.In(() =>
        {
            var brain = (obj_item_organ_brain)bob.get_organ_by_type(typeof(obj_item_organ_brain));
            Waiting.NoSleep(brain.Remove(bob));
            return Dm.@new<obj_item_brain_processor_organic>(locate(5, 5, 1), brain);
        });
        r.Step(2);
        var brainmob = r.In(() => mmi.brainmob);
        Assert.NotNull(brainmob);
        Assert.NotNull(r.In(() => brainmob.client)); // Bob's mind went with the brain
        r.In(() => Waiting.NoSleep(carol.put_in_hands(mmi)));

        // 4 seconds of inserting, then the MMI is the pilot
        r.Command(() => Waiting.Detach(mech.item_interaction(carol, mmi)));
        r.Step(2 * Second);
        Assert.NotSame(mech, r.In(() => mmi.loc));
        r.Step(3 * Second);
        r.In(() =>
        {
            Assert.Same(mech, mmi.loc);
            Assert.True(Dm.@in(brainmob, mech.occupants), "the brain is an occupant");
            Assert.True(Dm.truthy(Dm.bitand(mech.mecha_flags, SILICON_PILOT)));
            Assert.Same(mech, brainmob.remote_control);
            Assert.True(HAS_TRAIT(brainmob, TRAIT_MEDICAL_HUD), "the Odysseus gives its MMI pilot the medical HUD");
        });
        Assert.True(feed.Any("starts to insert an MMI into"));
        Assert.True(feed.Any("balloon: initialized MMI"));

        int startX = r.In(() => (int)mech.x);
        for (int i = 0; i < 3; i++)
        {
            r.Command(() => Waiting.Detach(brainmob.client.Move(get_step(mech, EAST), EAST)));
            r.Step(Second);
        }
        Assert.True(r.In(() => (int)mech.x) > startX, "the MMI drove the Odysseus east");

        // out again: the brain goes back into its MMI on the floor
        r.Command(() => Waiting.Detach(mech.mob_exit(brainmob)));
        r.Step(Second);
        r.In(() =>
        {
            Assert.Contains(mmi, Gaps.GapsHarness.Around<obj_item_brain_processor_organic>(mech)); // DV1030: moved off the mech's tile
            Assert.Same(mmi, brainmob.loc);
            Assert.Equal(0, (int)Dm.num(LAZYLEN(mech.occupants)));
            Assert.False(HAS_TRAIT(brainmob, TRAIT_MEDICAL_HUD));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AWreckHoldsItsAiUntilACardRecoversIt()
    {
        var (r, feed, bob) = Room(16704);
        var card = r.In(() => Dm.@new<obj_item_aicard>(locate(4, 5, 1)));
        mob_living_carbon_human carol = r.Join(4, 4, "Carol");
        var ai = Aiize(r, bob);
        r.In(() => Waiting.NoSleep(carol.put_in_hands(card)));
        var wreck = r.In(() => Dm.@new<obj_structure_mecha_wreckage_ripley>(locate(5, 4, 1), ai));
        r.Step(Second);
        r.In(() =>
        {
            Assert.Same(wreck, ai.loc);
            Assert.Same(ai, wreck.ai_pilot);
            Assert.Equal(DEAD, Dm.num(ai.stat));
            Assert.True(Dm.length(wreck.overlays) > 0, "the recovery beacon's overlay");
        });
        string examined = r.In(() => Dm.str(Dm.jointext(Waiting.NoSleep(wreck.examine(carol)) as DmList, "\n")));
        Assert.Contains("The AI recovery beacon is active.", examined, StringComparison.Ordinal);

        r.Command(() => Waiting.Detach(card.interact_with_atom(wreck, carol)));
        r.Step(Second);
        r.In(() =>
        {
            Assert.Same(card, ai.loc);
            Assert.Same(ai, card.AI);
            Assert.Null(wreck.ai_pilot);
            Assert.Equal(0f, Dm.length(wreck.overlays)); // the beacon is off
        });
        Assert.True(feed.Any("Backup files recovered"));

        // a second try finds nothing
        var empty = r.In(() => Dm.@new<obj_item_aicard>(locate(4, 4, 1)));
        r.Command(() => Waiting.Detach(empty.interact_with_atom(wreck, carol)));
        r.Step(1);
        Assert.True(feed.Any("No AI backups found."));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheDevPilotCommandUploadsAnAiIntoACompatibleMechOnly()
    {
        var (r, feed, bob) = Room(16713);
        var ai = Aiize(r, bob);
        var mk1 = r.In(() => Dm.@new<obj_vehicle_sealed_mecha_ripley>(ai.loc));
        r.Step(Second);
        // the MK-I is not AI_COMPATIBLE (ripley.dm:20): the AI stays in its core
        Assert.Contains("no free mech", r.In(() => DevCommands.Pilot(ai)));
        Assert.Same(r.In(() => mk1.loc), r.In(() => ai.loc));

        var mk2 = r.In(() => Dm.@new<obj_vehicle_sealed_mecha_ripley_mk2>(ai.loc));
        r.Step(Second);
        Assert.Contains("uploaded into", r.In(() => DevCommands.Pilot(ai)));
        r.Step(2);
        r.In(() =>
        {
            Assert.Same(mk2, ai.loc);
            Assert.Same(mk2, ai.remote_control);
            Assert.Same(mk2, ai.eyeobj.loc);
            Assert.True(Dm.@in(ai, mk2.occupants));
        });
        Assert.True(feed.Any("You have been uploaded to the exosuits onboard computer."), "the AI is told");
        r.AssertNoRuntimes();
    }
}

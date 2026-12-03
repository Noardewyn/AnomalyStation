using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Ghosts;

/// <summary>
/// What a ghost toggles and does (modules/mob/dead/observer/observer.dm): its data HUDs (on from the start, the medical, security,
/// diagnostic and bot path HUDs as traits) show it the living's health bars and go away with the flag; the ghost-see and darkness verbs;
/// pointing in dead chat's colours; the revival alert carries its source's picture and puts the ghost back into its body when clicked;
/// jump-to-interact follows the target and interacts with it as a ghost's click does; the ghosts orbiting a body follow its mind into a
/// new one.
/// </summary>
public class GhostTogglesTests
{
    private static AudioRoom Room(ulong seed)
    {
        var r = new AudioRoom(16, 12, seed: seed);
        r.Step(Second);
        return r;
    }

    // A dead player who moves becomes a ghost (client/Move's ghostize).
    private static mob_dead_observer Ghost(AudioRoom r, mob_living_carbon_human body)
    {
        client player = body.client;
        r.In(() => Waiting.NoSleep(body.death()));
        r.Step(2);
        r.Command(() => ClientSeam.SetHeldDirections(player, (int)NORTH));
        r.Step(2);
        r.Command(() => ClientSeam.SetHeldDirections(player, 0));
        r.Step(2);
        return Assert.IsType<mob_dead_observer>(player.mob);
    }

    private static void AsUsr(mob who, Action action)
    {
        mob caller = usr;
        usr = who;
        try { action(); }
        finally { usr = caller; }
    }

    private static bool Shows(client viewer, atom hudAtom, object hudType)
        => hudAtom.hud_list?[hudType] is image img && Dm.@in(img, viewer.images);

    [Fact]
    public void AGhostSeesTheDataHudsFromTheStartAndTheFlagTakesThemAway()
    {
        var r = Room(15120);
        var alice = r.Join(4, 4, "Alice");
        var bob = r.Join(8, 4, "Bob");
        mob_dead_observer ghost = Ghost(r, alice);
        r.In(() =>
        {
            Assert.True(Dm.truthy(Dm.bitand(ghost.ghost_hud_flags, GHOST_DATA_HUDS)));
            foreach (string trait in new[] { TRAIT_SECURITY_HUD, TRAIT_MEDICAL_HUD, TRAIT_DIAGNOSTIC_HUD, TRAIT_BOT_PATH_HUD })
                Assert.True(HAS_TRAIT_FROM(ghost, trait, REF(ghost)), trait);
            Assert.True(Shows(ghost.client, bob, HEALTH_HUD), "the ghost sees Bob's health bar");
            Assert.True(Shows(ghost.client, bob, STATUS_HUD), "and his status");
            Assert.True(Shows(ghost.client, bob, ID_HUD), "and his job icon");

            // the ghost menu's Data HUDs switch (toggle_hud_type, toggle_ghost_hud_flag)
            ghost.toggle_ghost_hud_flag(GHOST_DATA_HUDS);
            Assert.False(HAS_TRAIT(ghost, TRAIT_MEDICAL_HUD));
            Assert.False(Shows(ghost.client, bob, HEALTH_HUD), "the bars go away");
            ghost.toggle_ghost_hud_flag(GHOST_DATA_HUDS);
            Assert.True(Shows(ghost.client, bob, HEALTH_HUD), "and come back");
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheGhostSeeAndDarknessVerbsChangeWhatTheGhostSees()
    {
        var r = Room(15121);
        Feed feed = Listen(r);
        var alice = r.Join(4, 4, "Alice");
        mob_dead_observer ghost = Ghost(r, alice);
        r.In(() =>
        {
            Assert.Equal((float)SEE_INVISIBLE_OBSERVER, ghost.see_invisible);
            AsUsr(ghost, () => ghost.toggle_ghostsee());
            Assert.Equal((float)SEE_INVISIBLE_LIVING, ghost.see_invisible);
            Assert.True(feed.Any("You no longer have ghost vision."));
            AsUsr(ghost, () => ghost.toggle_ghostsee());
            Assert.Equal((float)SEE_INVISIBLE_OBSERVER, ghost.see_invisible);
            Assert.True(feed.Any("You now have ghost vision."));

            // the darkness cycles visible, medium, high, fullbright and back
            ghost.lighting_cutoff = LIGHTING_CUTOFF_VISIBLE;
            var seen = new List<float>();
            for (int i = 0; i < 4; i++)
            {
                AsUsr(ghost, () => ghost.toggle_darkness());
                seen.Add(Dm.num(ghost.lighting_cutoff));
            }
            Assert.Equal(new float[] { LIGHTING_CUTOFF_MEDIUM, LIGHTING_CUTOFF_HIGH, LIGHTING_CUTOFF_FULLBRIGHT, LIGHTING_CUTOFF_VISIBLE }, seen);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AGhostPointsInDeadChatColours()
    {
        var r = Room(15122);
        Feed feed = Listen(r);
        var alice = r.Join(4, 4, "Alice");
        var bob = r.Join(6, 4, "Bob");
        mob_dead_observer ghost = Ghost(r, alice);
        mob_dead_observer witness = Ghost(r, bob);
        var crate = r.In(() => Dm.@new<obj_structure_closet_crate>(locate(5, 6, 1)));
        object done = r.In(() => Waiting.NoSleep(ghost._pointed(crate)));
        Assert.Null(done);
        Assert.Contains(feed.Chat, c => (c.Target == witness || c.Target == witness.client) && c.Html != null
            && c.Html.Contains("deadsay", StringComparison.Ordinal) && c.Html.Contains("points to", StringComparison.Ordinal));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheRevivalAlertCarriesItsSourceAndItsClickPutsTheGhostBack()
    {
        var r = Room(15123);
        var alice = r.Join(4, 4, "Alice");
        mob_dead_observer ghost = Ghost(r, alice);
        var computer = r.In(() => Dm.@new<obj_machinery_computer_aifixer>(locate(6, 6, 1)));
        r.In(() => alice.notify_revival("Your core files are being restored!", source: computer));
        var alert = r.In(() => ghost.alerts[Dm.text("[]_revival", REF(computer))] as atom_movable_screen_alert_revival);
        Assert.NotNull(alert);
        r.In(() =>
        {
            Assert.Equal("Your core files are being restored!", Dm.str(alert.desc));
            Assert.True(Dm.length(alert.overlays) > 0, "the source's picture is on the alert");
            // the source keeps its own layer and plane
            Assert.Equal(Dm.initial(computer, (obj_machinery_computer_aifixer c) => c.layer), computer.layer);
        });
        r.In(() => AsUsr(ghost, () => Waiting.NoSleep(alert.Click())));
        r.Step(2);
        Assert.Same(alice, r.In(() => alice.client?.mob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void JumpToInteractFollowsTheTargetAndInteractsAsAGhostsClick()
    {
        var r = Room(15124);
        var alice = r.Join(3, 3, "Alice");
        mob_dead_observer ghost = Ghost(r, alice);
        var pad = r.In(() => Dm.@new<obj_machinery_launchpad>(locate(6, 6, 1)));
        r.In(() =>
        {
            pad.x_offset = 2;
            pad.y_offset = 1;
        });
        // the launch pad's attack_ghost sends the ghost to the pad's target tile
        r.In(() => AsUsr(ghost, () => Waiting.Detach(ghost.jump_to_interact(pad))));
        r.Step(4);
        Assert.Same(r.In(() => locate(8, 7, 1)), r.In(() => get_turf(ghost)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheGhostsOrbitingABodyFollowItsMindIntoANewBody()
    {
        var r = Room(15125);
        var alice = r.Join(4, 4, "Alice");
        var bob = r.Join(8, 4, "Bob");
        mob_dead_observer ghost = Ghost(r, bob);
        r.In(() => Waiting.Detach(ghost.ManualFollow(alice)));
        r.Step(4);
        Assert.Same(alice, r.In(() => ghost.orbit_target));
        var dummy = r.Dummy(10, 8);
        datum_mind mind = r.In(() => alice.mind);
        r.In(() => Waiting.Detach(mind.transfer_to(dummy)));
        r.Step(4);
        r.In(() =>
        {
            Assert.Same(dummy, mind.current);
            Assert.Null(alice.orbiters);
            Assert.NotNull(dummy.orbiters);
            // the ghost is in the new body's orbiters and has moved with them (tg leaves orbit_target on the old body)
            Assert.Same(dummy.orbiters, ghost.orbiting);
            Assert.Same(get_turf(dummy), get_turf(ghost));
        });
        r.AssertNoRuntimes();
    }
}

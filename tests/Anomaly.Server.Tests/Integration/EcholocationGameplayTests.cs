using Anomaly.Client.Shared.Play;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The psyker's echolocation through the real server: with the psyker brain in, his client gets the echo fullscreen and, at each pulse,
/// the echo images of the door and the item beside him (tg's private images, for him alone), and the sight of the turfs; a bystander
/// gets none of it; taking the brain out takes it all away. The first-person view (DV900) follows it on the psyker's client: on with the
/// echo fullscreen, the door's mark on the door's tile, the fullscreen's particles, off when the brain is out.
/// </summary>
public class EcholocationGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action f)
    {
        using (w.World.Enter())
            f();
    }

    private static string StateOf(ReplicaWorld replica, TableRef appearance)
        => replica.TryGetAppearance(appearance, out AppearanceEntry e) ? replica.ResolveString(e.IconState) : null;

    private static List<ImageEntry> On(ReplicaWorld replica, atom thing) => replica.Images.Values.Where(i => i.Holder == thing.dm_id).ToList();

    [Fact]
    public void The_psykers_client_gets_the_echo_images_and_fullscreen_and_a_bystander_does_not()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 17655, TimeoutSteps = 6000 });
        RealHeadlessWorld.Player p = w.Join("Psyker");
        RealHeadlessWorld.Player witness = w.Join("Witness");
        var me = (mob_living_carbon_human)w.MobOf(p);
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        w.Run(Second);
        ReplicaWorld replica = p.Session.Replica;
        int bootRuntimes = w.World.RuntimeErrorCount;

        (obj_machinery_door_airlock door, obj_item_wrench wrench) = In(w, () =>
            (Dm.@new<obj_machinery_door_airlock>(get_step(get_step(me, EAST), EAST)), Dm.@new<obj_item_wrench>(get_step(me, NORTH))));
        Assert.True(Dm.truthy(In(w, () => Waiting.NoSleep(me.psykerize())))); // tg's psyker head and brain (psyker.dm:71)
        var brain = In(w, () => me.get_organ_slot(ORGAN_SLOT_BRAIN) as obj_item_organ_brain_psyker);
        Assert.NotNull(brain);
        w.Run(Second);

        // the echo fullscreen (tg's "echo" with the psyker's suffix) on his screen
        Assert.Contains(replica.Screen.Values, e => StateOf(replica, e.Appearance) == "echopsyker");
        Assert.True(replica.OwnVision.SeesTurfs, "an echolocator sees the turfs");
        // the echo images: the door's special overlay, the wrench's own look
        Assert.Contains(On(replica, door), i => StateOf(replica, i.Appearance) == "door");
        string wrenchState = In(w, () => wrench.icon_state);
        Assert.Contains(On(replica, wrench), i => StateOf(replica, i.Appearance) == wrenchState);
        // private: the bystander's client holds none of them
        Assert.Empty(On(witness.Session.Replica, door));
        Assert.Empty(On(witness.Session.Replica, wrench));
        Assert.DoesNotContain(witness.Session.Replica.Screen.Values, e => StateOf(witness.Session.Replica, e.Appearance) == "echopsyker");

        Do(w, () => Waiting.NoSleep(brain.Remove(me, special: TRUE, movement_flags: NO_ID_TRANSFER)));
        w.Run(Second);
        Assert.Empty(On(replica, door));
        Assert.Empty(On(replica, wrench));
        w.Run(Second); // the fullscreen fades out over a second before it goes (fullscreen.dm:22)
        Assert.DoesNotContain(replica.Screen.Values, e => StateOf(replica, e.Appearance) == "echopsyker");
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_psykers_client_draws_the_echo_view_with_the_doors_mark_and_drops_it_with_the_brain()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 17656, TimeoutSteps = 6000 });
        RealHeadlessWorld.Player p = w.Join("Psyker");
        var me = (mob_living_carbon_human)w.MobOf(p);
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        w.Run(Second);
        ReplicaWorld replica = p.Session.Replica;
        var view = new EchoView();
        (int x, int y, int z) = In(w, () => ((int)me.x, (int)me.y, (int)me.z));
        view.Update(replica, x, y, z, 0);
        Assert.False(view.Active);

        Do(w, () => Dm.@new<obj_machinery_door_airlock>(get_step(get_step(me, EAST), EAST)));
        Assert.True(Dm.truthy(In(w, () => Waiting.NoSleep(me.psykerize()))));
        var brain = In(w, () => me.get_organ_slot(ORGAN_SLOT_BRAIN) as obj_item_organ_brain_psyker);
        w.Run(Second);

        view.Update(replica, x, y, z, 1);
        Assert.True(view.Active, "the echo fullscreen turns the view on");
        Assert.True(replica.TryGetAppearance(view.Backdrop, out AppearanceEntry backdrop));
        Assert.True(EchoView.IsBackdrop(replica.ResolveResource(backdrop.Icon), replica.ResolveString(backdrop.IconState)), "the HUD leaves it to the view");
        Assert.Equal(EchoMark.Door, view.MarkAt(x + 2, y));
        Assert.Equal(EchoMark.None, view.MarkAt(x + 1, y));
        Assert.NotNull(view.ParticleSet); // tg's /particles/echo rides on the fullscreen
        view.Update(replica, x, y, z, 1.2);
        Assert.Equal(1, view.AlphaAt(x + 2, y, 1.2));
        for (double t = 1.25; t < 3; t += 0.05)
            view.Update(replica, x, y, z, t);
        Assert.InRange(view.Particles.Count, 1, EchoView.MaxParticles);

        Do(w, () => Waiting.NoSleep(brain.Remove(me, special: TRUE, movement_flags: NO_ID_TRANSFER)));
        w.Run(2 * Second); // the fullscreen fades out over a second before it goes
        view.Update(replica, x, y, z, 4);
        Assert.False(view.Active);
        Assert.Equal(0, view.AlphaAt(x + 2, y, 4));
    }
}

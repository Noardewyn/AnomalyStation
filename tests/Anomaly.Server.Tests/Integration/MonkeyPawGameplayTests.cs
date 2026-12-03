using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// A player monkey's paw through the real server and a headless client: Bob, moved into a monkey, clicks an airlock beside him and
/// his paw opens it as a hand does (airlock.dm:883, the human's resolve_unarmed_attack without hands); a click on the captain's
/// airlock is denied, and his client hears both.
/// </summary>
public class MonkeyPawGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static ClickTarget On(atom a) => new ClickTarget(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    [Fact]
    public void A_player_monkey_opens_an_airlock_with_its_paw_and_is_denied_at_the_captains()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16521, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(Second);
        var runtimes = new List<string>();
        Action<Exception> previous = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); previous?.Invoke(e); };
        string Runtimes() => string.Join("\n----\n", runtimes);
        var heard = new List<SoundEvent>();
        bob.Session.Replica.SoundsReceived += events => heard.AddRange(events);

        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        mob_living_carbon_human_species_monkey monkey = null;
        obj_machinery_door_airlock door = null, locked = null;
        Do(w, () =>
        {
            turf here = get_turf(bobMob);
            float x = Dm.num(here.x), y = Dm.num(here.y), z = Dm.num(here.z);
            monkey = Dm.@new<mob_living_carbon_human_species_monkey>(locate(x + 1, y, z));
            door = Dm.@new<obj_machinery_door_airlock>(locate(x + 2, y, z));
            locked = Dm.@new<obj_machinery_door_airlock>(locate(x + 1, y + 1, z));
            locked.req_access = Dm.list(ACCESS_CAPTAIN);
            Waiting.NoSleep(bobMob.mind.transfer_to(monkey));
        });
        w.Run(Second);
        Assert.Same(monkey, w.MobOf(bob));

        Assert.True(bob.Session.Click(On(door), ClickButton.Left, ClickModifiers.None));
        w.Run(2 * Second);
        Assert.False(In(w, () => Dm.truthy(door.density)), "the monkey's paw opened the airlock; runtimes: " + Runtimes());

        w.Run(Second); // the click cooldown
        Assert.True(bob.Session.Click(On(locked), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(locked.density)), "the captain's airlock stays shut");

        List<string> files = heard.Where(e => e.Kind == SoundKind.Play).Select(e => e.File ?? bob.Session.Replica.SoundPath(e.Path))
            .Where(path => path != null).ToList();
        output.WriteLine(string.Join("\n", files));
        Assert.Contains("sound/machines/airlock/airlock.ogg", files);
        Assert.Contains(files, f => f.Contains("denied", StringComparison.Ordinal));
        Assert.True(runtimes.Count == 0, Runtimes());
    }
}

using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// A player slime's power display through the real server and a headless client: Bob, moved into a slime, has tg's power level
/// display on his screen (_onclick/hud/slime.dm), and its number follows the slime's power (life.dm:75, screen_objects.dm:1382),
/// with the shock picture from power 7 up.
/// </summary>
public class SlimeHudGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static (string Text, string State) Shown(ReplicaWorld replica, long id)
    {
        ScreenEntry entry = replica.Screen.Values.Single(e => e.Id == id);
        Assert.True(replica.TryGetAppearance(entry.Appearance, out AppearanceEntry app));
        return (replica.ResolveString(app.Maptext) ?? "", replica.ResolveString(app.IconState));
    }

    [Fact]
    public void A_player_slime_sees_its_power_on_its_HUD()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19207, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(Second);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        mob_living_basic_slime slime = null;
        using (w.World.Enter())
        {
            turf here = get_turf(bobMob);
            slime = Dm.@new<mob_living_basic_slime>(locate(Dm.num(here.x) + 1, Dm.num(here.y), Dm.num(here.z)));
            Waiting.NoSleep(bobMob.mind.transfer_to(slime));
        }
        w.Run(Second);
        Assert.Same(slime, w.MobOf(bob));

        ReplicaWorld replica = bob.Session.Replica;
        long display = In(w, () => ((atom)slime.hud_used.screen_objects[HUD_MOB_SLIME_POWER]).dm_id);
        using (w.World.Enter())
        {
            slime.adjust_power_level(-SLIME_MAX_POWER);
            slime.adjust_power_level(2);
        }
        w.Run(2);
        float power = In(w, () => slime.powerlevel);
        (string text, string state) = Shown(replica, display);
        Assert.Contains($">{power}/{SLIME_MAX_POWER}<", text);
        Assert.Equal(power >= 7 ? "slime_display_shock" : "slime_display", state);

        using (w.World.Enter())
            slime.adjust_power_level(SLIME_MAX_POWER);
        w.Run(2);
        (text, state) = Shown(replica, display);
        Assert.Contains($">{SLIME_MAX_POWER}/{SLIME_MAX_POWER}<", text);
        Assert.Equal("slime_display_shock", state);
    }
}

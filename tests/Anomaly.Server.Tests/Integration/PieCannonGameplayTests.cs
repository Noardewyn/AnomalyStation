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
/// The self-charging pie cannon through the real server: its <c>CanItemAutoclick</c> (pneumatic_cannon.dm:86) makes tg's
/// <c>/client/MouseDown</c> click again and again while the button is held (drag_drop.dm:128), so a held trigger fires pie after pie
/// until the release; the plain cannon fires one pie a click.
/// </summary>
public class PieCannonGameplayTests
{
    private const int Second = 20;
    private static readonly ShotAim Aim = new(0, 0, 0, 0, 0);

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static (RealHeadlessWorld.Player Player, obj_item_pneumatic_cannon Cannon, ClickTarget Far) Setup<T>(RealHeadlessWorld w)
        where T : obj_item_pneumatic_cannon
    {
        RealHeadlessWorld.Player p = w.Join("Clown" + typeof(T).Name.Length);
        var me = (mob_living_carbon_human)w.MobOf(p);
        w.Run(10);
        (obj_item_pneumatic_cannon cannon, int x, int y, int z) = In(w, () =>
        {
            var made = Dm.@new<T>(get_turf(me));
            Assert.True(Dm.truthy(Waiting.NoSleep(me.put_in_active_hand(made))));
            Waiting.NoSleep(made.fill_with_type(typeof(obj_item_food_pie_cream), 10));
            var at = (turf)get_turf(me);
            return ((obj_item_pneumatic_cannon)made, (int)at.x, (int)at.y + 4, (int)at.z);
        });
        w.Run(5);
        return (p, cannon, new ClickTarget(TargetKind.Turf, 0, x, y, z));
    }

    private static int Loaded(RealHeadlessWorld w, obj_item_pneumatic_cannon cannon) => In(w, () => cannon.loadedItems.Count);

    [Fact]
    public void Held_the_trigger_the_self_charging_pie_cannon_fires_until_the_release()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19161, TimeoutSteps = 9000 });
        var (p, cannon, far) = Setup<obj_item_pneumatic_cannon_pie_selfcharge>(w);
        int before = Loaded(w, cannon);
        p.Session.MouseDown(far, ClickButton.Left, ClickModifiers.None, Aim, w.Now);
        Assert.True(p.Session.Click(far, ClickButton.Left, ClickModifiers.None, Aim));
        w.Run(Second / 2);
        p.Session.MouseUp(far, ClickModifiers.None, Aim);
        w.Run(2);
        int fired = before - Loaded(w, cannon);
        Assert.True(fired >= 3, $"a held trigger fires pie after pie: {fired}");
        int afterRelease = Loaded(w, cannon);
        w.Run(Second / 2);
        Assert.True(Loaded(w, cannon) >= afterRelease, "the release stops it");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_plain_pie_cannon_fires_one_pie_a_click()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19162, TimeoutSteps = 9000 });
        var (p, cannon, far) = Setup<obj_item_pneumatic_cannon_pie>(w);
        int before = Loaded(w, cannon);
        p.Session.MouseDown(far, ClickButton.Left, ClickModifiers.None, Aim, w.Now);
        Assert.True(p.Session.Click(far, ClickButton.Left, ClickModifiers.None, Aim));
        w.Run(Second / 2);
        p.Session.MouseUp(far, ClickModifiers.None, Aim);
        w.Run(2);
        Assert.Equal(1, before - Loaded(w, cannon));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}

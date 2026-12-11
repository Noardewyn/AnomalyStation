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
/// tg's mouse pointer icons through the real server (protocol version 111): a full-auto gun's weapon pointer while its trigger is held
/// (fullauto.dm:162), the press and release icons of <c>/client/MouseDown</c> and <c>MouseUp</c> (drag_drop.dm:128, :141) and a pointer
/// <c>mob/update_mouse_pointer</c> sets reach the player's client, which shows them on its crosshair.
/// </summary>
public class PointerIconGameplayTests
{
    private const int Second = 20;
    private const string WeaponPointer = "icons/effects/mouse_pointers/weapon_pointer.dmi";
    private static readonly ShotAim Aim = new(0, 0, 0, 0, 0);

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

    private static ClickTarget FarTurf(RealHeadlessWorld w, mob me) => In(w, () =>
    {
        var at = (turf)get_turf(me);
        return new ClickTarget(TargetKind.Turf, 0, (int)at.x, (int)at.y + 4, (int)at.z);
    });

    [Fact]
    public void A_full_auto_gun_shows_the_weapon_pointer_while_its_trigger_is_held()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19167, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player p = w.Join("Gunner");
        var me = (mob_living_carbon_human)w.MobOf(p);
        w.Run(10);
        Do(w, () =>
        {
            var gun = Dm.@new<obj_item_gun_ballistic_automatic_wt550>(get_turf(me));
            Assert.True(Dm.truthy(Waiting.NoSleep(me.put_in_active_hand(gun))));
        });
        w.Run(Second);
        Assert.Equal("", p.Client.PointerIcon);

        ClickTarget far = FarTurf(w, me);
        p.Session.MouseDown(far, ClickButton.Left, ClickModifiers.None, Aim, w.Now);
        w.Run(5);
        Assert.Equal(WeaponPointer, p.Client.PointerIcon);

        p.Session.MouseUp(far, ClickModifiers.None, Aim);
        w.Run(5);
        Assert.Equal("", p.Client.PointerIcon);
    }

    [Fact]
    public void The_press_and_release_icons_and_a_pointer_the_mob_sets_reach_the_client()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19168, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player p = w.Join("Pointer");
        var me = (mob_living_carbon_human)w.MobOf(p);
        w.Run(10);
        // centcom_podlauncher.dm:589's pair, the launcher's target while pressed and its idle pick otherwise
        Do(w, () =>
        {
            me.client.mouse_down_icon = Dm.resource("icons/effects/mouse_pointers/supplypod_down_target.dmi");
            me.client.mouse_up_icon = Dm.resource("icons/effects/mouse_pointers/supplypod_target.dmi");
        });
        ClickTarget far = FarTurf(w, me);
        p.Session.MouseDown(far, ClickButton.Left, ClickModifiers.None, Aim, w.Now);
        w.Run(5);
        Assert.Equal("icons/effects/mouse_pointers/supplypod_down_target.dmi", p.Client.PointerIcon);
        p.Session.MouseUp(far, ClickModifiers.None, Aim);
        w.Run(5);
        Assert.Equal("icons/effects/mouse_pointers/supplypod_target.dmi", p.Client.PointerIcon);

        // mob/update_mouse_pointer (mob.dm:1242): back to the client's own, then its override icon
        Do(w, () =>
        {
            me.client.mouse_down_icon = null;
            me.client.mouse_up_icon = null;
            me.update_mouse_pointer();
        });
        w.Run(5);
        Assert.Equal("", p.Client.PointerIcon);
        Do(w, () =>
        {
            me.client.mouse_override_icon = Dm.resource("icons/effects/mouse_pointers/cult_target.dmi");
            me.update_mouse_pointer();
        });
        w.Run(5);
        Assert.Equal("icons/effects/mouse_pointers/cult_target.dmi", p.Client.PointerIcon);
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}

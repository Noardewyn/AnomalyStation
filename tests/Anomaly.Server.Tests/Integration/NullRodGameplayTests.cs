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
/// Through the real server: a joined chaplain activates his null rod in hand and picks the possessed blade from the holy weapon
/// radial on his client; Gina, an observer, takes the ghosts' poll and becomes the blade's spirit, names it in the text prompt and
/// speaks, and the chaplain hears his blade. He cuts a dummy with it, then picks the relic war hammer from a second null rod's radial
/// and hits the dummy with that too.
/// </summary>
public class NullRodGameplayTests(ITestOutputHelper output)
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

    private static object Obj(RealHeadlessWorld w, long id) => In(w, () => w.World.Objects.TryGet(id, out object o) ? o : null);

    private static ClickTarget On(atom a) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    private obj_item Pick(RealHeadlessWorld w, RealHeadlessWorld.Player p, mob_living_carbon_human me, string form)
    {
        p.Session.Keybinding(KeybindingCode.ActivateInhand);
        w.Run(Second / 2);
        RadialMenuMessage menu = p.Session.Replica.TopRadial;
        Assert.True(menu != null, "no holy weapon radial\n" + w.Err);
        output.WriteLine("radial: " + string.Join(", ", menu.Elements.Select(e => e.Name)));
        // tg's radial shows the forms a page at a time: he turns the pages to the form
        for (int page = 0; page < 8 && menu.Elements.FindIndex(e => e.Name == form) < 0; page++)
        {
            int next = menu.Elements.FindIndex(e => e.Name == "Next Page") + 1;
            Assert.True(next > 0, form + " is not on the radial");
            Assert.True(p.Session.RadialPick(menu.MenuId, next));
            w.Run(Second / 2);
            menu = p.Session.Replica.TopRadial;
            Assert.True(menu != null, "the radial closed on a page turn\n" + w.Err);
            output.WriteLine("radial: " + string.Join(", ", menu.Elements.Select(e => e.Name)));
        }
        int element = menu.Elements.FindIndex(e => e.Name == form) + 1;
        Assert.True(element > 0, form + " is not on the radial");
        Assert.True(p.Session.RadialPick(menu.MenuId, element));
        w.Run(Second);
        var held = In(w, () => me.get_active_held_item() as obj_item);
        Assert.Equal(form, In(w, () => Dm.str(held?.name)));
        return held;
    }

    private float Damage(RealHeadlessWorld w, mob_living who) => In(w, () => Dm.num(who.get_brute_loss()));

    [Fact]
    public void A_chaplain_picks_the_possessed_blade_whose_spirit_answers_and_the_war_hammer_and_hits_with_each()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16150, TimeoutSteps = 12000 });
        RealHeadlessWorld.Player chaplain = w.Join("Chaplain");
        RealHeadlessWorld.Player gina = w.Join("Gina");
        var chaplainTexts = new List<string>();
        chaplain.Client.ServerTextReceived += t => chaplainTexts.Add(t.Html);
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e.Message.Split('\n')[0]);
        w.Run(Second);
        if (!In(w, () => Dm.truthy(SSticker.HasRoundStarted())))
            Do(w, () => SSticker.current_state = GAME_STATE_PLAYING); // the room's world has no lobby: its round is the room
        var me = (mob_living_carbon_human)w.MobOf(chaplain);
        Do(w, () => Waiting.Detach(SSjob.equip_rank(me, SSjob.get_job_type(typeof(datum_job_chaplain)) as datum_job, me.client)));
        w.Run(Second / 2);
        Assert.Equal(HOLY_ROLE_HIGHPRIEST, In(w, () => Dm.num(me.mind.holy_role)));
        mob_living ginaBody = w.MobOf(gina);
        Do(w, () => ginaBody.ghostize(Dm.TRUE)); // Gina is an observer
        var dummy = In(w, () => Dm.@new<mob_living_carbon_human>(get_step(me, Dm.EAST)));
        int bootRuntimes = w.World.RuntimeErrorCount;

        // the chaplain's null rod (the job's after_spawn gives it at round start); Z shows the holy weapon radial and he picks the
        // possessed blade
        var rod = In(w, () => Dm.each<obj_item_nullrod>(me.get_all_contents() as DmList).FirstOrDefault() ?? Dm.@new<obj_item_nullrod>(me.loc));
        Do(w, () =>
        {
            Waiting.NoSleep(me.drop_all_held_items());
            Waiting.NoSleep(me.put_in_active_hand(rod));
        });
        w.Run(5);
        var blade = Pick(w, chaplain, me, "possessed blade") as obj_item_nullrod_claymore_talking;
        Assert.NotNull(blade);
        Assert.Equal(typeof(obj_item_nullrod_claymore_talking), In(w, () => GLOB.holy_weapon_type));
        Assert.True(In(w, () => QDELETED(rod)), "the null rod became the blade");

        // Z again: the blade channels and the ghosts' poll reaches Gina's HUD; she signs up
        chaplain.Session.Keybinding(KeybindingCode.ActivateInhand);
        w.Run(Second / 2);
        long alertId = gina.Session.Replica.Screen.Values.Select(e => e.Id).FirstOrDefault(id => Obj(w, id) is atom_movable_screen_alert_poll_alert);
        Assert.True(alertId != 0, "no poll alert on the observer's HUD\n" + w.Err);
        Assert.True(gina.Session.Click(new ClickTarget(TargetKind.Screen, alertId, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(21 * Second);
        var spirit = Obj(w, gina.Session.Replica.OwnEntity) as mob_living_basic_shade;
        Assert.True(spirit != null, "Gina is not the blade's spirit\n" + w.Err);
        Assert.Same(blade, In(w, () => spirit.loc));
        UiWindowState prompt = gina.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "TextInputModal");
        Assert.True(prompt != null, "no name prompt: " + string.Join(", ", gina.Session.Replica.UiWindows.Values.Select(v => v.Interface)));
        Assert.True(gina.Session.UiAct(prompt.Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of("Ignatius")))));
        w.Run(Second);
        Assert.Equal("The spirit of Ignatius", In(w, () => Dm.str(spirit.real_name)));

        // the spirit answers: the chaplain hears his blade speak
        gina.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, "Onward, crusader"));
        w.Run(Second);
        Assert.Contains(chaplainTexts, t => t.Contains("Onward, crusader", StringComparison.Ordinal));

        // he cuts the dummy with the blade
        float before = Damage(w, dummy);
        Assert.True(chaplain.Session.Click(On(dummy), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.True(Damage(w, dummy) > before, "the blade cut the dummy");

        // a second null rod: the relic war hammer
        var second = In(w, () =>
        {
            GLOB.holy_weapon_type = null;
            Waiting.NoSleep(me.drop_all_held_items());
            var fresh = Dm.@new<obj_item_nullrod>(me.loc);
            Waiting.NoSleep(me.put_in_active_hand(fresh));
            return fresh;
        });
        w.Run(Second);
        var hammer = Pick(w, chaplain, me, "relic war hammer") as obj_item_nullrod_hammer;
        Assert.NotNull(hammer);
        Assert.True(In(w, () => QDELETED(second)));
        w.Run(Second);
        before = Damage(w, dummy);
        Assert.True(chaplain.Session.Click(On(dummy), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.True(Damage(w, dummy) > before, "the hammer hit the dummy");
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }
}

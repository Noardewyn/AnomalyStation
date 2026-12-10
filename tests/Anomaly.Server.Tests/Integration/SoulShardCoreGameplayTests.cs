using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The wizard's enchanted MODsuit through the real server: worn on the back, its MODsuit window shows the soul shard core's
/// purple charge bar at its wearer's sanity; started from the window, the suit seals and runs on the wearer's soul, which
/// leaves the soul core's warning mood.
/// </summary>
public class SoulShardCoreGameplayTests
{
    private const int Second = 20; // ticks per second

    private readonly ITestOutputHelper _output;

    public SoulShardCoreGameplayTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void The_enchanted_suit_runs_on_its_wearers_sanity_and_shows_a_purple_charge_bar()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18190, TimeoutSteps = 8000 });
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); _output.WriteLine("RUNTIME: " + e); };
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var body = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);

        obj_item_mod_control_pre_equipped_enchanted mod;
        using (w.World.Enter())
        {
            if (body.back is obj_item back)
                GlobalProcs.qdel(back);
            mod = Dm.@new<obj_item_mod_control_pre_equipped_enchanted>(body.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(mod, ITEM_SLOT_BACK))));
            Waiting.Detach(mod.ui_interact(body));
        }
        w.Run(Second / 2);
        var window = bob.Session.Replica.UiWindows.Values.Single(ui => ui.Interface == "MODsuit");
        UiValue status = window.Merged.Get("suit_status");
        Assert.Equal("purple", status.Get("chargebar_color").Text);
        Assert.EndsWith("%", status.Get("chargebar_string").Text);
        Assert.Contains("soul shard core", status.Get("core_name").Text, StringComparison.OrdinalIgnoreCase);
        float sanity;
        using (w.World.Enter())
            sanity = body.mob_mood.sanity;
        // the charge is the wearer's sanity (which drifts with his mood between the window's update and now)
        Assert.InRange(status.Get("charge_current").Number, sanity - 2, sanity + 2);
        Assert.Equal(SANITY_MAXIMUM, status.Get("charge_max").Number);

        // started from the window, the suit seals its parts and draws on the wearer's soul
        bob.Session.UiAct(window.Window, "activate", UiValue.ObjectOf());
        for (int i = 0; i < 30 && !Dm.truthy(mod.active); i++)
            w.Run(Second / 2);
        Assert.True(Dm.truthy(mod.active), "the suit started");
        w.Run(Second * 2);
        using (w.World.Enter())
            Assert.IsType<datum_mood_event_soul_core_warning>(body.mob_mood.mood_events["soul_core"]);
        Assert.True(bob.Session.Replica.UiWindows.Values.Single(ui => ui.Interface == "MODsuit").Merged.Get("suit_status").Get("active").Truthy);
        Assert.Empty(runtimes);
    }
}

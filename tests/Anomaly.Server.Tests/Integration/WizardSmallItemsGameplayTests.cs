using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The wizard's small items through the real server: the paper robe's action button conjures a lesser stickman the client sees
/// beside its wearer; a click on his own body with the party wand makes him chug its bolt of inebriation, and the client reads it.
/// </summary>
public class WizardSmallItemsGameplayTests
{
    private const int Second = 20; // ticks per second

    private readonly ITestOutputHelper _output;

    public WizardSmallItemsGameplayTests(ITestOutputHelper output) => _output = output;

    private static ClickTarget Screen(long id) => new(TargetKind.Screen, id, 0, 0, 0, 16, 16);

    private static ClickTarget Thing(long id) => new(TargetKind.Entity, id, 0, 0, 0, 16, 16);

    [Fact]
    public void The_paper_robes_button_conjures_a_stickman_the_client_sees()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18150, TimeoutSteps = 8000 });
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); _output.WriteLine("RUNTIME: " + e); };
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var body = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        var texts = new List<ServerText>();
        bob.Client.ServerTextReceived += texts.Add;

        long button;
        using (w.World.Enter())
        {
            if (body.get_item_by_slot(ITEM_SLOT_OCLOTHING) is obj_item worn)
                Waiting.NoSleep(body.dropItemToGround(worn, force: Dm.TRUE));
            var robe = Dm.@new<obj_item_clothing_suit_wizrobe_paper>(body.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(robe, ITEM_SLOT_OCLOTHING))));
            var action = Assert.Single(Dm.each_cast<datum_action>(robe.actions));
            button = ((atom)action.viewers[body.hud_used]).dm_id;
        }
        w.Run(Second / 2);
        Assert.True(bob.Session.Click(Screen(button), ClickButton.Left, ClickModifiers.None));
        w.Run(Second / 2);
        Assert.Contains(texts, t => t.Html != null && t.Html.Contains("Rise, my creation! Off your page into this realm!", StringComparison.Ordinal));
        long stickman;
        using (w.World.Enter())
            stickman = Assert.Single(Dm.each<mob_living_basic_stickman_lesser>(Dm.world)).dm_id;
        w.Run(2);
        Assert.True(bob.Session.Replica.TryGet(stickman, out var seen));
        Assert.Equal("/mob/living/basic/stickman/lesser", seen.TypePath);
        Assert.True(runtimes.Count == 0, string.Join("\n", runtimes));
    }

    [Fact]
    public void Clicking_himself_with_the_party_wand_makes_him_chug_its_bolt()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18151, TimeoutSteps = 8000 });
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); _output.WriteLine("RUNTIME: " + e); };
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var body = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        var texts = new List<ServerText>();
        bob.Client.ServerTextReceived += texts.Add;

        obj_item_gun_magic_wand_booze wand;
        long self;
        using (w.World.Enter())
        {
            if (body.get_active_held_item() is obj_item held)
                Waiting.NoSleep(body.dropItemToGround(held));
            wand = Dm.@new<obj_item_gun_magic_wand_booze>(body.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_active_hand(wand))));
            self = body.dm_id;
        }
        float charges;
        using (w.World.Enter())
            charges = wand.charges;
        w.Run(Second / 2);
        Assert.True(bob.Session.Click(Thing(self), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        // tg's own text names the wand twice over ("puts the the party wand"): [src] already carries its article
        Assert.True(texts.Any(t => t.Html != null && t.Html.Contains("party wand up to", StringComparison.Ordinal) && t.Html.Contains("mouth and starts chugging!", StringComparison.Ordinal)),
            string.Join(" | ", texts.Select(t => t.Html)));
        using (w.World.Enter())
        {
            Assert.Equal(charges - 1, wand.charges);
            bool drank = Dm.each<obj_item_organ_stomach>(body.organs)
                .Any(s => Dm.truthy(((datum_reagents)s.reagents).has_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing))))
                || Dm.truthy(((datum_reagents)body.reagents).has_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing)));
            Assert.True(drank, "the bolt's blessing went down");
        }
        Assert.True(runtimes.Count == 0, string.Join("\n", runtimes));
    }
}

using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The morph (space_fauna/morph.dm) through a real server and a raw headless client: a morph that assumes a toolbox's form is drawn
/// by Alice's client as a toolbox (DV1185: the entity is sent again as the type it copied), and her Shift+click on it examines it as
/// the toolbox with tg's tell ("It doesn't look quite right...") within three tiles; when it takes its own form back her client draws
/// a morph again.
/// </summary>
public class MorphGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void A_disguised_morph_is_drawn_as_its_form_and_examines_as_it_with_the_tell()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18698, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var her = (mob_living_carbon_human)w.MobOf(alice);
        mob_living_basic_morph morph = null;
        obj_item toolbox = null;
        In(w, () =>
        {
            turf near = get_step(her, EAST) as turf;
            toolbox = Dm.@new<obj_item_storage_toolbox_mechanical>(get_step(near, EAST));
            morph = Dm.@new<mob_living_basic_morph>(near);
            qdel(morph.ai_controller as datum); // a still subject: the morph's AI would wander off
            return 0;
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        ReplicaEntity Seen() => alice.Session.Replica.TryGet(morph.dm_id, out ReplicaEntity e) ? e : null;
        Assert.Equal("/mob/living/basic/morph", Seen()?.TypePath);

        In(w, () => { Waiting.Detach(morph.disguise_ability.Activate(toolbox)); return 0; });
        w.Run(Second);
        Assert.Equal("/obj/item/storage/toolbox/mechanical", Seen()?.TypePath);

        var chat = new List<ServerText>();
        alice.Client.ServerTextReceived += chat.Add;
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Entity, morph.dm_id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.Shift));
        w.Run(Second);
        string box = chat.Select(t => t.Html).LastOrDefault(h => h.Contains("boxed_message", StringComparison.Ordinal));
        Assert.True(box != null, "no examine box: " + string.Join(" | ", chat.Select(t => t.Html)) + "\n" + w.Err);
        Assert.Contains("toolbox", box, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("It doesn&#39;t look quite right...".Replace("&#39;", "'"), System.Net.WebUtility.HtmlDecode(box), StringComparison.Ordinal);

        w.Run(2 * Second); // the action's cooldown
        In(w, () => { Waiting.Detach(morph.disguise_ability.Activate(morph)); return 0; });
        w.Run(Second);
        Assert.Equal("/mob/living/basic/morph", Seen()?.TypePath);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}

using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Service and household /tg/ behaviour through the real server on MetaStation, each test driven by a player's ordinary clicks and
/// citing the tg proc it checks.
/// </summary>
public class ServiceGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;
    private const int X = 46, Y = 122; // the arrivals corridor, open floor east and west

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private sealed class Round : IDisposable
    {
        public RealHeadlessWorld W { get; }
        public RealHeadlessWorld.Player P { get; }
        public mob_living_carbon_human Me { get; }
        public int Z { get; }
        public List<string> Chat { get; } = new();
        public List<SoundEvent> Heard { get; } = new();
        private readonly long _bootRuntimes;

        public Round(ulong seed)
        {
            W = new RealHeadlessWorld(new LoopbackOptions { Seed = seed, TimeoutSteps = 8000 },
                MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
            _bootRuntimes = W.World.RuntimeErrorCount;
            P = W.Join("Assistant");
            Me = (mob_living_carbon_human)W.MobOf(P);
            Z = In(W, () => (int)Me.z);
            P.Client.ServerTextReceived += t => Chat.Add(t.Html);
            P.Session.Replica.SoundsReceived += events => Heard.AddRange(events);
            using (W.World.Enter())
                Waiting.NoSleep(Me.forceMove(locate(X, Y, Z)));
            W.Run(Second);
        }

        public void Dispose() => W.Dispose();

        public T Place<T>(int dx = 0) where T : atom => In(W, () => Dm.@new<T>(locate(X + dx, Y, Z)));

        public bool Said(string text) => Chat.Any(c => c.Contains(text, StringComparison.Ordinal));

        public void Click(atom target, ClickButton button = ClickButton.Left, ClickModifiers modifiers = ClickModifiers.None, AimZone zone = AimZone.Chest) =>
            Assert.True(P.Session.Click(new ClickTarget(TargetKind.Entity, target.dm_id, 0, 0, 0, 16, 16, zone), button, modifiers));

        public void Starve()
        {
            using (W.World.Enter())
                Waiting.NoSleep(Me.set_nutrition(40));
        }

        public float InStomach(Type reagent) => In(W, () => Dm.num(((datum_reagents)((obj_item_organ_stomach)Me.get_organ_slot(ORGAN_SLOT_STOMACH)).reagents).get_reagent_amount(reagent)));

        public void AssertNoNewRuntimes() => Assert.True(_bootRuntimes == W.World.RuntimeErrorCount, W.Err.ToString());
    }

    [MetaServerFact]
    public void A_pill_hidden_in_bread_is_noticed_by_the_player_who_eats_it()
    {
        using var r = new Round(71);
        RealHeadlessWorld w = r.W;
        In(w, () => DevCommands.Give(r.Me, "/obj/item/reagent_containers/applicator/pill/iron"));
        var pill = In(w, () => r.Me.get_active_held_item() as obj_item_reagent_containers_applicator_pill);
        Assert.NotNull(pill);

        // the eater may also spot the pill before biting it (food_storage.dm:177) and pull it out: then it goes into a new loaf
        for (int loaf = 0; loaf < 4 && !r.Said("You swallow something small"); loaf++)
        {
            var bread = r.Place<obj_item_food_bread_plain>();
            w.Run(Second);
            using (w.World.Enter())
            {
                if (r.Me.get_active_held_item() != pill)
                {
                    Waiting.NoSleep(r.Me.dropItemToGround(pill));
                    Assert.True(Dm.truthy(Waiting.NoSleep(r.Me.put_in_active_hand(pill))));
                }
            }

            // a right click on the bread with the pill slips it inside after 1.5 s (food_storage.dm:56, :110)
            r.Click(bread, ClickButton.Right);
            w.Run(3 * Second);
            Assert.Same(bread, In(w, () => pill.loc));

            // pick the bread up and eat it, a click on himself at a time, until a bite finds the pill
            r.Click(bread);
            w.Run(Second);
            Assert.Same(bread, In(w, () => r.Me.get_active_held_item()));
            for (int bite = 0; bite < 12 && !r.Said("You swallow something small") && In(w, () => pill.loc) == bread; bite++)
            {
                r.Starve();
                r.Click(r.Me, zone: AimZone.Head);
                w.Run(4 * Second); // eat_time 3 s (bread.dm:11)
            }
            using (w.World.Enter())
                if (!QDELETED(bread))
                    qdel(bread);
        }
        output.WriteLine(string.Join("\n", r.Chat));
        Assert.True(r.Said("You slip"));
        Assert.True(r.Said("You swallow something small. Was that in"), "a human's tongue hides no pill (pill.dm:156)");
        Assert.True(In(w, () => pill.loc == r.Me || pill.loc is obj_item_organ_stomach || QDELETED(pill)), "the pill went down: " + In(w, () => pill.loc));
        r.AssertNoNewRuntimes();
    }

    [MetaServerFact]
    public void Water_vapour_let_out_of_a_canister_washes_the_dirt_off_the_floor()
    {
        using var r = new Round(72);
        RealHeadlessWorld w = r.W;
        var canister = r.Place<obj_machinery_portable_atmospherics_canister_water_vapor>(1);
        var dirt = new[] { r.Place<obj_effect_decal_cleanable_dirt>(1), r.Place<obj_effect_decal_cleanable_dirt>(2) };
        w.Run(Second);

        // an empty hand opens the canister's window; above the room's one atmosphere (its Max button), the valve lets the vapour out
        // (canister.dm, ui_act "pressure" and "valve")
        r.Click(canister);
        w.Run(Second);
        UiWindowState window = Assert.Single(r.P.Session.Replica.UiWindows.Tgui(), v => v.Interface == "Canister");
        Assert.True(r.P.Session.UiAct(window.Window, "pressure", UiValue.ObjectOf(("pressure", UiValue.Of("max")))));
        w.Run(2);
        Assert.True(r.P.Session.UiAct(window.Window, "valve", null));
        for (int i = 0; i < 20 && dirt.Any(d => !In(w, () => QDELETED(d))); i++)
        {
            w.Run(Second);
            output.WriteLine(In(w, () => $"{i + 1} s: valve {canister.valve_open}, " + string.Join(", ", Enumerable.Range(0, 3).Select(dx =>
            {
                var t = (turf_open)locate(X + dx, Y, r.Z);
                var air = (datum_gas_mixture)t.air;
                return $"+{dx}: {Dm.num(air.moles[typeof(datum_gas_water_vapor)]):0.00} mol at {Dm.num(air.temperature):0} K, wet {t.GetComponent(typeof(datum_component_wet_floor)) != null}";
            }))));
        }
        Assert.True(In(w, () => dirt.All(d => QDELETED(d))), "the condensing vapour washed both tiles (_open.dm:537)");
        Assert.NotNull(In(w, () => locate(X + 2, Y, r.Z).GetComponent(typeof(datum_component_wet_floor))));
        r.AssertNoNewRuntimes();
    }

    [MetaServerFact]
    public void A_player_bites_a_glowstick()
    {
        using var r = new Round(73);
        RealHeadlessWorld w = r.W;
        In(w, () => DevCommands.Give(r.Me, "/obj/item/flashlight/glowstick"));
        var stick = In(w, () => r.Me.get_active_held_item() as obj_item_flashlight_glowstick);
        Assert.NotNull(stick);
        r.Starve();
        r.Click(r.Me, zone: AimZone.Head);
        // a starving eater goes on biting (edible.dm:477) and a stick of 2 to 4 bites (flashlight.dm:911) can be gone within the 2 s: read after the first bite
        float bites = 0;
        for (int tick = 0; tick < 2 * Second && bites < 1; tick++)
        {
            w.Run(1);
            bites = In(w, () => stick.GetComponent(typeof(datum_component_edible)) is datum_component_edible edible ? Dm.num(edible.bitecount) : 0);
        }
        output.WriteLine(string.Join("\n", r.Chat));
        Assert.True(bites >= 1, "a bite was taken");
        w.Run(Second / 2); // the bite's sound reaches the client
        Assert.True(r.InStomach(typeof(datum_reagent_luminescent_fluid)) > 0, "the glowstick's fuel went down (flashlight.dm:911)");
        Assert.Contains(r.Heard, h => h.File == "sound/items/eatfood.ogg");
        r.AssertNoNewRuntimes();
    }

    [MetaServerFact]
    public void Bread_left_on_the_floor_looks_stale_then_gross_then_goes_moldy()
    {
        using var r = new Round(74);
        RealHeadlessWorld w = r.W;
        var slice = r.Place<obj_item_food_breadslice_plain>();
        w.Run(6 * Second); // the germs reach it after 5 s on the floor (germ_sensitive.dm:92)

        string Look()
        {
            r.Chat.Clear();
            r.Click(slice, modifiers: ClickModifiers.Shift);
            w.Run(Second / 2);
            return string.Join("\n", r.Chat);
        }

        Assert.DoesNotContain("stale", Look());
        int minutes = 0;
        foreach ((int at, string line) in new[] { (3, "looks kinda stale."), (6, "is starting to look pretty gross."), (9, "barely looks edible.") })
        {
            w.Run((at - minutes) * 60 * Second);
            minutes = at;
            string seen = Look();
            output.WriteLine($"{at} min: {seen}");
            Assert.Contains(line, seen);
        }
        w.Run(70 * Second);
        Assert.True(In(w, () => QDELETED(slice)), "ten minutes on the floor (decomposition.dm:3)");
        Assert.NotNull(In(w, () => Dm.locate<obj_item_food_breadslice_moldy>(locate(X, Y, r.Z))));
        Assert.True(r.Said("gets overtaken by mold! Gross!"), string.Join("\n", r.Chat));
        r.AssertNoNewRuntimes();
    }
}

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
/// DV760, through a real server and a headless client: a human with empty hands looks at a wrench on the floor beside her. The answer names the empty
/// hand's left click "Pick up" (the generic line, from the checks tg's pickup runs), which the Basic prompt lists on the left mouse button; she presses
/// it and the server takes the click: the wrench is in her hand. Looking at it again with the wrench held names no pickup, and an anchored wrench never
/// has one, since the click would refuse it.
/// </summary>
public class HintsCompleteGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void The_pick_up_line_the_prompt_lists_is_the_click_the_server_takes()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4601, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        const int X = 10, Y = 10;
        (obj_item_wrench wrench, obj_item_wrench bolted, obj_item_wrench spare) = In(w, () =>
        {
            for (int x = X - 1; x <= X + 1; x++)
            {
                for (int y = Y - 1; y <= Y + 1; y++)
                {
                    turf cell = locate(x, y, z);
                    foreach (obj thing in Dm.each_cast<obj>(cell).ToList())
                        qdel(thing);
                    if (cell is not turf_open_floor_iron)
                        Waiting.NoSleep(cell.ChangeTurf(typeof(turf_open_floor_iron)));
                }
            }
            foreach (obj_item item in new[] { body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
                if (item != null)
                    qdel(item);
            Waiting.NoSleep(body.forceMove(locate(X, Y, z)));
            var loose = Dm.@new<obj_item_wrench>(locate(X + 1, Y, z));
            var fixedOne = Dm.@new<obj_item_wrench>(locate(X - 1, Y, z));
            fixedOne.anchored = 1;
            return (loose, fixedOne, Dm.@new<obj_item_wrench>(locate(X, Y + 1, z)));
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        alice.Client.ContextHintsReceived += alice.Session.HintsArrived;
        ContextHintsMessage Look(obj_item item)
        {
            var target = new ClickTarget(TargetKind.Entity, item.dm_id, 0, 0, 0, 16, 16);
            int before = hints.Count;
            Assert.True(alice.Session.Hover(target, w.Now));
            w.Run(4);
            Assert.True(hints.Count > before, "the server answered the look");
            return hints.Last(h => h.TargetKind == TargetKind.Entity && h.Target == item.dm_id);
        }
        // the click's line; tg's verb Pick up (DV694) is a wheel entry, offered on an anchored item too, as BYOND's verb menu would
        static bool PickUp(ContextHintsMessage m) => m.Hints.Exists(h => h.Action == ContextHintAction.Click && h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.None && h.Label == "Pick up");

        ContextHintsMessage onFloor = Look(wrench);
        Assert.True(PickUp(onFloor), "an empty hand's click would pick the wrench up");
        Assert.Equal(new PromptLine("LMB", "Pick up"), KeyChips.Prompts(onFloor, KeyBindings.Defaults(), HintMode.Basic)[0]);
        Assert.False(PickUp(Look(bolted)), "an anchored item is not picked up, so it has no such line");

        // the key the prompt names: the left click on the wrench
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Entity, wrench.dm_id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Same(wrench, In(w, () => body.get_active_held_item()));

        Assert.False(PickUp(Look(spare)), "with the wrench in the active hand the click would use it, not pick up");
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    // DV762: a scalpel on a patient buckled to an operating table: the left click is named by tg's operation, and the click starts it; a hemostat,
    // which has nothing to do on closed skin, names none
    [Fact]
    public void A_scalpel_on_a_prepared_patient_names_the_operation_the_click_starts()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4603, TimeoutSteps = 12000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        const int X = 10, Y = 10;
        mob_living_carbon_human pat = In(w, () =>
        {
            for (int x = X; x <= X + 1; x++)
            {
                turf cell = locate(x, Y, z);
                foreach (obj thing in Dm.each_cast<obj>(cell).ToList())
                    qdel(thing);
                if (cell is not turf_open_floor_iron)
                    Waiting.NoSleep(cell.ChangeTurf(typeof(turf_open_floor_iron)));
            }
            foreach (obj_item item in new[] { body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
                if (item != null)
                    qdel(item);
            Waiting.NoSleep(body.forceMove(locate(X, Y, z)));
            return Dm.@new<mob_living_carbon_human>(Dm.@new<obj_structure_table_optable>(locate(X + 1, Y, z)).loc);
        });
        w.Run(Second);
        In(w, () => Waiting.NoSleep(((obj_structure_table_optable)Dm.each<obj_structure_table_optable>(pat.loc).First()).buckle_mob(pat, force: Dm.TRUE)));
        w.Run(Second);
        Assert.True(In(w, () => HAS_TRAIT(pat, TRAIT_READY_TO_OPERATE)), "the table's patient is ready to operate on");
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        var target = new ClickTarget(TargetKind.Entity, In(w, () => pat.dm_id), 0, 0, 0, 16, 16, AimZone.Chest);
        string LeftClick<T>() where T : obj_item
        {
            In(w, () =>
            {
                if (body.get_active_held_item() is obj_item old)
                    qdel(old);
                return Waiting.NoSleep(body.put_in_active_hand(Dm.@new<T>(body.loc)));
            });
            // a look away and back: the client asks again only when the target changes
            Assert.True(alice.Session.Hover(new ClickTarget(TargetKind.Turf, 0, X, Y + 1, z, 16, 16), w.Now));
            w.Run(4);
            int before = hints.Count;
            Assert.True(alice.Session.Hover(target, w.Now));
            w.Run(4);
            Assert.True(hints.Count > before, "the server answered the look");
            return hints.Last().Hints.Where(h => h.Action == ContextHintAction.Click && h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.None).Select(h => h.Label).FirstOrDefault();
        }

        Assert.Null(LeftClick<obj_item_hemostat>());
        string step = LeftClick<obj_item_scalpel>();
        Assert.False(string.IsNullOrEmpty(step), "the scalpel's click is named");
        Assert.Equal(In(w, () => HintExtras.SurgeryLabel(body, pat)), step);
        obj_item_bodypart chest = In(w, () => pat.get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart);
        Assert.True(alice.Session.Click(target, ClickButton.Left, ClickModifiers.None));
        w.Run(3 * Second);
        Assert.True(In(w, () => LIMB_HAS_SURGERY_STATE(chest, SURGERY_SKIN_CUT)), "the click the hint names made the incision");
    }

    // DV761: a medkit's in-hand use does nothing (its storage's quick empty is off), so the strip names none; a box's folds it, so it keeps its "Use"
    [Fact]
    public void The_strip_names_no_in_hand_use_for_a_medkit()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4602, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        string HeldUse(Func<obj_item> make) => In(w, () =>
        {
            if (body.get_active_held_item() is obj_item old)
                qdel(old);
            obj_item item = make();
            Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_active_hand(item))));
            return HintExtras.Held(body).Use;
        });
        Assert.Null(HeldUse(() => Dm.@new<obj_item_storage_medkit_surgery>(body.loc)));
        Assert.NotNull(HeldUse(() => Dm.@new<obj_item_storage_box>(body.loc)));
        // DV723: the use in hand eats held food, so the strip names it
        Assert.Equal("Eat", HeldUse(() => Dm.@new<obj_item_food_grown_potato>(body.loc)));
    }
}

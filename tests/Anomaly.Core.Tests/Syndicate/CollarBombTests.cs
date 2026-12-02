using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Syndicate;

/// <summary>
/// The collar bomb (neck/collar_bomb.dm, wires/collar_bomb.dm) in a toy room: its box pairs it with its big yellow button; locked on a
/// neck it cannot be taken off and its wearer cannot reach its wire; the button counts five seconds down and the collar takes its
/// wearer's head off; a collar off a neck is a dud; a signaler on its wire sets it off too, and an EMP does not.
/// </summary>
public class CollarBombTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.In(() => ((area)get_area(bob)).requires_power = FALSE);
        r.Step(Second);
        return (r, feed, bob);
    }

    private static (obj_item_clothing_neck_collar_bomb Collar, obj_item_collar_bomb_button Button) Box(AudioRoom r, atom where) => r.In(() =>
    {
        var box = Dm.@new<obj_item_storage_box_collar_bomb>(where);
        return (Dm.each<obj_item_clothing_neck_collar_bomb>(box.contents).Single(), Dm.each<obj_item_collar_bomb_button>(box.contents).Single());
    });

    private static void Wear(AudioRoom r, mob_living_carbon_human who, obj_item_clothing_neck_collar_bomb collar)
    {
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(who.equip_to_slot_if_possible(collar, ITEM_SLOT_NECK, disable_warning: TRUE, bypass_equip_delay_self: TRUE)))));
        r.Step(2);
    }

    [Fact]
    public void TheTypesAreLive()
    {
        foreach (Type type in new[] { typeof(obj_item_clothing_neck_collar_bomb), typeof(obj_item_collar_bomb_button), typeof(datum_wires_collar_bomb) })
            Assert.False(Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false), type.Name + " is inert");
    }

    [Fact]
    public void The_button_counts_down_and_the_collar_takes_its_wearers_head_off()
    {
        var (r, feed, bob) = Room(17109);
        mob_living_carbon_human alice = r.Dummy(5, 4);
        r.Step(2);
        var (collar, button) = Box(r, bob.loc);
        Assert.Same(button, r.In(() => collar.button));
        Assert.Same(collar, r.In(() => button.collar));
        Assert.IsType<datum_wires_collar_bomb>(r.In(() => collar.wires));

        // off a neck it shows its wire panel; on one it sticks and its wearer cannot reach the wire
        string look = r.In(() => string.Join(" ", Dm.each(Waiting.NoSleep(collar.examine(bob)) as DmList).Select(Dm.str)));
        Assert.Contains("panel that could be interacted with", look);
        Wear(r, alice, collar);
        Assert.Same(collar, r.In(() => alice.get_item_by_slot(ITEM_SLOT_NECK)));
        Assert.True(r.In(() => HAS_TRAIT(collar, TRAIT_NODROP)), "the collar is locked on");
        Assert.False(r.In(() => collar.wires.interactable(alice)), "the wearer cannot reach the wire");
        Assert.True(r.In(() => collar.wires.interactable(bob)), "someone else can");

        // the button: a heavy trigger, then five seconds
        r.In(() => Waiting.NoSleep(bob.put_in_active_hand(button)));
        r.Command(() => Waiting.Detach(button.attack_self(bob)));
        r.Step(2 * Second);
        Assert.True(feed.Any("balloon: pushing the button..."), "pushing");
        Assert.True(r.In(() => Dm.truthy(collar.active)), "the countdown runs");
        Assert.True(feed.Any("balloon: 5"), "the countdown's first second");
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/items/timer.ogg");
        Assert.NotNull(r.In(() => alice.get_bodypart(BODY_ZONE_HEAD)));

        r.Step(6 * Second);
        Assert.Null(r.In(() => alice.get_bodypart(BODY_ZONE_HEAD)));
        Assert.True(r.In(() => QDELETED(collar)), "the collar is spent");
        Assert.Null(r.In(() => button.collar));
        // (the toy room is dark: its witnesses hear the boom rather than see it)
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/effects/snap.ogg");
        Assert.Contains(r.Sounds.Heard, h => h.File != null && h.File.Contains("explosion", StringComparison.Ordinal));
        Assert.Equal(DEAD, r.In(() => alice.stat));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_collar_off_a_neck_is_a_dud_and_a_signaler_on_its_wire_sets_it_off()
    {
        var (r, feed, bob) = Room(17110);
        var (collar, _) = Box(r, bob.loc);
        r.In(() => Waiting.NoSleep(collar.forceMove(locate(5, 4, 1))));

        // an EMP does not pulse it
        r.In(() => Waiting.NoSleep(collar.wires.emp_pulse()));
        Assert.False(r.In(() => Dm.truthy(collar.active)), "no countdown from an EMP");

        // a signaler attached to its one wire: signalled, it starts the countdown; nobody wears it, so it is a dud
        var signaler = r.In(() => Dm.@new<obj_item_assembly_signaler>(bob.loc));
        r.In(() =>
        {
            object color = collar.wires.colors[1];
            Waiting.NoSleep(collar.wires.attach_assembly(color, signaler));
        });
        r.In(() => Waiting.NoSleep(collar.wires.pulse_assembly(signaler)));
        r.Step(2);
        Assert.True(r.In(() => Dm.truthy(collar.active)), "the signaler started it");
        r.Step(6 * Second);
        Assert.True(feed.Any("balloon: dud..."), "a dud");
        Assert.False(r.In(() => Dm.truthy(collar.active)));
        Assert.False(r.In(() => QDELETED(collar)), "a dud stays");
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/effects/snap.ogg");
        r.AssertNoRuntimes();
    }
}

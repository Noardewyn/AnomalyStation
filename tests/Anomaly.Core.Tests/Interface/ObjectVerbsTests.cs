using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// tg's object verbs (GAME_VERB_SRC, and an obj's plain GAME_VERB with BYOND's default <c>set src in usr</c>): the radial lists the verbs a
/// player could use on the thing where it is, and its pick runs the verb through SSverbs as BYOND's right-click menu does; the same verbs
/// run as typed commands by name. Flip cap (soft_caps.dm:24), Rename photo (photo.dm:115), Invert Pipe (construction.dm:220), Spin
/// Chamber (revolver.dm:60, which a revolver without a cylinder drops from its verbs), Empty Spray Bottle (spray.dm:144, its
/// confirmation), Toggle Open (closets.dm:1066), Move To Top (items.dm:404) and Pick up (items.dm:823).
/// </summary>
public class ObjectVerbsTests
{
    private const int Second = 20;

    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(12, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(5, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    private static T Held<T>(AudioRoom r, mob_living_carbon_human bob) where T : obj_item => r.In(() =>
    {
        T thing = Dm.@new<T>(bob.loc as atom);
        Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_hands(thing))));
        return thing;
    });

    private static string[] Verbs(AudioRoom r, mob user, atom target) =>
        r.In(() => RadialExtras.Of(user, target).Where(e => e.Kind == RadialExtra.Verb).Select(e => e.Label).ToArray());

    private static void Pick(AudioRoom r, mob_living_carbon_human bob, atom target, string label)
    {
        Assert.Contains(label, Verbs(r, bob, target));
        r.Command(() => RadialExtras.Pick(bob.client, target, label));
        r.Step(2);
    }

    // the answer to tg's input window of that interface the player has open
    private static void Answer(AudioRoom r, mob who, string iface, string act, DmList payload)
    {
        r.Step(2);
        var open = r.In(() => Dm.each_cast<datum_tgui>(who.tgui_open_uis).Select(u => Dm.str(u.@interface)).ToList());
        Assert.True(open.Contains(iface), "no " + iface + " open; open: " + string.Join(", ", open));
        string window = r.In(() => Dm.str(Dm.each_cast<datum_tgui>(who.tgui_open_uis).Last(u => Dm.str(u.@interface) == iface).window.id));
        r.Command(() => ClientSeam.TguiMessage(who.client, window, act, payload));
        r.Step(4);
    }

    [Fact]
    public void FlipCapFlipsAHeldCapFromTheRadialAndAsATypedCommand()
    {
        var (r, bob) = Room(19060);
        var cap = Held<obj_item_clothing_head_soft>(r, bob);
        string plain = r.In(() => cap.icon_state);
        Pick(r, bob, cap, "Flip cap");
        Assert.True(r.In(() => Dm.truthy(cap.flipped)));
        Assert.Equal(plain + "_flipped", r.In(() => cap.icon_state));
        // the command line runs the verb of a thing in the mob by its name (BYOND's command, dashes for spaces)
        r.Command(() => ClientSeam.RunVerb(bob.client, "flip-cap"));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(cap.flipped)));
        Assert.Equal(plain, r.In(() => cap.icon_state));
        // a cap on the floor is not in his inventory: BYOND's default `src in usr` leaves it out
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(cap)));
        Assert.DoesNotContain("Flip cap", Verbs(r, bob, cap));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void RenamePhotoLabelsAHeldPhotoThroughTheTextPrompt()
    {
        var (r, bob) = Room(19061);
        var photo = Held<obj_item_photo>(r, bob);
        Pick(r, bob, photo, "Rename photo");
        Answer(r, bob, "TextInputModal", "act/submit", Dm.list(Dm.kv("entry", "Holiday")));
        Assert.Equal("photo- 'Holiday'", r.In(() => photo.name));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void InvertPipeTurnsAFittingBesideHim()
    {
        var (r, bob) = Room(19062);
        var pipe = r.In(() => Dm.@new<obj_item_pipe_binary>(locate(6, 4, 1), typeof(obj_machinery_atmospherics_components_binary_pump), NORTH));
        Assert.Equal(NORTH, r.In(() => Dm.num(pipe.dir)));
        Pick(r, bob, pipe, "Invert Pipe");
        Assert.Equal(SOUTH, r.In(() => Dm.num(pipe.dir)));
        // two tiles away is out of view(1)
        r.In(() => Waiting.NoSleep(pipe.forceMove(locate(7, 4, 1))));
        Assert.DoesNotContain("Invert Pipe", Verbs(r, bob, pipe));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void SpinChamberSpinsARevolverAndOneWithoutACylinderLosesTheVerb()
    {
        var (r, bob) = Room(19063);
        var revolver = Held<obj_item_gun_ballistic_revolver>(r, bob);
        Pick(r, bob, revolver, "Spin Chamber");
        Assert.True(r.In(() => revolver.recent_spin > world.time), "the chamber was spun");

        var empty = Held<obj_item_gun_ballistic_revolver>(r, bob);
        r.In(() => empty.magazine = null);
        Pick(r, bob, empty, "Spin Chamber");
        // verbs -= /obj/item/gun/ballistic/revolver/verb/spin: that revolver no longer offers it, the other one still does
        Assert.DoesNotContain("Spin Chamber", Verbs(r, bob, empty));
        Assert.Contains("Spin Chamber", Verbs(r, bob, revolver));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void EmptySprayBottleAsksFirstThenPoursItOut()
    {
        var (r, bob) = Room(19064);
        var spray = Held<obj_item_reagent_containers_spray>(r, bob);
        r.In(() => Waiting.NoSleep(((datum_reagents)spray.reagents).add_reagent(typeof(datum_reagent_water), 20)));
        Pick(r, bob, spray, "Empty Spray Bottle");
        Answer(r, bob, "AlertModal", "act/choose", Dm.list(Dm.kv("choice", "No")));
        Assert.Equal(20f, r.In(() => Dm.num(((datum_reagents)spray.reagents).total_volume)));
        Pick(r, bob, spray, "Empty Spray Bottle");
        Answer(r, bob, "AlertModal", "act/choose", Dm.list(Dm.kv("choice", "Yes")));
        Assert.Equal(0f, r.In(() => Dm.num(((datum_reagents)spray.reagents).total_volume)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ToggleOpenOpensAClosetBesideHim()
    {
        var (r, bob) = Room(19065);
        var closet = r.In(() => Dm.@new<obj_structure_closet>(locate(6, 4, 1)));
        Assert.False(r.In(() => Dm.truthy(closet.opened)));
        Pick(r, bob, closet, "Toggle Open");
        Assert.True(r.In(() => Dm.truthy(closet.opened)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void PickUpAndMoveToTopActOnAnItemBesideHim()
    {
        var (r, bob) = Room(19066);
        var under = r.In(() => Dm.@new<obj_item_crowbar>(locate(6, 4, 1)));
        var top = r.In(() => Dm.@new<obj_item_wrench>(locate(6, 4, 1)));
        // oview(1): not his own inventory
        Assert.DoesNotContain("Move To Top", Verbs(r, bob, Held<obj_item_screwdriver>(r, bob)));
        Pick(r, bob, under, "Move To Top");
        var turf = r.In(() => locate(6, 4, 1) as turf);
        Assert.Equal(new object[] { top, under }, r.In(() => Dm.each(turf.contents).OfType<obj_item>().ToArray()));
        r.In(() => bob.swap_hand());
        Pick(r, bob, top, "Pick up");
        Assert.Equal(top, r.In(() => bob.get_active_held_item()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ToggleMagbootsTogglesTheMagPulseOfHeldMagboots()
    {
        var (r, bob) = Room(19076);
        var boots = Held<obj_item_clothing_shoes_magboots>(r, bob);
        Pick(r, bob, boots, "Toggle Magboots");
        Assert.True(r.In(() => Dm.truthy(boots.magpulse)));
        r.Command(() => ClientSeam.RunVerb(bob.client, "toggle-magboots"));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(boots.magpulse)));
        r.AssertNoRuntimes();
    }
}

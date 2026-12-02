using System;
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using Xunit;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>A radio device that keeps the last signal it heard.</summary>
[DmPath("/obj/test_support_signal_listener")]
public class obj_test_support_signal_listener : obj
{
    public datum_signal Last;

    public override object receive_signal(datum_signal signal = null)
    {
        Last = signal;
        return null;
    }
}

/// <summary>
/// The virtual domains' terrain and props (the plastitanium windows, the jungle rock, the Syndicate hull, the wasteland dirt, the
/// claw hammer, the old computer, the broken television, the tomato smudge, the damaged window helper, the signposts with the way
/// home, the meateor's fluff and beady eyes), the escape shuttle's barmaid and her area-based godmode, the polar bear's cell line,
/// and the status display alerts posted from a virtual speaker.
/// </summary>
public class DomainPropsLeftoverTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(15, 11, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        return (r, feed, bob);
    }

    // an act in the newest window of that interface the player has open (the alert's AlertModal)
    private static void Act(AudioRoom r, mob who, string iface, string action, string key, object value)
    {
        r.Step(2);
        var open = r.In(() => Dm.each_cast<datum_tgui>(who.tgui_open_uis).Select(u => Dm.str(u.@interface)).ToList());
        Assert.True(open.Contains(iface), "no " + iface + " open; open: " + string.Join(", ", open));
        string window = r.In(() => Dm.str(Dm.each_cast<datum_tgui>(who.tgui_open_uis).Last(u => Dm.str(u.@interface) == iface).window.id));
        r.Command(() => ClientSeam.TguiMessage(who.client, window, "act/" + action, Dm.list(Dm.kv(key, value))));
        r.Step(4);
    }

    [Fact]
    public void TheStatusDisplayAlertsArePostedFromAVirtualSpeaker()
    {
        var (r, _, _) = Room(17026);
        var listener = r.In(() =>
        {
            var made = Dm.@new<obj_test_support_signal_listener>(locate(10, 8, 1));
            SSradio.add_object(made, FREQ_STATUS_DISPLAYS);
            return made;
        });

        r.In(() => send_status_display_alert("biohazard"));
        r.In(() =>
        {
            Assert.IsType<atom_movable_virtualspeaker>(listener.Last.source);
            Assert.Equal("alert", listener.Last.data["command"]);
            Assert.Equal("biohazard", listener.Last.data["picture_state"]);
        });

        r.In(() => clear_status_display_emergency("biohazard"));
        r.In(() =>
        {
            Assert.IsType<atom_movable_virtualspeaker>(listener.Last.source);
            Assert.Equal("clear_emergency", listener.Last.data["command"]);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ABiopsyOfAPolarBearTakesTheBearsCellLine()
    {
        var (r, _, bob) = Room(17027);
        var bear = r.In(() => Dm.@new<mob_living_basic_mining_polarbear>(locate(5, 4, 1)));
        r.In(() =>
        {
            qdel(bear.ai_controller as datum); // a still bear: the biopsy takes three seconds beside it
            ADD_TRAIT(bear, TRAIT_IMMOBILIZED, "test");
        });
        r.Step(Second);
        var tool = r.In(() =>
        {
            var made = Dm.@new<obj_item_biopsy_tool>(bob.loc);
            Waiting.NoSleep(bob.put_in_active_hand(made));
            return made;
        });
        r.Step(1);
        Click(r, bob, bear);
        r.Step(4 * Second);
        r.In(() =>
        {
            var swabbing = tool.GetComponent(typeof(datum_component_swabbing)) as datum_component_swabbing;
            var sample = Dm.each<datum_biological_sample>(swabbing.swabbed_items).Single();
            Assert.Contains(Dm.each<object>(sample.micro_organisms), m => m is datum_micro_organism_cell_line_bear);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheBarmaidIsInvulnerableOnlyAboardTheEscapeShuttle()
    {
        var (r, _, _) = Room(17028);
        r.In(() =>
        {
            var escape = GLOB.areas_by_type[typeof(area_shuttle_escape)] as area ?? Dm.@new<area_shuttle_escape>();
            set_turf_to_area(locate(10, 8, 1), escape);
        });

        var maid = r.In(() => Dm.@new<mob_living_basic_alien_maid_barmaid>(locate(12, 8, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.False(HAS_TRAIT(maid, TRAIT_GODMODE), "no godmode outside the shuttle");
            // the captain's access, the CentCom bar's, on a card she cannot drop
            Assert.True(Dm.@in(ACCESS_CENT_BAR, maid.access_card.access));
            Assert.True(Dm.@in(ACCESS_CAPTAIN, maid.access_card.access));
            Assert.True(HAS_TRAIT(maid.access_card, TRAIT_NODROP));
        });

        r.In(() => Waiting.NoSleep(maid.forceMove(locate(10, 8, 1))));
        r.Step(2);
        Assert.True(r.In(() => HAS_TRAIT(maid, TRAIT_GODMODE)), "godmode aboard the escape shuttle");

        r.In(() => Waiting.NoSleep(maid.forceMove(locate(12, 8, 1))));
        r.Step(2);
        Assert.False(r.In(() => HAS_TRAIT(maid, TRAIT_GODMODE)), "the godmode ends when she leaves");

        r.In(() => qdel(maid));
        r.Step(2);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSalvationSignpostAsksAndSendsAVisitorAway()
    {
        var (r, feed, bob) = Room(17029);
        // a few station floors with air to land on (the toy room's own floor is not a /turf/open/floor)
        r.In(() =>
        {
            for (int x = 6; x <= 12; x++)
                Waiting.NoSleep(locate(x, 9, 1).ChangeTurf(typeof(turf_open_floor_iron)));
        });
        var salvation = r.In(() => Dm.@new<obj_structure_signpost_salvation>(locate(10, 8, 1)));
        r.Step(2);
        Assert.NotNull(r.In(() => salvation.GetComponent(typeof(datum_component_houlihan_teleport))));
        // a plain signpost lights its tile and offers nothing
        var plain = r.In(() => Dm.@new<obj_structure_signpost>(locate(5, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.Equal(2f, Dm.num(plain.light_range));
            Assert.Null(plain.GetComponent(typeof(datum_component_houlihan_teleport)));
            // the way home leads to this room's level
            Waiting.NoSleep(plain.AddComponent(typeof(datum_component_houlihan_teleport), "Travel?", Dm.list(1)));
        });

        turf before = r.In(() => get_turf(bob));
        Click(r, bob, plain);
        Act(r, bob, "AlertModal", "choose", "choice", "Yes");
        r.Step(Second);
        Assert.True(!ReferenceEquals(before, r.In(() => get_turf(bob))), string.Join(" / ", feed.Chat.Select(c => c.Html)));
        Assert.True(feed.Any("You blink and find yourself in"), "the visitor is told where they are");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheMeateorsEyesGlowAndItsFluffBleedsWhenBroken()
    {
        var (r, _, _) = Room(17030);
        var eye = r.In(() => Dm.@new<obj_structure_meateor_fluff_eyeball>(locate(10, 8, 1)));
        var eggs = r.In(() => Dm.@new<obj_structure_meateor_fluff_abandoned_headcrab_egg>(locate(11, 8, 1)));
        var pod = r.In(() => Dm.@new<obj_structure_meateor_fluff_flesh_pod_open>(locate(12, 8, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(Dm.@in(eye, GLOB.meteor_eyeballs));
            Assert.Equal(4f, Dm.num(eye.light_range));
            Assert.Equal(COLOR_VERY_SOFT_YELLOW, eye.light_color);
            Assert.NotNull(eggs.GetComponent(typeof(datum_component_bloody_spreader)));
        });

        r.In(() => Waiting.NoSleep(eggs.take_damage(100)));
        r.In(() => Waiting.NoSleep(pod.take_damage(100)));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(QDELETED(eggs));
            Assert.NotNull(Dm.locate<obj_effect_decal_cleanable_blood_xeno>(locate(11, 8, 1)));
            Assert.True(QDELETED(pod));
        });

        r.In(() => qdel(eye));
        r.Step(2);
        Assert.False(r.In(() => Dm.@in(eye, GLOB.meteor_eyeballs)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheDomainsTerrainAndPropsKeepTgsLooksAndRules()
    {
        var (r, _, _) = Room(17031);
        var glass = r.In(() => Waiting.NoSleep(locate(10, 8, 1).ChangeTurf(typeof(turf_closed_indestructible_opsglass))) as turf);
        var hull = r.In(() => Waiting.NoSleep(locate(11, 8, 1).ChangeTurf(typeof(turf_closed_wall_r_wall_plastitanium_syndicate))) as turf_closed_wall);
        var dirt = r.In(() => Waiting.NoSleep(locate(13, 8, 1).ChangeTurf(typeof(turf_open_misc_dirt_jungle_wasteland))) as turf_open);
        r.Step(2);
        r.In(() =>
        {
            // the window shows a grille and plating under its glass
            var under = Dm.each<object>(glass.underlays).Select(u => (u as IDmAppearance)?.icon_state).ToList();
            Assert.Contains("grille", under);
            Assert.Contains("plating", under);
            // the Syndicate hull refuses the RCD
            Assert.Equal(FALSE, hull.rcd_vals(null, null));
            // the jungle's rock is mostly iron (a placed random rock may already have turned into its ore)
            Assert.Equal(40f, Dm.num(new turf_closed_mineral_random_jungle().mineral_chances()[typeof(obj_item_stack_ore_iron)]));
            dirt.break_tile();
            Assert.Equal("wasteland0", dirt.icon_state);
        });

        var computer = r.In(() => Dm.@new<obj_machinery_computer_old>(locate(10, 6, 1)));
        var tv = r.In(() => Dm.@new<obj_structure_showcase_machinery_tv_broken>(locate(11, 6, 1)));
        var smudge = r.In(() => Dm.@new<obj_effect_decal_cleanable_food_tomato_smudge>(locate(12, 6, 1)));
        var window = r.In(() => Dm.@new<obj_structure_window>(locate(13, 6, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.Contains(computer.icon_keyboard, new[] { "generic_key", "med_key" });
            Assert.Contains(computer.icon_screen, new[] { "generic", "comm_monitor", "comm_logs" });
            Assert.Contains(Dm.each<object>(tv.overlays), o => (o as string ?? (o as IDmAppearance)?.icon_state) == "television_broken");
            Assert.Equal(TRUE, smudge.can_bloodcrawl_in());
            // the damaged window helper cracks the window under it by a quarter to most of its integrity
            var helper = Dm.@new<obj_effect_mapping_helpers_damaged_window>(locate(13, 6, 1)); // outside mapload it deletes itself
            float max = Dm.num(window.max_integrity);
            helper.payload(window);
            float left = Dm.num(window.get_integrity());
            Assert.InRange(left, max * 0.15f - 1, max * 0.75f + 1);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void EveryNewlyLiveTypeIsCreatedAndDeleted()
    {
        var (r, _, _) = Room(17032);
        Type[] things =
        {
            typeof(obj_item_crowbar_hammer), typeof(obj_machinery_computer_old), typeof(obj_structure_showcase_machinery_tv_broken),
            typeof(obj_effect_decal_cleanable_food_tomato_smudge), typeof(obj_structure_signpost), typeof(obj_structure_signpost_salvation),
            typeof(obj_structure_signpost_void), typeof(obj_structure_meateor_fluff), typeof(obj_structure_meateor_fluff_eyeball),
            typeof(obj_structure_meateor_fluff_flesh_pod_open), typeof(obj_structure_meateor_fluff_abandoned_headcrab_egg),
            typeof(mob_living_basic_alien_maid_barmaid), typeof(obj_structure_sign_poster_contraband_blood_geometer),
        };
        Type[] turfs =
        {
            typeof(turf_closed_indestructible_opsglass), typeof(turf_closed_mineral_random_jungle), typeof(turf_closed_mineral_random_jungle_space_safe),
            typeof(turf_closed_wall_r_wall_plastitanium_syndicate), typeof(turf_closed_wall_r_wall_plastitanium_syndicate_nodiagonal),
            typeof(turf_closed_wall_r_wall_plastitanium_syndicate_overspace), typeof(turf_open_misc_dirt_jungle_wasteland),
        };
        foreach (Type type in things.Concat(turfs).Append(typeof(datum_component_houlihan_teleport)).Append(typeof(datum_component_area_based_godmode))
            .Append(typeof(obj_effect_mapping_helpers_damaged_window)))
            Assert.False(Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false), type.Name + " is inert");
        foreach (Type type in things)
        {
            var thing = r.In(() => Dm.@new(type, locate(10, 8, 1)) as datum);
            r.Step(2);
            r.In(() => qdel(thing));
            r.Step(2);
        }
        foreach (Type type in turfs)
        {
            r.In(() => Waiting.NoSleep(locate(12, 8, 1).ChangeTurf(type)));
            r.Step(2);
        }
        r.In(() => Waiting.NoSleep(locate(12, 8, 1).ChangeTurf(typeof(turf_open_floor_iron))));
        r.Step(2);
        r.AssertNoRuntimes();
    }
}

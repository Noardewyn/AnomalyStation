using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tests.Tg;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Minimap;

/// <summary>
/// tg's minimap blips (code/modules/minimap/_minimap.dm, minimap_tracking_blip.dm) and the tactical map implant (implant_tacmap.dm):
/// a blip per tag and atom, gone with its atom; the implant's own blip and action, and the tags its display shows; the leader's drawing
/// trait; the syndicate turret's firing state; the blips near a tile; the world's cache of a level's minimap.
/// </summary>
public class MinimapBlipTests
{
    private const int Second = 20;

    private static (AudioRoom R, mob_living_carbon_human Bob, mob_living_carbon_human Alice) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        mob_living_carbon_human alice = r.Join(6, 4, "Alice");
        r.Step(Second);
        return (r, bob, alice);
    }

    private static T Implant<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item_implant
    {
        T imp = r.In(() => Dm.@new<T>(who.loc));
        Assert.True(Dm.truthy(r.In(() => Waiting.NoSleep(imp.implant(who, who, TRUE)))), typeof(T).Name + " did not implant");
        r.Step(Second / 2); // the wearer's blip comes 0.1 seconds later (implant_tacmap.dm:21)
        return imp;
    }

    private static List<atom_movable_screen_minimap_element_blip> Tagged(AudioRoom r, string tag)
        => r.In(() => Dm.each_cast<atom_movable_screen_minimap_element_blip>(GLOB.minimap_blip_tags[tag]).ToList());

    [Fact]
    public void TheTypesAreLive()
    {
        foreach (Type type in new[]
        {
            typeof(obj_item_implant_tacmap), typeof(obj_item_implant_tacmap_nuclear), typeof(obj_item_implant_tacmap_nuclear_leader),
            typeof(obj_item_implant_tacmap_nuclear_offbase), typeof(obj_item_implant_tacmap_nuclear_cayenne), typeof(obj_item_implanter_tacmap),
            typeof(atom_movable_screen_minimap_element), typeof(atom_movable_screen_minimap_element_blip),
        })
            Assert.False(Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false), type.Name + " is inert");
    }

    [Fact]
    public void ABlipTracksItsAtomByTagAndGoesWithIt()
    {
        (AudioRoom r, mob_living_carbon_human bob, _) = Room(19221);
        obj_item_crowbar bar = r.In(() => Dm.@new<obj_item_crowbar>(locate(5, 5, 1)));
        r.In(() => add_minimap_blip(bar, MINIMAP_BOMB_BLIP, "nuke_off", Dm.resource("icons/ui_icons/minimap/map_blips_large.dmi"), TRUE));

        atom_movable_screen_minimap_element_blip blip = Assert.Single(Tagged(r, MINIMAP_BOMB_BLIP));
        Assert.Same(bar, blip.track_target);
        Assert.Same(blip, r.In(() => get_minimap_blip(MINIMAP_BOMB_BLIP, bar)));
        Assert.Null(r.In(() => get_minimap_blip(MINIMAP_NUKEDISK_BLIP, bar)));
        Assert.Equal((MINIMAP_BOMB_BLIP, "nuke_off", 1f, r.In(() => bar.name)), (blip.blip_tag, blip.icon_state, blip.large, blip.name));
        Assert.Equal(1, r.In(() => get_minimap_blips_in_area(MINIMAP_BOMB_BLIP, locate(7, 5, 1), 2).Count));
        Assert.Equal(0, r.In(() => get_minimap_blips_in_area(MINIMAP_BOMB_BLIP, locate(8, 5, 1), 2).Count));

        r.In(() => qdel(bar));
        r.Step(2);
        Assert.Empty(Tagged(r, MINIMAP_BOMB_BLIP));
        Assert.True(r.In(() => QDELETED(blip)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheOperativesImplantGivesItsWearerABlipAndTheNuclearDisplaysTags()
    {
        (AudioRoom r, mob_living_carbon_human bob, mob_living_carbon_human alice) = Room(19222);
        obj_item_implant_tacmap_nuclear implant = Implant<obj_item_implant_tacmap_nuclear>(r, bob);

        atom_movable_screen_minimap_element_blip own = Assert.Single(Tagged(r, MINIMAP_NUKEOP_BLIP));
        Assert.Same(bob, own.track_target);
        Assert.Equal("syndicate", own.icon_state);
        Assert.Contains(r.In(() => Dm.each(bob.actions).ToList()), a => a is datum_action_minimap_nuclear);
        Assert.Equal(
            [MINIMAP_BOMB_BLIP, MINIMAP_NUKEDISK_BLIP, MINIMAP_NUKEOP_BLIP, MINIMAP_NUKEOP_BORG_BLIP, MINIMAP_SYNDICATE_MECH_BLIP, MINIMAP_SYNDIE_TURRET_BLIP, MINIMAP_LADDER_BLIP, MINIMAP_STAIR_BLIP],
            MinimapSeam.BlipTagsOf(r.World, bob));
        Assert.Empty(MinimapSeam.BlipTagsOf(r.World, alice));

        MinimapBlipView seen = Assert.Single(MinimapSeam.BlipsOn(r.World, MinimapSeam.BlipTagsOf(r.World, bob), 1, 100));
        Assert.Equal(new MinimapBlipView(4, 4, "icons/ui_icons/minimap/map_blips.dmi", "syndicate", false, r.In(() => bob.name)), seen);
        Assert.Empty(MinimapSeam.BlipsOn(r.World, MinimapSeam.BlipTagsOf(r.World, bob), 2, 100));

        // death refreshes the blip (COMSIG_MOB_STATCHANGE): still one, as tg removes the old before it adds the new
        r.In(() => Waiting.NoSleep(bob.death()));
        r.Step(2);
        Assert.Single(Tagged(r, MINIMAP_NUKEOP_BLIP));

        r.In(() => Waiting.NoSleep(implant.removed(bob)));
        r.Step(2);
        Assert.Empty(Tagged(r, MINIMAP_NUKEOP_BLIP));
        Assert.DoesNotContain(r.In(() => Dm.each(bob.actions).ToList()), a => a is datum_action_minimap);
        Assert.Empty(MinimapSeam.BlipTagsOf(r.World, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheLeadersImplantLetsItsWearerDrawOnTheTable()
    {
        (AudioRoom r, mob_living_carbon_human bob, _) = Room(19223);
        obj_item_implant_tacmap_nuclear_leader implant = Implant<obj_item_implant_tacmap_nuclear_leader>(r, bob);
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_MINIMAP_TABLE_DRAW)));
        Assert.Equal("syndicate_leader", Assert.Single(Tagged(r, MINIMAP_NUKEOP_BLIP)).icon_state);
        datum_action_minimap action = r.In(() => Dm.locate<datum_action_minimap>(implant.actions));
        Assert.Equal(1f, action.can_draw); // tg lets the leader draw on the personal map too (implant_tacmap.dm:89)

        r.In(() => Waiting.NoSleep(implant.removed(bob)));
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_MINIMAP_TABLE_DRAW)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSyndicateTurretsBlipShowsItFiring()
    {
        (AudioRoom r, _, _) = Room(19224);
        obj_machinery_porta_turret_syndicate turret = r.In(() => Dm.@new<obj_machinery_porta_turret_syndicate>(locate(8, 6, 1)));
        atom_movable_screen_minimap_element_blip blip = Assert.Single(Tagged(r, MINIMAP_SYNDIE_TURRET_BLIP));
        Assert.Equal("sentry_passive", blip.icon_state);
        r.In(() => turret.update_turret_minimap_icon("sentry_firing"));
        Assert.Equal("sentry_firing", blip.icon_state);
    }

    [Fact]
    public void ALevelsMinimapIsMadeOnceAndKept()
    {
        TgToyRoom r = TgToyRoom.Create(seed: 19225);
        r.In(() => SSmapping.z_list = Dm.list(Dm.@new<datum_space_level>(1, "Toy room", Dm.list())));
        datum_minimap first = r.In(() => Waiting.NoSleep(get_minimap_for_z(1)));
        Assert.NotNull(first);
        Assert.Equal(1f, Dm.num(first.z));
        Assert.Same(first, r.In(() => Waiting.NoSleep(get_minimap_for_z(1))));
        Assert.Empty(r.RuntimeText);
    }
}

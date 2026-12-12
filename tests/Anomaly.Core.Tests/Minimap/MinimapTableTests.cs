using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Minimap;

/// <summary>
/// The reconnaissance platform (minimap_table.dm): a touch plays the hologram's startup and opens the station's minimap display for the
/// toucher 5.1 seconds later, its light pulses and its hologram stands over it while it projects; its viewers see the operatives' blips
/// and share their drawing, and only a drawer (the leader's implant) gets the pens; the window's close, a second touch or a walk out of
/// range hides it, and ten seconds after the last viewer goes the hologram closes.
/// </summary>
public class MinimapTableTests
{
    private const int Second = 20;
    private const int Startup = 51 * 2 + 2; // animation_duration 5.1 s, in 50 ms ticks, and a margin

    private static (AudioRoom R, obj_machinery_minimap_table Table) Room(ulong seed)
    {
        var r = new AudioRoom(15, 9, seed: seed);
        r.In(() =>
        {
            if (!Dm.truthy(length(SSmapping.z_list)))
                SSmapping.z_list = Dm.list(Dm.@new<datum_space_level>(1, "Toy room", Dm.list()));
            SSmapping.z_trait_levels[ZTRAIT_STATION] = Dm.list(1f); // the table shows the station's highest level (resolve_target_z)
        });
        obj_machinery_minimap_table table = r.In(() => Dm.@new<obj_machinery_minimap_table>(locate(7, 4, 1)));
        r.Step(Second);
        Assert.NotNull(r.In(() => table.minimap)); // post_machine_initialize's set_minimap
        Assert.True(r.In(() => Dm.truthy(table.is_operational)), "the table is not operational");
        return (r, table);
    }

    private static mob_living_carbon_human Operative<T>(AudioRoom r, int x, int y, string key) where T : obj_item_implant_tacmap
    {
        mob_living_carbon_human who = r.Join(x, y, key);
        r.Step(2);
        T imp = r.In(() => Dm.@new<T>(who.loc));
        Assert.True(Dm.truthy(r.In(() => Waiting.NoSleep(imp.implant(who, who, TRUE)))), typeof(T).Name + " did not implant");
        r.Step(2);
        return who;
    }

    private static void Touch(AudioRoom r, obj_machinery_minimap_table table, mob who)
    {
        r.In(() => Waiting.Detach(table.interact(who)));
        r.Step(2);
    }

    private static void Input(AudioRoom r, mob who, MinimapInputKind kind, int x = 0, int y = 0)
    {
        r.In(() => MinimapSeam.Input(who.client, kind, x, y, false));
        r.Step(2);
    }

    private static bool Shows(AudioRoom r, mob who, string state) => r.In(() => Dm.each(who.client.images).OfType<IDmAppearance>()
        .Any(i => i.icon_state == state && i.icon is DmResource { Path: "icons/obj/machines/minimap_table_hologram.dmi" }));

    private static bool Hologram(AudioRoom r, obj_machinery_minimap_table table) => r.In(() => Dm.each(table.overlays).OfType<IDmAppearance>()
        .Any(o => o.icon_state == "idle" && o.icon is DmResource { Path: "icons/obj/machines/minimap_table_hologram.dmi" } && o.transform is matrix fit && fit.c != 0)); // tg's offsets in the fitted transform (DV1359)

    [Fact]
    public void TheTableIsLive()
    {
        Assert.False(Attribute.IsDefined(typeof(obj_machinery_minimap_table), typeof(DmInertAttribute), inherit: false));
        (AudioRoom r, obj_machinery_minimap_table table) = Room(19231);
        r.In(() => qdel(table));
        r.Step(2);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATouchStartsTheHologramAndOpensTheStationsMapAfterIt()
    {
        (AudioRoom r, obj_machinery_minimap_table table) = Room(19232);
        mob_living_carbon_human bob = Operative<obj_item_implant_tacmap_nuclear>(r, 5, 4, "Bob");
        Assert.Contains(r.In(() => Dm.each(table.overlays).OfType<IDmAppearance>().Select(o => o.icon_state).ToList()), s => s == "idle"); // the powered table's screens

        Touch(r, table, bob);
        Assert.True(r.In(() => Dm.truthy(table.startup)));
        Assert.False(r.In(() => Dm.truthy(table.active)));
        Assert.True(Shows(r, bob, "startup"), "the hologram's startup is not shown");
        Assert.Null(r.In(() => MinimapSeam.DisplayOf(bob)));
        Assert.False(r.In(() => table.dm_light_pulse));

        r.Step(Startup);
        Assert.True(r.In(() => Dm.truthy(table.active)));
        Assert.False(Shows(r, bob, "startup"), "the startup outlives its 5.1 s");
        Assert.True(Hologram(r, table), "no hologram over the active table");
        Assert.True(r.In(() => table.dm_light_pulse), "the active table's light does not pulse");
        atom_movable_screen_minimap_display display = r.In(() => MinimapSeam.DisplayOf(bob));
        Assert.IsType<atom_movable_screen_minimap_display_nuclear>(display);
        Assert.Equal(MINIMAP_ANNOTATION_TAG_NUCLEAR, r.In(() => display.annotation_share_tag));
        Assert.Contains(bob, r.In(() => Dm.each<mob>(table.viewers).ToList()));
        Assert.False(r.In(() => MinimapSeam.Display(r.World, bob, 64)).CanDraw); // an operative's implant gives no pens at the table
        List<string> tags = r.In(() => MinimapSeam.BlipTagsOf(r.World, bob));
        Assert.Equal(r.In(() => Dm.each<string>(display.valid_minimap_blip_tags).ToList()).Order(), tags.Order()); // the viewer's tags are the display's

        Input(r, bob, MinimapInputKind.Close); // the window's close hides it, as a touch would
        Assert.Null(r.In(() => MinimapSeam.DisplayOf(bob)));
        Assert.Empty(r.In(() => Dm.each<mob>(table.viewers).ToList()));
        Assert.True(r.In(() => Dm.truthy(table.active))); // the hologram waits ten seconds for another viewer
        r.Step(10 * Second + 2);
        Assert.False(r.In(() => Dm.truthy(table.active)));
        Assert.False(Hologram(r, table));
        Assert.False(r.In(() => table.dm_light_pulse));
        Assert.True(Shows(r, bob, "closing"), "the hologram's closing is not shown");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheHologramStandsCentredOverTheTableUnderTheCeiling()
    {
        (AudioRoom r, obj_machinery_minimap_table table) = Room(19238);
        matrix fit = r.In(() => table.HologramFit());
        // the 91x75 frame scaled about its centre and moved by the matrix, which carries tg's pixel offsets (the image and overlay have none)
        float bottom = 37.5f - 75 * fit.e / 2 + fit.f, top = bottom + 75 * fit.e, centre = 45.5f + fit.c;
        Assert.InRange(bottom, 2f, 20f); // from the table's front
        Assert.True(top <= 32f, "the hologram's top at " + top + " px rises over the table's own picture, above a two-metre ceiling");
        Assert.Equal(32f, centre, 2); // over the middle of the two tiles
        Assert.True(75 * fit.e >= 24f, "the hologram shrank to " + 75 * fit.e + " px: its panels no longer read");

        mob_living_carbon_human bob = Operative<obj_item_implant_tacmap_nuclear>(r, 5, 4, "Bob");
        Touch(r, table, bob);
        Assert.True(r.In(() => Dm.each(bob.client.images).OfType<IDmAppearance>().Any(i => i.icon_state == "startup" && i.pixel_x == 0 && i.pixel_y == 0 && i.transform is matrix m && m.e == fit.e && m.f == fit.f)),
            "the startup projection is not fitted");
        r.Step(Startup);
        Assert.True(r.In(() => Dm.each(table.overlays).OfType<IDmAppearance>().Any(o => o.icon_state == "idle" && o.pixel_x == 0 && o.pixel_y == 0 && o.transform is matrix m && m.a == fit.a && m.c == fit.c)),
            "the idle projection is not fitted");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnActiveTableOpensAtOnceAndASecondTouchHidesIt()
    {
        (AudioRoom r, obj_machinery_minimap_table table) = Room(19233);
        mob_living_carbon_human bob = Operative<obj_item_implant_tacmap_nuclear>(r, 5, 4, "Bob");
        mob_living_carbon_human carol = Operative<obj_item_implant_tacmap_nuclear>(r, 9, 4, "Carol");
        Touch(r, table, bob);
        r.Step(Startup);
        Touch(r, table, carol);
        Assert.NotNull(r.In(() => MinimapSeam.DisplayOf(carol)));
        Touch(r, table, bob);
        Assert.Null(r.In(() => MinimapSeam.DisplayOf(bob)));
        r.Step(10 * Second + 2);
        Assert.True(r.In(() => Dm.truthy(table.active)), "the table closed with a viewer left");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheLeadersDrawingAtTheTableReachesTheOtherViewersAndTheImplants()
    {
        (AudioRoom r, obj_machinery_minimap_table table) = Room(19234);
        mob_living_carbon_human leader = Operative<obj_item_implant_tacmap_nuclear_leader>(r, 5, 4, "Leader");
        mob_living_carbon_human bob = Operative<obj_item_implant_tacmap_nuclear>(r, 9, 4, "Bob");
        mob_living_carbon_human carol = Operative<obj_item_implant_tacmap_nuclear>(r, 3, 7, "Carol"); // off the base, with her own implant's map
        datum_action_minimap carols = r.In(() => Dm.locate<datum_action_minimap>(carol.actions));
        r.In(() => Waiting.Detach(carols.Trigger(carol)));
        Touch(r, table, leader);
        r.Step(Startup);
        Touch(r, table, bob);
        Assert.True(r.In(() => MinimapSeam.Display(r.World, leader, 64)).CanDraw); // TRAIT_MINIMAP_TABLE_DRAW
        Assert.False(r.In(() => MinimapSeam.Display(r.World, bob, 64)).CanDraw);

        Input(r, leader, MinimapInputKind.Tool, 3); // the blue pen
        Input(r, leader, MinimapInputKind.Press, 3, 10);
        Input(r, leader, MinimapInputKind.Drag, 3, 10);
        Input(r, leader, MinimapInputKind.Drag, 9, 10);
        Input(r, leader, MinimapInputKind.Release, 9, 10);

        foreach (mob viewer in new mob[] { leader, bob, carol })
        {
            MinimapDisplayView view = r.In(() => MinimapSeam.Display(r.World, viewer, 64));
            Assert.NotNull(view);
            Assert.True(view.Drawing.Count(p => p != 0) >= 5, r.In(() => viewer.name) + " does not see the stroke");
            Assert.Single(view.Colours);
        }
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ReachAndRangeOpenAndCloseIt()
    {
        (AudioRoom r, obj_machinery_minimap_table table) = Room(19235);
        mob_living_carbon_human bob = Operative<obj_item_implant_tacmap_nuclear>(r, 3, 4, "Bob"); // four tiles from the table
        r.In(() => Waiting.Detach(table.RangedAttackOn(bob)));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(table.startup)), "a click from four tiles reached the table");
        r.In(() => Waiting.NoSleep(bob.forceMove(locate(4, 4, 1))));
        r.In(() => Waiting.Detach(table.RangedAttackOn(bob)));
        r.Step(Startup);
        Assert.NotNull(r.In(() => MinimapSeam.DisplayOf(bob)));

        r.In(() => Waiting.NoSleep(bob.forceMove(locate(2, 4, 1)))); // out of the table's range: its proximity monitor hides the map
        r.Step(2);
        Assert.Null(r.In(() => MinimapSeam.DisplayOf(bob)));
        Assert.Empty(r.In(() => Dm.each<mob>(table.viewers).ToList()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATableThatStopsWorkingClosesItsHologram()
    {
        (AudioRoom r, obj_machinery_minimap_table table) = Room(19236);
        mob_living_carbon_human bob = Operative<obj_item_implant_tacmap_nuclear>(r, 5, 4, "Bob");
        Touch(r, table, bob);
        r.Step(Startup);
        r.In(() => Waiting.Detach(table.set_is_operational(FALSE)));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(table.active)));
        Assert.False(r.In(() => table.dm_light_pulse));
        Assert.DoesNotContain(r.In(() => Dm.each(table.overlays).OfType<IDmAppearance>().Select(o => o.icon_state).ToList()), s => s == "idle");
        Assert.True(Shows(r, bob, "closing"));
        Touch(r, table, bob); // tg's interact does nothing while the table is not operational, so the open map stays
        Assert.NotNull(r.In(() => MinimapSeam.DisplayOf(bob)));
        r.In(() => qdel(table)); // Destroy takes the map off its viewers
        r.Step(2);
        Assert.Null(r.In(() => MinimapSeam.DisplayOf(bob)));
        r.AssertNoRuntimes();
    }
}

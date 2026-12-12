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
/// tg's minimap display (code/modules/minimap/hud, minimap_action.dm): the minimap action opens it into the hud and closes it again, the
/// display's screen objects stay out of the replicated screen (the client draws them as one window), the toolbar's pens draw on the
/// scaled base map and its clear button wipes it, and a wearer who may not draw gets no toolbar.
/// </summary>
public class MinimapDisplayTests
{
    private const int Second = 20;

    private static (AudioRoom R, mob_living_carbon_human Bob, datum_action_minimap Action) Opened<T>(ulong seed) where T : obj_item_implant_tacmap
    {
        var r = new AudioRoom(11, 9, seed: seed);
        r.In(() =>
        {
            if (!Dm.truthy(length(SSmapping.z_list)))
                SSmapping.z_list = Dm.list(Dm.@new<datum_space_level>(1, "Toy room", Dm.list()));
        });
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        T imp = r.In(() => Dm.@new<T>(bob.loc));
        Assert.True(Dm.truthy(r.In(() => Waiting.NoSleep(imp.implant(bob, bob, TRUE)))), typeof(T).Name + " did not implant");
        r.Step(Second / 2);
        datum_action_minimap action = r.In(() => Dm.locate<datum_action_minimap>(imp.actions));
        Assert.NotNull(action);
        r.In(() => Waiting.Detach(action.Trigger(bob)));
        r.Step(Second / 2);
        return (r, bob, action);
    }

    private static MinimapDisplayView View(AudioRoom r, mob who) => r.In(() => MinimapSeam.Display(r.World, who, 4096));

    private static void Input(AudioRoom r, mob who, MinimapInputKind kind, int x = 0, int y = 0, bool right = false)
    {
        r.In(() => MinimapSeam.Input(who.client, kind, x, y, right));
        r.Step(2);
    }

    [Fact]
    public void TheDisplaysTypesAreLive()
    {
        foreach (Type type in new[]
        {
            typeof(atom_movable_screen_minimap_display), typeof(atom_movable_screen_minimap_toolbar_button), typeof(atom_movable_screen_minimap_toolbar_button_draw),
            typeof(atom_movable_screen_minimap_toolbar_button_erase), typeof(atom_movable_screen_minimap_toolbar_button_clear),
            typeof(atom_movable_screen_minimap_toolbar_button_label), typeof(atom_movable_screen_minimap_z_indicator), typeof(atom_movable_screen_minimap_z_up),
            typeof(atom_movable_screen_minimap_z_down), typeof(atom_movable_screen_fullscreen_dimmer_minimap), typeof(atom_movable_screen_minimap_element_label), typeof(datum_action_minimap),
        })
            Assert.False(Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false), type.Name + " is inert");
    }

    [Fact]
    public void TheActionOpensTheDisplayOutOfTheScreenAndClosesIt()
    {
        (AudioRoom r, mob_living_carbon_human bob, datum_action_minimap action) = Opened<obj_item_implant_tacmap_nuclear>(19226);
        atom_movable_screen_minimap_display display = r.In(() => MinimapSeam.DisplayOf(bob));
        Assert.NotNull(display);
        Assert.Same(display, r.In(() => action.get_open_minimap_display(bob.hud_used)));
        Assert.True(r.In(() => MinimapSeam.InWindow(display)));
        MinimapDisplayView view = View(r, bob);
        Assert.NotNull(view);
        Assert.Equal(1, view.Z);
        Assert.False(view.CanDraw); // an operative's implant shows the map; only the leader's draws (implant_tacmap.dm:89)
        Assert.Equal(0, view.ActiveTool);
        Assert.True(view.Width > 0 && view.Height > 0 && view.Width % 2 == 0 && view.Height % 2 == 0, $"{view.Width}x{view.Height}"); // MINIMAP_PIXEL_MULTIPLIER
        Assert.Contains(view.Blips, b => b.Name == r.In(() => bob.name)); // the wearer's own blip, tagged for the display

        Input(r, bob, MinimapInputKind.Close);
        Assert.Null(r.In(() => MinimapSeam.DisplayOf(bob)));
        Assert.Null(View(r, bob));
        Assert.True(r.In(() => QDELETED(display)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheLeadersRedPenDrawsAStrokeAndTheClearButtonWipesIt()
    {
        (AudioRoom r, mob_living_carbon_human bob, _) = Opened<obj_item_implant_tacmap_nuclear_leader>(19227);
        MinimapDisplayView view = View(r, bob);
        Assert.True(view.CanDraw);
        Assert.DoesNotContain(view.Drawing, p => p != 0);

        Input(r, bob, MinimapInputKind.Tool, 0); // the red pen
        Assert.Equal(1, View(r, bob).ActiveTool);
        Input(r, bob, MinimapInputKind.Press, 3, 10);
        Input(r, bob, MinimapInputKind.Drag, 3, 10); // the client's drag at the press marks the line's start (MinimapWindowLayout.Pointer)
        for (int x = 6; x <= 12; x += 3)
            Input(r, bob, MinimapInputKind.Drag, x, 10);
        Input(r, bob, MinimapInputKind.Release, 12, 10);

        view = View(r, bob);
        uint red = Assert.Single(view.Colours);
        Assert.Equal(0xFF0000FFu, red);
        int drawn = view.Drawing.Count(p => p != 0);
        Assert.True(drawn >= 10, "the stroke drew " + drawn + " pixels");
        // tg draws three pixels under the pointer (draw_offset_y, minimap_display.dm:26): the stroke is on row 7, the bottom row first
        Assert.NotEqual(0, view.Drawing[(7 - 1) * view.Width + (3 - 1)]); // from the press's pixel
        Assert.NotEqual(0, view.Drawing[(7 - 1) * view.Width + (8 - 1)]); // between the sparse drags
        Assert.Equal(0, view.Drawing[(10 - 1) * view.Width + (8 - 1)]);

        Input(r, bob, MinimapInputKind.Tool, 5); // tg's clear button
        Assert.DoesNotContain(View(r, bob).Drawing, p => p != 0);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASecondToolClickPutsThePenDown()
    {
        (AudioRoom r, mob_living_carbon_human bob, _) = Opened<obj_item_implant_tacmap_nuclear_leader>(19228);
        Input(r, bob, MinimapInputKind.Tool, 3); // the blue pen
        Assert.Equal(4, View(r, bob).ActiveTool);
        Input(r, bob, MinimapInputKind.Tool, 3);
        Assert.Equal(0, View(r, bob).ActiveTool);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheActionsButtonTogglesTheDisplay()
    {
        (AudioRoom r, mob_living_carbon_human bob, datum_action_minimap action) = Opened<obj_item_implant_tacmap_nuclear>(19229);
        Input(r, bob, MinimapInputKind.Close);
        Assert.Null(r.In(() => MinimapSeam.DisplayOf(bob)));
        r.In(() => Waiting.Detach(action.Trigger(bob)));
        r.Step(Second / 2);
        Assert.NotNull(r.In(() => MinimapSeam.DisplayOf(bob)));
        r.In(() => Waiting.Detach(action.Trigger(bob))); // tg's toggle: the button again hides it
        r.Step(2);
        Assert.Null(r.In(() => MinimapSeam.DisplayOf(bob)));
        Assert.False(r.In(() => action.is_forbidden_minimap_z(null))); // tg lets a mob in nullspace through (minimap_action.dm:96)
        r.AssertNoRuntimes();
    }
}

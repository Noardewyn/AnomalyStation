using Anomaly.Client.Shared.Play;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// On a real server: a pipe tinted by the gas in its pipenet (tg's gas visual: the pipe's white gas overlay in its appearance and the colour
/// as the entity's gas colour, protocol version 102), the suit storage unit's wires window, whose pulse turns the UV bulb's super mode, and a
/// vending machine's window opened before its panel, kept open beside its wires window.
/// </summary>
public class PipeGasAndWiresGameplayTests
{
    private const int Second = 20;

    private static RealHeadlessWorld World(ulong seed)
        => new(config: new ServerConfig { Seed = seed, RoomWidth = 16, RoomHeight = 16, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f });

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static uint Wire(string colour) => 0x01000000u | Convert.ToUInt32(colour.Substring(1, 6), 16);

    [Fact]
    public void APipeWithPlasmaSendsItsGasColourToAPlayer()
    {
        using RealHeadlessWorld w = World(15711);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(Second);
        mob_living me = w.MobOf(alice);
        var pipes = new List<obj_machinery_atmospherics_pipe_smart>();
        using (w.World.Enter())
        {
            var at = (turf)me.loc;
            for (int dx = 1; dx <= 3; dx++)
            {
                var floor = (turf)Waiting.NoSleep(locate(at.x + dx, at.y + 1, at.z).ChangeTurf(typeof(turf_open_floor_plating)));
                pipes.Add(Dm.@new<obj_machinery_atmospherics_pipe_smart>(floor, TRUE, EAST));
            }
            SSair.setup_template_machinery(Dm.list(pipes.Cast<object>().ToArray()));
        }
        w.Run(Second);
        ReplicaWorld replica = alice.Session.Replica;
        long id = pipes[1].dm_id;
        Assert.True(replica.TryGet(id, out ReplicaEntity seen), "the player sees the pipe");
        Assert.Equal(Wire(COLOR_BLACK), seen.State.GasColour); // an empty pipenet is black

        // the pipe's picture carries the gas overlay, white, in the pipe's own shape
        Assert.True(replica.TryGetAppearance(seen.State.Appearance, out AppearanceEntry look));
        AppearanceEntry gas = look.Overlays.Select(o => replica.TryGetAppearance(o, out AppearanceEntry e) ? e : null)
            .Single(e => e != null && replica.ResolveResource(e.Icon) == "icons/obj/pipes_n_cables/!pipe_gas_overlays.dmi");
        Assert.Equal(0xFFFFFFFFu, gas.Rgba);
        Assert.Equal(replica.ResolveString(look.IconState), replica.ResolveString(gas.IconState));

        using (w.World.Enter())
        {
            pipes[0].parent.air.adjust_gas(typeof(datum_gas_plasma), 1000);
            pipes[0].parent.update = TRUE;
        }
        w.Run(Second);
        Assert.True(replica.TryGet(id, out seen));
        Assert.Equal(Wire("#ffc0cb"), seen.State.GasColour);
        Assert.True(replica.TryGet(pipes[2].dm_id, out ReplicaEntity other));
        Assert.Equal(Wire("#ffc0cb"), other.State.GasColour);
        // the colour changed no picture
        Assert.True(replica.TryGetAppearance(seen.State.Appearance, out AppearanceEntry after));
        Assert.Equal(look.Overlays.Count, after.Overlays.Count);
    }

    [Fact]
    public void TheSuitStorageUnitsWiresWindowPulsesItsHackWire()
    {
        using RealHeadlessWorld w = World(15712);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(Second);
        var me = (mob_living_carbon_human)w.MobOf(alice);
        obj_machinery_suit_storage_unit ssu;
        using (w.World.Enter())
        {
            var at = (turf)me.loc;
            ssu = Dm.@new<obj_machinery_suit_storage_unit_standard_unit>(locate(at.x + 1, at.y, at.z));
            // wirecutters in the active hand open the window (tg's multitool_act takes a multitool's click first: the card reader's lock),
            // the multitool in the other hand pulses
            Assert.True(Dm.truthy(Waiting.NoSleep(me.put_in_hands(Dm.@new<obj_item_wirecutters>(me.loc)))));
            Assert.True(Dm.truthy(Waiting.NoSleep(me.put_in_hands(Dm.@new<obj_item_multitool>(me.loc)))));
        }
        w.Run(Second);
        using (w.World.Enter())
        {
            ssu.state_open = FALSE;
            ssu.panel_open = TRUE;
        }
        Assert.True(alice.Session.Click(ssu.dm_id, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        ReplicaWorld replica = alice.Session.Replica;
        UiWindowState window = Assert.Single(replica.UiWindows.Tgui());
        Assert.Equal("Wires", window.Interface);

        string hack = In(w, () => ssu.wires.get_color_of_wire(WIRE_HACK) as string);
        Assert.Equal(0f, In(w, () => ssu.uv_super));
        Assert.True(alice.Session.UiAct(window.Window, "pulse", UiValue.ObjectOf(("wire", UiValue.Of(hack)))));
        w.Run(Second);
        Assert.Equal(1f, In(w, () => ssu.uv_super));
    }

    [Fact]
    public void AVendorsWindowOpenedFirstStaysOpenBesideItsWires()
    {
        // tg: with the panel open a machine's hand click opens its wires (_machinery.dm:819, INTERACT_MACHINE_WIRES_IF_OPEN) and can_interact
        // refuses its own window (_machinery.dm:691); a window opened before the panel stays open (the default ui_state checks only distance)
        using RealHeadlessWorld w = World(15713);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(Second);
        var me = (mob_living_carbon_human)w.MobOf(alice);
        obj_machinery_vending vendor;
        using (w.World.Enter())
        {
            var at = (turf)me.loc;
            (get_area(me) as area).requires_power = FALSE;
            vendor = Dm.@new<obj_machinery_vending_hydroseeds>(locate(at.x + 1, at.y, at.z));
        }
        w.Run(Second);
        Assert.True(alice.Session.Click(vendor.dm_id, ClickButton.Left, ClickModifiers.None)); // the empty hand: the vendor's window
        w.Run(Second);
        Assert.Equal("Vending", Assert.Single(alice.Session.Replica.UiWindows.Tgui()).Interface);

        using (w.World.Enter())
        {
            vendor.panel_open = TRUE;
            Assert.True(Dm.truthy(Waiting.NoSleep(me.put_in_hands(Dm.@new<obj_item_wirecutters>(me.loc)))));
        }
        w.Run(Second);
        Assert.True(alice.Session.Click(vendor.dm_id, ClickButton.Left, ClickModifiers.None)); // the wirecutters: its wires
        w.Run(Second);
        Assert.Equal(new[] { "Vending", "Wires" }, alice.Session.Replica.UiWindows.Tgui().Select(u => u.Interface).OrderBy(n => n, StringComparer.Ordinal));
    }
}

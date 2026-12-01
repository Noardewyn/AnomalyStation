using System.Reflection;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.World;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's clothing and inventory elements on a real server, through the players' clients: Alice's pepper spray dirties the visor of Bob's
/// gas mask until his own client darkens (clothing_dirt's tint, the impaired fullscreen); Alice opens the backpack on Bob's back from
/// the strip menu's "Open" button (strip_accessible_storage); Alice, aiming at Bob's leg, puts a pair of shoes on him by clicking him
/// with them (attack_equip); a lizard's tail under a bomb suit is drawn through the mesh texture's filters (equipment_bodypart_texture);
/// the greyscale dev command recolours a held gi and the client composes the new colours.
/// </summary>
public class ClothingElementsGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static ClickTarget On(atom a, AimZone zone = AimZone.None) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16, zone);

    // The impaired fullscreens the client holds.
    private static List<string> Impaired(RealHeadlessWorld.Player p)
        => p.Session.Replica.Screen.Values.SelectMany(e => CrewOutfitTests.Icons(p.Session.Replica, e.Appearance)).Select(i => i.State)
            .Where(s => s != null && s.StartsWith("impairedoverlay", StringComparison.Ordinal)).ToList();

    // Bob stands on the tile east of Alice.
    private static (RealHeadlessWorld.Player Alice, RealHeadlessWorld.Player Bob, mob_living_carbon_human AliceMob, mob_living_carbon_human BobMob) Pair(RealHeadlessWorld w)
    {
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        Do(w, () => Waiting.NoSleep(bobMob.forceMove(get_step(aliceMob, EAST))));
        w.Run(Second);
        return (alice, bob, aliceMob, bobMob);
    }

    private static T InHand<T>(RealHeadlessWorld w, mob_living_carbon_human who) where T : obj_item => In(w, () =>
    {
        var item = Dm.@new<T>(who.loc);
        Waiting.NoSleep(who.put_in_hands(item));
        return item;
    });

    [Fact]
    public void Pepper_spray_on_a_gas_mask_dims_the_wearers_view()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15551, TimeoutSteps = 8000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        var (alice, bob, aliceMob, bobMob) = Pair(w);
        var mask = In(w, () =>
        {
            var m = Dm.@new<obj_item_clothing_mask_gas>(bobMob.loc);
            if (bobMob.wear_mask is obj_item old)
                qdel(old);
            Assert.True(Dm.truthy(Waiting.NoSleep(bobMob.equip_to_slot_if_possible(m, ITEM_SLOT_MASK, disable_warning: TRUE, bypass_equip_delay_self: TRUE))));
            return m;
        });
        var spray = InHand<obj_item_reagent_containers_spray_pepper>(w, aliceMob);
        w.Run(Second);
        Assert.Empty(Impaired(bob));

        // each puff carries 5u of capsaicin: a quarter of a dirt level a unit, the tint darkens at 2 (TINT_DARKENED)
        for (int puff = 0; puff < 6 && Impaired(bob).Count == 0; puff++)
        {
            Assert.True(alice.Session.Click(On(bobMob), ClickButton.Left, ClickModifiers.None));
            w.Run(2 * Second);
        }
        float tint = In(w, () => mask.tint);
        output.WriteLine($"the mask's tint {tint}");
        Assert.True(tint >= TINT_DARKENED, "the visor is not dirty enough: " + tint);
        Assert.Contains(Impaired(bob), s => s == "impairedoverlay2" || s == "impairedoverlay3");
        Assert.Empty(Impaired(alice));

        // washed, Bob sees again
        Do(w, () => Waiting.NoSleep(mask.wash(CLEAN_WASH)));
        w.Run(Second);
        Assert.Empty(Impaired(bob));
    }

    [Fact]
    public void The_strip_menu_opens_the_backpack_on_anothers_back()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15552, TimeoutSteps = 8000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        var (alice, bob, aliceMob, bobMob) = Pair(w);
        var aliceTexts = new List<ServerText>();
        var bobTexts = new List<ServerText>();
        alice.Client.ServerTextReceived += aliceTexts.Add;
        bob.Client.ServerTextReceived += bobTexts.Add;
        var pack = In(w, () => bobMob.back as obj_item_storage_backpack);
        if (pack == null)
        {
            pack = In(w, () => Dm.@new<obj_item_storage_backpack>(bobMob.loc as atom));
            w.Run(2);
            Do(w, () => Waiting.NoSleep(bobMob.equip_to_slot(pack, ITEM_SLOT_BACK)));
        }
        w.Run(Second);
        var windows = new TguiWindows
        {
            SendAct = (window, action, parameters) => alice.Session.UiAct(window, action, parameters),
            SendClose = window => alice.Session.UiClose(window),
        };

        Assert.True(alice.Session.Drop(new DragRelease(On(bobMob), On(aliceMob), ClickButton.Left, ClickModifiers.None, 255)));
        w.Run(Second / 2);
        ReplicaWorld seen = alice.Session.Replica;
        UiWindowState strip = Assert.Single(seen.UiWindows.Values, v => v.Interface == "StripMenu");
        windows.Sync(seen.UiWindows, 1280, 720, 1);
        UiNode content = windows.Get(strip.Window)?.Content;
        Assert.NotNull(content);
        UiNode open = content.Walk().FirstOrDefault(n => n.Key == "alt:back:access_storage");
        Assert.True(open != null, "no Open button on the back slot: " + content.AllText());
        Assert.Equal("Open", open.Tooltip);

        open.OnClick();
        w.Run(Second / 2);
        Assert.Contains(aliceTexts, t => t.Html.Contains("You try to open", StringComparison.Ordinal));
        Assert.Contains(bobTexts, t => t.Html.Contains("is trying to open your", StringComparison.Ordinal));
        Assert.False(In(w, () => Dm.@in(aliceMob, pack.atom_storage.is_using)));
        w.Run((int)((In(w, () => pack.strip_delay) + 10) / 10f * Second) + Second);
        Assert.True(In(w, () => Dm.@in(aliceMob, pack.atom_storage.is_using)), "the backpack did not open for Alice");
        Assert.Same(pack, In(w, () => bobMob.back)); // still on Bob's back
    }

    [Fact]
    public void Clicking_another_with_shoes_aimed_at_a_leg_puts_them_on()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15553, TimeoutSteps = 8000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        var (alice, bob, aliceMob, bobMob) = Pair(w);
        var bobTexts = new List<ServerText>();
        bob.Client.ServerTextReceived += bobTexts.Add;
        Do(w, () =>
        {
            if (bobMob.shoes is obj_item old)
                qdel(old);
        });
        var shoes = InHand<obj_item_clothing_shoes_sneakers_black>(w, aliceMob);
        w.Run(Second);
        Assert.Null(In(w, () => bobMob.shoes));
        Assert.False(In(w, () => Dm.truthy(aliceMob.combat_mode)));

        Assert.True(alice.Session.Click(On(bobMob, AimZone.LeftLeg), ClickButton.Left, ClickModifiers.None));
        w.Run(Second / 2);
        Assert.Contains(bobTexts, t => t.Html.Contains("tries to put", StringComparison.Ordinal));
        w.Run((int)(In(w, () => shoes.equip_delay_other) / 10f * Second) + Second);
        Assert.Same(shoes, In(w, () => bobMob.shoes));
        Assert.Null(In(w, () => aliceMob.get_active_held_item()));
    }

    // The client's ReplicaTables (godot/scripts/Render, not in this test project), with the filters of one appearance taken away.
    private sealed class Tables(ReplicaWorld replica, TableRef bare = default) : IAppearanceSource
    {
        private static readonly MethodInfo Copy = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance);

        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry)
        {
            if (!replica.TryGetAppearance(reference, out entry))
                return false;
            if (!bare.IsNone && reference.Equals(bare))
            {
                entry = (AppearanceEntry)Copy.Invoke(entry, null);
                entry.Filters = new List<FilterEntry>();
            }
            return true;
        }

        public string ResolveString(TableRef reference) => replica.ResolveString(reference);
        public string ResolveResource(TableRef reference) => replica.ResolveResource(reference);
    }

    // The appearances under an appearance (overlays and underlays), depth first.
    private static IEnumerable<TableRef> Below(ReplicaWorld replica, TableRef reference, int depth = 0)
    {
        if (depth > 6 || !replica.TryGetAppearance(reference, out AppearanceEntry e))
            yield break;
        yield return reference;
        foreach (TableRef child in e.Overlays.Concat(e.Underlays ?? new List<TableRef>()))
            foreach (TableRef r in Below(replica, child, depth + 1))
                yield return r;
    }

    private static int Near(Raster image, uint rgb, int tolerance)
    {
        int n = 0;
        for (int i = 0; i < image.Pixels.Length; i += 4)
        {
            if (image.Pixels[i + 3] == 0)
                continue;
            if (Math.Abs(image.Pixels[i] - (int)(rgb >> 16 & 255)) <= tolerance && Math.Abs(image.Pixels[i + 1] - (int)(rgb >> 8 & 255)) <= tolerance
                && Math.Abs(image.Pixels[i + 2] - (int)(rgb & 255)) <= tolerance)
                n++;
        }
        return n;
    }

    [Fact]
    public void A_bomb_suit_draws_its_mesh_over_a_lizards_tail_in_the_clients_picture()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15554, TimeoutSteps = 8000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        var (alice, bob, aliceMob, bobMob) = Pair(w);
        Do(w, () =>
        {
            bobMob.set_species(typeof(datum_species_lizard));
            if (bobMob.wear_suit is obj_item old)
                qdel(old);
            var suit = Dm.@new<obj_item_clothing_suit_utility_bomb_suit>(bobMob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(bobMob.equip_to_slot_if_possible(suit, ITEM_SLOT_OCLOTHING, disable_warning: TRUE, bypass_equip_delay_self: TRUE))));
        });
        w.Run(Second);
        ReplicaWorld seen = alice.Session.Replica;
        ReplicaEntity bobSeen = seen.Entities.Single(e => e.Id == bobMob.dm_id);

        // tg's mesh: the texture layered inside the tail, a displacement, the suit's outline and the lighting multiplied in
        List<TableRef> meshedLooks = Below(seen, bobSeen.State.Appearance).Where(r => seen.TryGetAppearance(r, out AppearanceEntry e) && e.Filters != null
            && e.Filters.Any(f => f.Kind == FilterKind.Layer && (seen.ResolveResource(f.Icon) ?? "").Contains("tail_suit_mask", StringComparison.Ordinal))).Distinct().ToList();
        // every bodypart overlay of the chest is textured (tg's LIMB_OVERLAY_TEXTURED default): the tail's and the markings'
        Assert.Contains(meshedLooks, r => seen.TryGetAppearance(r, out AppearanceEntry e) && (seen.ResolveString(e.IconState) ?? "").Contains("_tail_", StringComparison.Ordinal));
        foreach (TableRef r in meshedLooks)
        {
            Assert.True(seen.TryGetAppearance(r, out AppearanceEntry tailLook));
            output.WriteLine($"a meshed overlay: {seen.ResolveResource(tailLook.Icon)}:{seen.ResolveString(tailLook.IconState)} c{tailLook.Rgba:X8}, filters "
                + string.Join(", ", tailLook.Filters.Select(f => $"{f.Kind}:{seen.ResolveString(f.IconState)}")));
            Assert.Equal(0xFFFFFFFFu, tailLook.Rgba); // tg forces white under the mesh
            Assert.Contains(tailLook.Filters, f => f.Kind == FilterKind.Layer && seen.ResolveString(f.IconState) == "mesh_mask_bombsuit");
            Assert.Contains(tailLook.Filters, f => f.Kind == FilterKind.Displace && seen.ResolveString(f.IconState) == "mesh_mask_displacement");
            Assert.Contains(tailLook.Filters, f => f.Kind == FilterKind.Layer && seen.ResolveString(f.IconState) == "mesh_mask_lighting");
            FilterEntry outline = Assert.Single(tailLook.Filters, f => f.Kind == FilterKind.Outline);
            Assert.Equal(0x897B51FFu, outline.Rgba);
        }

        // the client's compositor draws the tail with them: the suit's tan mesh and outline, none of which the bare tail has
        string root = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        if (root == null)
            return;
        static int Drawn(Raster image)
        {
            int n = 0;
            for (int i = 3; i < image.Pixels.Length; i += 4)
                n += image.Pixels[i] != 0 ? 1 : 0;
            return n;
        }
        int tanMeshed = 0, tanBare = 0, drawnMeshed = 0, drawnBare = 0;
        foreach (TableRef r in meshedLooks)
        {
            foreach (byte dir in new[] { ByondDir.South, ByondDir.North, ByondDir.East, ByondDir.West })
            {
                if (!new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root))).TryCompose(new Tables(seen), r, dir, 0, out ComposedRaster meshed)
                    || !new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root))).TryCompose(new Tables(seen, r), r, dir, 0, out ComposedRaster bare))
                    continue;
                tanMeshed += Near(meshed.Image, 0x897B51, 40);
                tanBare += Near(bare.Image, 0x897B51, 40);
                drawnMeshed += Drawn(meshed.Image);
                drawnBare += Drawn(bare.Image);
            }
        }
        output.WriteLine($"tan pixels: meshed {tanMeshed} of {drawnMeshed}, bare {tanBare} of {drawnBare}");
        Assert.True(tanMeshed > 20 && tanMeshed > 4 * tanBare, $"the mesh is not drawn: {tanMeshed} tan pixels against {tanBare}");
        Assert.True(drawnMeshed > drawnBare, "the outline grows the tail's picture");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_greyscale_dev_command_recolours_a_held_gi_and_the_client_composes_it()
    {
        var config = new ServerConfig { Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, DevCommands = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15555, TimeoutSteps = 8000 }, config);
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var replies = new List<string>();
        alice.Client.ServerTextReceived += m => replies.Add(m.Html);
        w.Run(Second);
        var gi = InHand<obj_item_clothing_under_costume_gi>(w, aliceMob);
        w.Run(Second);
        Assert.Equal("#f1eeee#000000", In(w, () => Dm.str(gi.greyscale_colors)));

        alice.Session.DevCommand("greyscale me #c02020#2040c0");
        w.Run(Second);
        output.WriteLine(string.Join(" | ", replies));
        Assert.Equal("#c02020#2040c0", In(w, () => Dm.str(gi.greyscale_colors)));
        ReplicaEntity giSeen = alice.Session.Replica.Entities.SingleOrDefault(e => e.Id == gi.dm_id);
        string icon = giSeen != null && alice.Session.Replica.TryGetAppearance(giSeen.State.Appearance, out AppearanceEntry look) ? alice.Session.Replica.ResolveResource(look.Icon) : null;
        if (giSeen == null)
        {
            // held, the gi is drawn in the hand's slot of the HUD
            ScreenEntry slot = alice.Session.Replica.Screen.Values.Single(e => e.VisChildren != null && e.VisChildren.Contains(gi.dm_id));
            Assert.True(alice.Session.Replica.TryGetAppearance(Assert.Single(slot.VisChildren.Items).Appearance, out AppearanceEntry held));
            icon = alice.Session.Replica.ResolveResource(held.Icon);
        }
        output.WriteLine("the gi's icon on the client: " + icon);
        Assert.StartsWith("gags:/datum/greyscale_config/gi|#c02020#2040c0", icon);

        // by the thing's own id
        alice.Session.DevCommand($"greyscale #{gi.dm_id} #20a040#ffffff");
        w.Run(Second);
        Assert.Equal("#20a040#ffffff", In(w, () => Dm.str(gi.greyscale_colors)));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}

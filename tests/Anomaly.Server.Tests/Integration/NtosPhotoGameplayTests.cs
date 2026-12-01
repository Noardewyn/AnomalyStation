using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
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
/// NtOS's photos and the restock tracker on a real server, through the player's client: Bob clicks his PDA with a photo in his other
/// hand and the photo is scanned into a PNG file; the PDA's file manager window lists it with a print button, whose dialog offers the
/// photo paper sizes, and its Print gives Bob a photo of the same picture. The NT Restock Tracker's window lists a half-empty vendor.
/// </summary>
public class NtosPhotoGameplayTests(ITestOutputHelper output)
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

    private static UiWindowState Needed(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface)
    {
        UiWindowState window = p.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == @interface);
        Assert.True(window != null, "no " + @interface + ": " + string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface)) + "\n" + w.Err);
        return window;
    }

    // Bob's PDA, turned on in his hand and running the app named
    private static (obj_item_modular_computer_pda Pda, UiWindowState Window) RunApp(RealHeadlessWorld w, RealHeadlessWorld.Player bob, mob_living_carbon_human bobMob, string app, string @interface, Action<obj_item_modular_computer_pda> setUp)
    {
        var pda = In(w, () =>
        {
            foreach (obj_item held in Dm.each<obj_item>(bobMob.held_items))
                qdel(held);
            var p = Dm.@new<obj_item_modular_computer_pda_crew_assistant>(bobMob.loc);
            Waiting.NoSleep(bobMob.put_in_active_hand(p));
            p.max_capacity = 1000;
            setUp(p);
            return p;
        });
        w.Run(Second);
        var texts = new List<ServerText>();
        bob.Client.ServerTextReceived += texts.Add;
        bob.Session.Keybinding(KeybindingCode.ActivateInhand);
        w.Run(Second);
        UiWindowState ntos = bob.Session.Replica.UiWindows.Values.First(v => v.Interface.StartsWith("Ntos", StringComparison.Ordinal));
        Assert.True(bob.Session.UiAct(ntos.Window, "PC_runprogram", UiValue.ObjectOf(("name", UiValue.Of(app)))));
        w.Run(Second);
        Assert.True(bob.Session.Replica.UiWindows.Values.Any(v => v.Interface == @interface), "no " + @interface + "; Bob read: " + string.Join(" | ", texts.Select(t => t.Html))
            + "; NTNet " + In(w, () => Dm.str(pda.get_ntnet_status())));
        return (pda, Needed(w, bob, @interface));
    }

    [Fact]
    public void A_photo_scanned_into_a_pda_is_printed_from_its_file_manager()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16220, TimeoutSteps = 8000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);

        // a photo of a 3 x 3 metre picture, its image a 192 x 192 PNG the world keeps
        obj_item_photo photo = null;
        var (pda, _) = RunApp(w, bob, bobMob, "filemanager", "NtosFileManager", p =>
        {
            p.stored_paper = 3;
            var rgba = new uint[192 * 192];
            Array.Fill(rgba, 0x336699FFu);
            byte[] png = DmPng.Encode(192, 192, rgba);
            string key = Anomaly.Core.DmShim.icon.RuntimePrefix + Convert.ToHexString(System.Security.Cryptography.MD5.HashData(png)).ToLowerInvariant() + ".png";
            DmWorldState.Current.AddRuntimeResource(key, png);
            var picture = Dm.@new<datum_picture>("photo of the bar", Dm.named("desc", "The bar."), Dm.named("image", Dm.icon(Dm.resource(key))),
                Dm.named("size_x", 96), Dm.named("size_y", 96), Dm.named("autogenerate_icon", TRUE));
            photo = Dm.@new<obj_item_photo>(bobMob.loc, picture);
            Waiting.NoSleep(bobMob.put_in_inactive_hand(photo));
        });

        // the photo in the active hand clicks the PDA: tg's photo_act scans it
        bob.Session.Keybinding(KeybindingCode.SwapHands);
        w.Run(Second);
        Assert.True(bob.Session.Click(new ClickTarget(TargetKind.Screen, pda.dm_id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        var file = In(w, () => Dm.each<datum_computer_file_image>(pda.stored_files).SingleOrDefault());
        Assert.True(file != null, "no image file: " + w.Err);
        string fileName = In(w, () => Dm.str(file.filename));
        Assert.StartsWith("photo of the bar (", fileName);

        // the file manager's print button and dialog: tg's photo paper sizes, the 3 m one, Print
        var windows = new TguiWindows
        {
            SendAct = (window, action, parameters) => bob.Session.UiAct(window, action, parameters),
            SendClose = window => bob.Session.UiClose(window),
        };
        UiNode Shown()
        {
            w.Run(Second);
            windows.Sync(bob.Session.Replica.UiWindows, 1280, 720, 1);
            return windows.Get(Needed(w, bob, "NtosFileManager").Window).Content;
        }
        Shown().Walk().Single(n => n.Key == "print" && n.Kind == UiKind.Button && n.Icon == "print").OnClick();
        UiNode dialog = Shown();
        List<string> formats = dialog.Walk().Where(n => n.Key != null && n.Key.StartsWith("format:", StringComparison.Ordinal)).Select(n => n.Children.Single().Text).ToList();
        output.WriteLine("formats: " + string.Join(", ", formats));
        Assert.Contains("Photo Paper (3m focal length)", formats);
        dialog.Walk().Single(n => n.Kind == UiKind.Button && n.Text == "Photo Paper (3m focal length)").OnClick();
        var before = In(w, () => Dm.each<obj_item_photo>().ToList());
        Shown().Walk().Single(n => n.Kind == UiKind.Button && n.Text == "Print").OnClick();
        w.Run(2 * Second);

        Do(w, () =>
        {
            var printed = Dm.each<obj_item_photo>().SingleOrDefault(p => !before.Contains(p));
            Assert.True(printed != null, "nothing printed: " + w.Err);
            Assert.Same(photo.picture, printed.picture); // printed whole: the scanned photo's own picture
            // in the free hand, or at his feet when both hold something (the PDA and the scanned photo)
            Assert.True(Dm.truthy(bobMob.is_holding(printed)) || printed.loc == bobMob.loc);
            Assert.Equal(2f, Dm.num(pda.stored_paper));
        });
    }

    [Fact]
    public void The_restock_tracker_window_lists_a_half_empty_vendor()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16221, TimeoutSteps = 8000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        var vendor = In(w, () =>
        {
            var v = Dm.@new<obj_machinery_vending_snack>(get_step(bobMob, EAST));
            foreach (datum_data_vending_product record in Dm.each_cast<datum_data_vending_product>(v.product_records))
                record.amount = Dm.num(record.amount) / 2;
            // the app needs NTNet: a working relay (powered: its area needs none)
            (get_area(get_step(bobMob, WEST)) as area).requires_power = FALSE;
            Dm.@new<obj_machinery_ntnet_relay>(get_step(bobMob, WEST));
            return v;
        });
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(find_functional_ntnet_relay())), "no working NTNet relay");
        var (_, window) = RunApp(w, bob, bobMob, "restockapp", "NtosRestock", p =>
        {
            p.long_ranged = TRUE; // the test map's level is no station level: tg's long-range reach to the relay
            Assert.True(Dm.truthy(p.store_file(Dm.@new<datum_computer_file_program_restock_tracker>())));
        });

        UiValue row = window.Merged.Arr("vending_list").SingleOrDefault();
        Assert.True(row != null, "the vendor is not listed: " + window.Merged.ToJson());
        string name = row.Str("name"); // the vendor's name as the window shows it (its \improper dropped)
        Assert.EndsWith(name, In(w, () => Dm.str(vendor.name)));
        Assert.InRange(row.Num("percentage"), 1, 99);
        var context = new TguiContext(window.Window, window.Interface, window.Title, 2, window.Merged, (_, _) => { }, new TguiLocalState());
        List<UiNode> drawn = Anomaly.Client.Shared.Tgui.Interfaces.NtosRestock.Render(context).Walk().ToList();
        Assert.Contains(drawn, n => n.Text == name);
        Assert.Contains(drawn, n => n.Title == "Vendor Stocking Status");
    }
}

using Anomaly.Client.Shared;
using System.IO;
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
/// tg's spawning windows of the admin tools (the Spawn Panel and Spawn Search, the Beaker Panel, Select Equipment, the Outfit Manager and the
/// Outfit Editor) as admins run them on a real server through the console's admin-verb command and their windows' acts.
/// </summary>
public sealed class AdminSpawnWindowsGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminwindows-" + Guid.NewGuid().ToString("N"));

    public AdminSpawnWindowsGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config() => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = false,
    };

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == @interface);

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static UiValue Params(params (string Key, UiValue Value)[] pairs) => UiValue.ObjectOf(pairs);

    private static UiValue Text(string text) => UiValue.Of(text);

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, Params(pairs)), action);
        w.Run(Second / 2);
    }

    // answers the player's open prompt window (TextInputModal, ListInputWindow) with its entry
    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.NotNull(window);
        Act(w, p, window, "submit", ("entry", entry));
    }

    private static List<T> On<T>(RealHeadlessWorld w, turf where) where T : class => In(w, () => Dm.each<T>(where.contents).ToList());

    private static (RealHeadlessWorld w, RealHeadlessWorld.Player boss, RealHeadlessWorld.Player pleb) Start(AdminSpawnWindowsGameplayTests t)
    {
        var w = new RealHeadlessWorld(config: t.Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        return (w, boss, pleb);
    }

    [Fact]
    public void Each_window_opens_for_the_rank_with_its_right_and_not_for_the_others()
    {
        var (w, boss, pleb) = Start(this);
        using (w)
        {
            RealHeadlessWorld.Player mod = w.Join("Mod");
            w.Run(Second);

            // a player and a moderator (R_ADMIN only) lack R_SPAWN and R_FUN: no Spawn Panel, Beaker Panel or Select Equipment
            foreach (RealHeadlessWorld.Player p in new[] { pleb, mod })
            {
                p.Session.DevCommand("admin-verb spawn_panel");
                p.Session.DevCommand("admin-verb beaker_panel");
                p.Session.DevCommand("admin-verb select_equipment Boss");
                p.Session.DevCommand("admin-verb spawn_atom /obj/item/bikehorn");
            }
            pleb.Session.DevCommand("admin-verb outfit_manager");
            w.Run(Second);
            foreach (RealHeadlessWorld.Player p in new[] { pleb, mod })
                foreach (string name in new[] { "SpawnPanel", "BeakerPanel", "SelectEquipment", "SpawnSearch" })
                    Assert.Null(Window(p, name));
            Assert.Null(Window(pleb, "OutfitManager"));

            // R_ADMIN is enough for the Outfit Manager (R_DEBUG|R_ADMIN)
            mod.Session.DevCommand("admin-verb outfit_manager");
            w.Run(Second);
            Assert.NotNull(Window(mod, "OutfitManager"));

            // the host has them all; Spawn with text that names more than one type opens the search window
            boss.Session.DevCommand("admin-verb spawn_panel");
            boss.Session.DevCommand("admin-verb beaker_panel");
            boss.Session.DevCommand("admin-verb select_equipment Pleb");
            boss.Session.DevCommand("admin-verb spawn_atom /obj/item/bikehorn");
            w.Run(Second);
            Assert.NotNull(Window(boss, "SpawnPanel"));
            UiWindowState beaker = Window(boss, "BeakerPanel");
            Assert.NotNull(beaker);
            Assert.True(beaker.Merged.Get("reagents").Items.Count > 100);
            Assert.Contains(beaker.Merged.Get("containers").Items, e => e.Get("id").Text == "/obj/item/reagent_containers/cup/beaker");
            UiWindowState select = Window(boss, "SelectEquipment");
            Assert.NotNull(select);
            Assert.Contains(select.Merged.Get("outfits").Items, e => e.Get("path").Text == "/datum/outfit/job/janitor" && e.Get("category").Text == "Jobs");
            Assert.NotNull(Window(boss, "SpawnSearch"));
        }
    }

    [Fact]
    public void The_spawn_panel_spawns_the_chosen_object_at_the_chosen_place()
    {
        var (w, boss, _) = Start(this);
        using (w)
        {
            mob bossMob = w.MobOf(boss);
            turf here = In(w, () => get_turf(bossMob));
            turf next = In(w, () => locate(here.x + 1, here.y, here.z));
            int before = On<obj_item_bikehorn>(w, here).Count;
            int beforeNext = On<obj_item_bikehorn>(w, next).Count;

            boss.Session.DevCommand("admin-verb spawn_panel");
            w.Run(Second / 2);
            UiWindowState panel = Window(boss, "SpawnPanel");
            Assert.NotNull(panel);

            // the search finds the type by its path
            Act(w, boss, panel, "search", ("query", Text("obj/item/bikehorn")), ("kind", Text("Objects")), ("by_type", UiValue.True), ("hide_mapping", UiValue.False));
            Assert.Contains(panel.Merged.Get("results").Items, r => r.Get("type").Text == "/obj/item/bikehorn");
            Act(w, boss, panel, "search", ("query", Text("sparkling doorbell nonsense")), ("kind", Text("Objects")), ("by_type", UiValue.False), ("hide_mapping", UiValue.False));
            Assert.Empty(panel.Merged.Get("results").Items);

            Act(w, boss, panel, "selected-atom-changed", ("newObj", Text("/obj/item/bikehorn")));
            Assert.Equal("/obj/item/bikehorn", panel.Merged.Get("selected_object").Text);

            // two at the current location
            Act(w, boss, panel, "update-settings", ("atom_amount", UiValue.Of(2)), ("where_target_type", Text("Current location")),
                ("offset", UiValue.ListOf(new[] { UiValue.Of(0), UiValue.Of(0), UiValue.Of(0) })));
            Act(w, boss, panel, "create-atom-action", ("atom_amount", UiValue.Of(2)), ("atom_dir", UiValue.Of(2)), ("where_target_type", Text("Current location")), ("offset_type", Text("Relative offset")));
            List<obj_item_bikehorn> horns = On<obj_item_bikehorn>(w, here);
            Assert.Equal(before + 2, horns.Count);
            Assert.All(horns.TakeLast(2), h => Assert.True(In(w, () => Dm.truthy(Dm.bitand(h.flags_1, ADMIN_SPAWNED_1)))));
            Assert.All(horns.TakeLast(2), h => Assert.Equal(Dm.SOUTH, In(w, () => h.dir)));

            // one a tile east, named
            Act(w, boss, panel, "update-settings", ("atom_amount", UiValue.Of(1)), ("offset", UiValue.ListOf(new[] { UiValue.Of(1), UiValue.Of(0), UiValue.Of(0) })));
            Act(w, boss, panel, "create-atom-action", ("atom_amount", UiValue.Of(1)), ("atom_name", Text("noisy fellow")), ("where_target_type", Text("Current location")), ("offset_type", Text("Relative offset")));
            List<obj_item_bikehorn> eastHorns = On<obj_item_bikehorn>(w, next);
            Assert.Equal(beforeNext + 1, eastHorns.Count);
            Assert.Equal("noisy fellow", In(w, () => Dm.str(eastHorns.Last().name)));
            Assert.Equal(before + 2, On<obj_item_bikehorn>(w, here).Count);

            // one in the admin's own hand
            Act(w, boss, panel, "update-settings", ("offset", UiValue.ListOf(new[] { UiValue.Of(0), UiValue.Of(0), UiValue.Of(0) })));
            Act(w, boss, panel, "create-atom-action", ("atom_amount", UiValue.Of(1)), ("where_target_type", Text("In own mob's hand")), ("offset_type", Text("Relative offset")));
            Assert.Contains(In(w, () => Dm.each<obj_item>(((mob_living)bossMob).held_items).ToList()), h => h is obj_item_bikehorn);

            // a turf type replaces the floor
            Act(w, boss, panel, "selected-atom-changed", ("newObj", Text("/turf/open/floor/iron")));
            Act(w, boss, panel, "create-atom-action", ("atom_amount", UiValue.Of(1)), ("where_target_type", Text("Current location")), ("offset_type", Text("Relative offset")));
            Assert.IsType<turf_open_floor_iron>(In(w, () => get_turf(bossMob)));
        }
    }

    [Fact]
    public void The_spawn_search_lists_the_types_and_spawns_the_picked_one_then_closes()
    {
        var (w, boss, _) = Start(this);
        using (w)
        {
            mob bossMob = w.MobOf(boss);
            turf here = In(w, () => get_turf(bossMob));
            int before = On<obj_item_bikehorn>(w, here).Count;

            boss.Session.DevCommand("admin-verb spawn_atom /obj/item/bikehorn");
            w.Run(Second / 2);
            UiWindowState search = Window(boss, "SpawnSearch");
            Assert.NotNull(search);
            // the text the verb was given is the first search: it names the bike horn and its subtypes
            Assert.Equal("/obj/item/bikehorn", search.Merged.Get("query").Text);
            IReadOnlyList<UiValue> results = search.Merged.Get("results").Items;
            Assert.Contains(results, r => r.Get("typepath").Text == "/obj/item/bikehorn");
            Assert.True(results.Count > 1);

            // the amount suffix
            Act(w, boss, search, "search", ("query", Text("/obj/item/bikehorn!:3")));
            Assert.Equal(3, search.Merged.Get("amount").Number);
            Assert.Contains(search.Merged.Get("results").Items, r => r.Get("typepath").Text == "/obj/item/bikehorn");
            // a bad regular expression is marked, not searched
            Act(w, boss, search, "setRegexSearch", ("regexSearch", UiValue.True));
            Act(w, boss, search, "search", ("query", Text("bike(")));
            Assert.True(search.Merged.Get("invalid").Truthy);
            Assert.Empty(search.Merged.Get("results").Items);
            // a pattern that backtracks without end elsewhere is matched in linear time over every type
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Act(w, boss, search, "search", ("query", Text("(a+)+$")));
            Assert.False(search.Merged.Get("invalid").Truthy);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), watch.Elapsed.ToString());

            // a forged path that is no atom is refused and the window stays
            Act(w, boss, search, "spawn", ("type", Text("/datum/admins")), ("amount", UiValue.Of(1)));
            Assert.NotNull(Window(boss, "SpawnSearch"));

            Act(w, boss, search, "spawn", ("type", Text("/obj/item/bikehorn")), ("amount", UiValue.Of(3)));
            Assert.Equal(before + 3, On<obj_item_bikehorn>(w, here).Count);
            Assert.Null(Window(boss, "SpawnSearch"));
        }
    }

    [Fact]
    public void The_beaker_panel_makes_a_beaker_with_the_chosen_reagent_and_a_grenade()
    {
        var (w, boss, _) = Start(this);
        using (w)
        {
            mob bossMob = w.MobOf(boss);
            turf here = In(w, () => get_turf(bossMob));
            int before = On<obj_item_reagent_containers_cup_beaker>(w, here).Count;

            boss.Session.DevCommand("admin-verb beaker_panel");
            w.Run(Second / 2);
            UiWindowState panel = Window(boss, "BeakerPanel");
            Assert.NotNull(panel);

            UiValue Info(string reagent, double amount) => Params(
                ("container", Text("/obj/item/reagent_containers/cup/beaker")),
                ("reagents", Params((reagent, UiValue.Of(amount)))));

            Act(w, boss, panel, "spawn", ("spawn_info", Info("/datum/reagent/water", 40)));
            List<obj_item_reagent_containers_cup_beaker> beakers = On<obj_item_reagent_containers_cup_beaker>(w, here);
            Assert.Equal(before + 1, beakers.Count);
            var made = (datum_reagents)In(w, () => beakers.Last().reagents);
            Assert.Equal(40, In(w, () => made.total_volume));
            Assert.Contains(In(w, () => Dm.each_cast<datum_reagent>(made.reagent_list).ToList()), r => r is datum_reagent_water);

            // more than the beaker holds: it grows to fit
            Act(w, boss, panel, "spawn", ("spawn_info", Info("/datum/reagent/water", 500)));
            var big = (datum_reagents)In(w, () => On<obj_item_reagent_containers_cup_beaker>(w, here).Last().reagents);
            Assert.Equal(500, In(w, () => big.total_volume));
            Assert.True(In(w, () => big.maximum_volume) >= 500);

            // a path that is no reagent container is not made
            int items = In(w, () => Dm.each<obj_item>(here.contents).Count());
            Act(w, boss, panel, "spawn", ("spawn_info", Params(("container", Text("/obj/item/bikehorn")), ("reagents", Params()))));
            Assert.Equal(items, In(w, () => Dm.each<obj_item>(here.contents).Count()));

            // a grenade of two beakers
            int grenades = On<obj_item_grenade_chem_grenade>(w, here).Count;
            Act(w, boss, panel, "spawngrenade",
                ("spawn_info", UiValue.ListOf(new[] { Info("/datum/reagent/water", 10), Info("/datum/reagent/consumable/sugar", 10) })),
                ("grenade_info", Params(("detonation_type", Text("normal")), ("detonation_timer", UiValue.Of(7)))));
            List<obj_item_grenade_chem_grenade> made2 = On<obj_item_grenade_chem_grenade>(w, here);
            Assert.Equal(grenades + 1, made2.Count);
            Assert.Equal(2, In(w, () => made2.Last().beakers.len));
            Assert.Equal(70f, In(w, () => made2.Last().det_time));
        }
    }

    [Fact]
    public void Select_equipment_previews_an_outfit_and_dresses_the_human_in_it()
    {
        var (w, boss, pleb) = Start(this);
        using (w)
        {
            mob plebMob = w.MobOf(pleb);
            boss.Session.DevCommand("admin-verb select_equipment Pleb");
            w.Run(Second / 2);
            UiWindowState window = Window(boss, "SelectEquipment");
            Assert.NotNull(window);

            Act(w, boss, window, "preview", ("path", Text("/datum/outfit/job/janitor")));
            Assert.Equal("/datum/outfit/job/janitor", window.Merged.Get("current_outfit").Text);
            Assert.Contains(window.Merged.Get("items").Items, i => i.Get("slot").Text == "Uniform" && i.Get("path").Text == "/obj/item/clothing/under/rank/civilian/janitor");

            Act(w, boss, window, "applyoutfit", ("path", Text("/datum/outfit/job/janitor")));
            // a human with something in the pockets is asked what to do with it
            UiWindowState alert = Window(boss, "AlertModal");
            if (alert != null)
                Act(w, boss, alert, "choose", ("choice", Text("Delete Them")));
            w.Run(Second);
            var human = (mob_living_carbon_human)plebMob;
            Assert.IsType<obj_item_clothing_under_rank_civilian_janitor>(In(w, () => human.w_uniform));
            Assert.IsType<obj_item_radio_headset_headset_srv>(In(w, () => human.ears));

            // a favourite is kept in the admin's preferences and sent back with the list
            Act(w, boss, window, "togglefavorite", ("path", Text("/datum/outfit/job/janitor")));
            Assert.Contains(window.Merged.Get("favorites").Items, f => f.Text == "/datum/outfit/job/janitor");
            Act(w, boss, window, "togglefavorite", ("path", Text("/datum/outfit/job/janitor")));
            Assert.DoesNotContain(window.Merged.Get("favorites").Items, f => f.Text == "/datum/outfit/job/janitor");

            // Naked undresses
            Act(w, boss, window, "applyoutfit", ("path", Text("/datum/outfit")));
            alert = Window(boss, "AlertModal");
            if (alert != null)
                Act(w, boss, alert, "choose", ("choice", Text("Delete Them")));
            Assert.Null(In(w, () => human.w_uniform));
        }
    }

    [Fact]
    public void The_outfit_manager_makes_an_outfit_the_editor_changes_a_slot_and_select_equipment_applies_it()
    {
        var (w, boss, pleb) = Start(this);
        using (w)
        {
            mob plebMob = w.MobOf(pleb);
            boss.Session.DevCommand("admin-verb outfit_manager");
            w.Run(Second / 2);
            UiWindowState manager = Window(boss, "OutfitManager");
            Assert.NotNull(manager);
            Assert.Empty(manager.Merged.Get("outfits").Items);

            // New opens the editor on a new outfit
            Act(w, boss, manager, "new");
            UiWindowState editor = Window(boss, "OutfitEditor");
            Assert.NotNull(editor);
            Assert.True(editor.Merged.Get("saveable").Truthy);

            // rename it
            Act(w, boss, editor, "rename");
            Submit(w, boss, "TextInputModal", Text("Party fit"));
            Assert.Equal("Party fit", editor.Merged.Get("outfit").Get("name").Text);

            // a click on the head slot asks for a head item
            Act(w, boss, editor, "click", ("slot", Text("head")));
            Submit(w, boss, "ListInputWindow", Text(Dm.str(typeof(obj_item_clothing_head_utility_hardhat))));
            UiValue head = editor.Merged.Get("outfit").Get("head");
            Assert.Equal("/obj/item/clothing/head/utility/hardhat", head.Get("path").Text);
            Assert.False(string.IsNullOrEmpty(head.Get("name").Text));

            // a slot that is no item slot is refused, a clear empties a slot
            Act(w, boss, editor, "clear", ("slot", Text("name")));
            Assert.Equal("Party fit", editor.Merged.Get("outfit").Get("name").Text);
            Act(w, boss, editor, "clear", ("slot", Text("head")));
            UiValue cleared = editor.Merged.Get("outfit").Get("head");
            Assert.True(cleared == null || cleared.IsNull || cleared.Get("path") == null || string.IsNullOrEmpty(cleared.Get("path").Text));
            Act(w, boss, editor, "click", ("slot", Text("head")));
            Submit(w, boss, "ListInputWindow", Text(Dm.str(typeof(obj_item_clothing_head_utility_hardhat))));
            Assert.Equal("/obj/item/clothing/head/utility/hardhat", editor.Merged.Get("outfit").Get("head").Get("path").Text);

            // save: the manager lists it
            Act(w, boss, editor, "save");
            Assert.False(editor.Merged.Get("saveable").Truthy);
            Assert.Equal(1, In(w, () => GLOB.custom_outfits.len));
            IReadOnlyList<UiValue> outfits = manager.Merged.Get("outfits").Items;
            Assert.Single(outfits);
            Assert.Equal("Party fit ", outfits[0].Get("name").Text);
            string outfitRef = outfits[0].Get("ref").Text;

            // Select Equipment lists it under Custom and applies it
            boss.Session.DevCommand("admin-verb select_equipment Pleb");
            w.Run(Second / 2);
            UiWindowState select = Window(boss, "SelectEquipment");
            Assert.NotNull(select);
            Assert.Contains(select.Merged.Get("custom_outfits").Items, e => e.Get("ref").Text == outfitRef && e.Get("category").Text == "Custom");
            Act(w, boss, select, "preview", ("path", Text(outfitRef)));
            Assert.Equal(outfitRef, select.Merged.Get("current_outfit").Text);
            Assert.Contains(select.Merged.Get("items").Items, i => i.Get("slot").Text == "Headgear");
            Act(w, boss, select, "applyoutfit", ("path", Text(outfitRef)));
            UiWindowState alert = Window(boss, "AlertModal");
            if (alert != null)
                Act(w, boss, alert, "choose", ("choice", Text("Delete Them")));
            w.Run(Second);
            Assert.IsType<obj_item_clothing_head_utility_hardhat>(In(w, () => ((mob_living_carbon_human)plebMob).head));

            // the manager edits and deletes it
            Act(w, boss, manager, "edit", ("outfit", Text(outfitRef)));
            Assert.Equal(2, boss.Session.Replica.UiWindows.Values.Count(v => v.Interface == "OutfitEditor")); // a second editor on the same outfit
            Act(w, boss, manager, "delete", ("outfit", Text(outfitRef)));
            Assert.Equal(0, In(w, () => GLOB.custom_outfits.len));
            Assert.Empty(manager.Merged.Get("outfits").Items);
        }
    }

    [Fact]
    public void An_open_window_spawns_nothing_after_its_admin_deadmins()
    {
        var (w, boss, _) = Start(this);
        using (w)
        {
            mob bossMob = w.MobOf(boss);
            turf here = In(w, () => get_turf(bossMob));
            int before = On<obj_item_bikehorn>(w, here).Count;
            boss.Session.DevCommand("admin-verb spawn_atom /obj/item/bikehorn");
            boss.Session.DevCommand("admin-verb beaker_panel");
            w.Run(Second / 2);
            UiWindowState search = Window(boss, "SpawnSearch");
            UiWindowState beaker = Window(boss, "BeakerPanel");
            Assert.NotNull(search);
            Assert.NotNull(beaker);
            int beakersBefore = On<obj_item_reagent_containers_cup_beaker>(w, here).Count;

            boss.Session.DevCommand("admin-verb deadmin");
            w.Run(Second);
            Assert.Null(In(w, () => ((client)GLOB.directory["boss"]).holder));
            boss.Session.UiAct(search.Window, "spawn", Params(("type", Text("/obj/item/bikehorn")), ("amount", UiValue.Of(3))));
            boss.Session.UiAct(beaker.Window, "spawn", Params(("spawn_info", Params(("container", Text("/obj/item/reagent_containers/cup/beaker")),
                ("reagents", Params(("/datum/reagent/water", UiValue.Of(10))))))));
            w.Run(Second);
            Assert.Equal(before, On<obj_item_bikehorn>(w, here).Count);
            Assert.Equal(beakersBefore, On<obj_item_reagent_containers_cup_beaker>(w, here).Count);
        }
    }

    [Fact]
    public void An_outfit_goes_through_its_json_and_back()
    {
        var (w, _, _) = Start(this);
        using (w)
        {
            In(w, () =>
            {
                var janitor = Dm.@new<datum_outfit_job_janitor>();
                string json = Dm.json_encode(janitor.get_json_data());
                var copy = Dm.@new<datum_outfit>();
                Assert.True(Dm.truthy(copy.load_from((DmList)Dm.json_decode(json))));
                Assert.Equal(janitor.name, copy.name);
                Assert.Equal(janitor.uniform, copy.uniform);
                Assert.Equal(janitor.belt, copy.belt);
                Assert.Equal(janitor.ears, copy.ears);
                var third = Dm.@new<datum_outfit>();
                third.copy_from(janitor);
                Assert.Equal(janitor.uniform, third.uniform);

                // pasted json: the contents and implants come back as types, a count is kept to a number within the spawn cap
                var pasted = Dm.@new<datum_outfit>();
                Assert.True(Dm.truthy(pasted.load_from((DmList)Dm.json_decode(
                    "{\"name\":\"Pasted\",\"backpack_contents\":{\"/obj/item/crowbar\":1000000000,\"/obj/item/wrench\":\"x\"},"
                    + "\"belt_contents\":{\"/obj/item/wrench\":2},\"implants\":[\"/obj/item/implant/tracking\",\"/no/such/type\"]}"))));
                Assert.Equal((float)ADMIN_SPAWN_CAP, Dm.num(pasted.backpack_contents[typeof(obj_item_crowbar)]));
                Assert.Equal(1f, Dm.num(pasted.backpack_contents[typeof(obj_item_wrench)]));
                Assert.Equal(2f, Dm.num(pasted.belt_contents[typeof(obj_item_wrench)]));
                Assert.Equal(1, pasted.implants.len);
                Assert.True(Dm.truthy(Dm.@in(typeof(obj_item_implant_tracking), pasted.implants)));
                return 0;
            });
        }
    }
}

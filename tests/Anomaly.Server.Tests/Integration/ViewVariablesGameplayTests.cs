using System.IO;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// D362 AD2: tg's View Variables through the real server, in the client's ViewVariables window (DV912). An admin of the Host rank opens a
/// mob's variables from the console, edits its name through tg's prompts, marks and tags it, follows a var's link to another window,
/// edits a list and deletes an object; a moderator (no +VAREDIT) sees the window but cannot edit; a player gets no window.
/// </summary>
public sealed class ViewVariablesGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-vv-" + Guid.NewGuid().ToString("N"));

    public ViewVariablesGameplayTests()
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
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"),
    };

    private static List<UiWindowState> Windows(RealHeadlessWorld.Player p, string @interface)
        => p.Session.Replica.UiWindows.Values.Where(v => v.Interface == @interface).ToList();

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => Windows(p, @interface).SingleOrDefault();

    private static UiWindowState Vv(RealHeadlessWorld.Player p, string refText)
        => Windows(p, "ViewVariables").SingleOrDefault(v => v.Merged.Get("ref").Text == refText);

    private static UiValue Row(UiWindowState vv, string name) => vv.Merged.Get("vars").Items.SingleOrDefault(r => r.Get("name").Text == name);

    private static T In<T>(RealHeadlessWorld w, Func<T> read)
    {
        using (w.World.Enter())
            return read();
    }

    [Fact]
    public void An_admin_views_edits_marks_tags_and_deletes_through_the_view_variables_window()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(Second);

        mob modMob = In(w, () => ((client)GlobalProcs.GLOB.directory["mod"]).mob);
        string modRef = In(w, () => Dm.@ref(modMob));

        // a player who is no admin cannot open it
        pleb.Session.DevCommand("admin-verb debug_variables Mod");
        w.Run(Second / 2);
        Assert.Empty(Windows(pleb, "ViewVariables"));

        // the window: tg's sorted vars without the hidden ones, the datum's dropdown, the flags
        boss.Session.DevCommand("admin-verb debug_variables Mod");
        w.Run(Second / 2);
        UiWindowState vv = Vv(boss, modRef);
        Assert.NotNull(vv);
        Assert.Equal("datum", Row(vv, "ckey").Get("edit").Text);
        Assert.Equal("\"mod\"", Row(vv, "ckey").Get("value").Text);
        Assert.Null(Row(vv, "vars")); // can_vv_get
        Assert.Null(Row(vv, "faction")); // GLOB.vv_var_blacklist
        List<string> names = vv.Merged.Get("vars").Items.Select(r => r.Get("name").Text).ToList();
        Assert.Equal(names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), names);
        Assert.Contains(vv.Merged.Get("dropdown").Items, o => o.Items[1].Text == "Mark Object");
        Assert.False(vv.Merged.Get("marked").Truthy);

        // E on name: autodetected text, tg's text prompt, the new name and the Var Edited flag
        Assert.True(boss.Session.UiAct(vv.Window, "datumedit", UiValue.ObjectOf(("var", UiValue.Of("name")))));
        w.Run(Second / 2);
        UiWindowState prompt = Window(boss, "TextInputModal");
        Assert.NotNull(prompt);
        Assert.True(boss.Session.UiAct(prompt.Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of("Edited Name")))));
        w.Run(Second / 2);
        Assert.Equal("Edited Name", In(w, () => modMob.name));
        vv = Vv(boss, modRef);
        Assert.True(vv.Merged.Get("varedited").Truthy);
        Assert.Equal("\"Edited Name\"", Row(vv, "name").Get("value").Text);

        // Mark Object and Tag Datum from the dropdown
        Assert.True(boss.Session.UiAct(vv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of("mark")))));
        Assert.True(boss.Session.UiAct(vv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of("tag")))));
        w.Run(Second / 2);
        Assert.Same(modMob, In(w, () => ((client)GlobalProcs.GLOB.directory["boss"]).holder.marked_datum));
        vv = Vv(boss, modRef);
        Assert.True(vv.Merged.Get("marked").Truthy);
        Assert.Equal(1, vv.Merged.Get("tagged").Number);

        // a var's link opens the window of its value: the mob's loc
        UiValue loc = Row(vv, "loc");
        string locRef = loc.Get("ref").Text;
        Assert.True(boss.Session.UiAct(vv.Window, "vars", UiValue.ObjectOf(("ref", UiValue.Of(locRef)))));
        w.Run(Second / 2);
        Assert.NotNull(Vv(boss, locRef));

        // a moderator has no +VAREDIT: the window opens, its edit does nothing
        mod.Session.DevCommand("admin-verb debug_variables Mod");
        w.Run(Second / 2);
        UiWindowState modVv = Vv(mod, modRef);
        Assert.NotNull(modVv);
        Assert.True(mod.Session.UiAct(modVv.Window, "datumedit", UiValue.ObjectOf(("var", UiValue.Of("name")))));
        w.Run(Second / 2);
        Assert.Null(Window(mod, "TextInputModal"));

        // a list's window: remove nulls, remove dupes
        DmList list = In(w, () => Dm.list("a", null, "a", "b"));
        string listRef = In(w, () => Dm.@ref(list));
        Assert.True(boss.Session.UiAct(vv.Window, "vars", UiValue.ObjectOf(("ref", UiValue.Of(listRef)))));
        w.Run(Second / 2);
        UiWindowState listVv = Vv(boss, listRef);
        Assert.NotNull(listVv);
        Assert.True(listVv.Merged.Get("is_list").Truthy);
        Assert.Equal(4, listVv.Merged.Get("vars").Items.Count);
        Assert.True(boss.Session.UiAct(listVv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of("listnulls")))));
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(listVv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of("listdupes")))));
        w.Run(Second / 2);
        Assert.Equal("a,b", In(w, () => Dm.jointext(list, ",")));
        Assert.True(boss.Session.UiAct(listVv.Window, "refresh", UiValue.ObjectOf())); // tg's list edits wait for Refresh
        w.Run(Second / 2);
        Assert.Equal(2, Vv(boss, listRef).Merged.Get("vars").Items.Count);

        // Delete: tg's confirmation, then the object is gone and its window closes
        obj_item thing = In(w, () => Dm.@new<obj_item_crowbar>(modMob.loc));
        string thingRef = In(w, () => Dm.@ref(thing));
        boss.Session.DevCommand("admin-verb debug_variables #" + In(w, () => thing.dm_id));
        w.Run(Second / 2);
        UiWindowState thingVv = Vv(boss, thingRef);
        Assert.NotNull(thingVv);
        Assert.True(boss.Session.UiAct(thingVv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of("delete")))));
        w.Run(Second / 2);
        UiWindowState confirm = Window(boss, "AlertModal");
        Assert.NotNull(confirm);
        Assert.True(boss.Session.UiAct(confirm.Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of("Yes")))));
        w.Run(Second / 2);
        Assert.True(In(w, () => GlobalProcs.QDELETED(thing)));
        Assert.Null(Vv(boss, thingRef));

        // tg's guards: no edit of a client's holder, ckey or key, of an admin datum, or of a protected global
        using (w.World.Enter())
        {
            var bossClient = (client)GlobalProcs.GLOB.directory["boss"];
            Assert.Equal(0f, Dm.num(Waiting.NoSleep(bossClient.vv_edit_var("holder", null))));
            Assert.Same(bossClient.holder, ((client)GlobalProcs.GLOB.directory["boss"]).holder);
            Assert.Equal(0f, Dm.num(Waiting.NoSleep(bossClient.holder.vv_edit_var("deadmined", 1))));
            Assert.Equal(0f, Dm.num(bossClient.holder.can_vv_get("href_token")));
            Assert.Equal(0f, Dm.num(Waiting.NoSleep(GlobalProcs.GLOB.vv_edit_var("VVlocked", null))));
            Assert.NotNull(GlobalProcs.GLOB.VVlocked);
        }
    }

    [Fact]
    public void An_admin_moves_a_mob_by_its_x_and_mass_edits_every_crowbar()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Join("Mod");
        w.Run(Second);

        mob modMob = In(w, () => ((client)GlobalProcs.GLOB.directory["mod"]).mob);
        string modRef = In(w, () => Dm.@ref(modMob));
        float startX = In(w, () => modMob.x);

        // E on x: the number prompt, then tg's /atom/movable/vv_edit_var teleports the mob instead of writing the raw field
        boss.Session.DevCommand("admin-verb debug_variables Mod");
        w.Run(Second / 2);
        UiWindowState vv = Vv(boss, modRef);
        Assert.True(boss.Session.UiAct(vv.Window, "datumedit", UiValue.ObjectOf(("var", UiValue.Of("x")))));
        w.Run(Second / 2);
        UiWindowState number = Window(boss, "NumberInputModal");
        Assert.NotNull(number);
        Assert.True(boss.Session.UiAct(number.Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of(startX + 1)))));
        w.Run(Second / 2);
        Assert.Equal(startX + 1, In(w, () => modMob.x));
        Assert.Same(In(w, () => GlobalProcs.get_turf(modMob)), In(w, () => modMob.loc));

        // Mass Edit of a crowbar's name: tg's confirmation, the strict type, the class, the text; both crowbars change
        obj_item first = In(w, () => Dm.@new<obj_item_crowbar>(modMob.loc));
        obj_item second = In(w, () => Dm.@new<obj_item_crowbar>(modMob.loc));
        string firstRef = In(w, () => Dm.@ref(first));
        boss.Session.DevCommand("admin-verb debug_variables #" + In(w, () => first.dm_id));
        w.Run(Second / 2);
        UiWindowState crowbarVv = Vv(boss, firstRef);
        Assert.True(boss.Session.UiAct(crowbarVv.Window, "massedit", UiValue.ObjectOf(("var", UiValue.Of("name")))));
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(Window(boss, "AlertModal").Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of("Yes")))));
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(Window(boss, "AlertModal").Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of("Strictly this type")))));
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(Window(boss, "ListInputWindow").Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of("Text")))));
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(Window(boss, "TextInputModal").Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of("Mass Crowbar")))));
        w.Run(Second / 2);
        Assert.Equal("Mass Crowbar", In(w, () => first.name));
        Assert.Equal("Mass Crowbar", In(w, () => second.name));
    }

    [Fact]
    public void An_admin_uses_the_header_links_to_rotate_rename_hurt_and_tweak()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Join("Mod");
        w.Run(Second);

        mob_living modMob = In(w, () => (mob_living)((client)GlobalProcs.GLOB.directory["mod"]).mob);
        string modRef = In(w, () => Dm.@ref(modMob));
        obj_item crowbar = In(w, () => Dm.@new<obj_item_crowbar>(modMob.loc));
        string crowbarRef = In(w, () => Dm.@ref(crowbar));
        boss.Session.DevCommand("admin-verb debug_variables #" + In(w, () => crowbar.dm_id));
        w.Run(Second / 2);
        UiWindowState vv = Vv(boss, crowbarRef);

        // the header's lines carry links: the name, the << dir >> line, the item's DAMTYPE / FORCE line
        UiValue header = vv.Merged.Get("header");
        Assert.Contains(header.Items, line => line.Kind == UiValueKind.Array && line.Items.Any(p => p.Kind == UiValueKind.Array && p.Items[1].Text == "rotate"));
        Assert.Contains(header.Items, line => line.Kind == UiValueKind.Array && line.Items.Any(p => p.Kind == UiValueKind.Array && p.Items[1].Text == "tweak"));

        // >> turns the atom 45 degrees clockwise
        float startDir = In(w, () => crowbar.dir);
        Assert.True(boss.Session.UiAct(vv.Window, "rotate", UiValue.ObjectOf(("dir", UiValue.Of("right")))));
        w.Run(Second / 2);
        Assert.Equal(Dm.turn(startDir, -45), In(w, () => crowbar.dir));

        // the name link is tg's automatic rename
        Assert.True(boss.Session.UiAct(Vv(boss, crowbarRef).Window, "option", UiValue.ObjectOf(("key", UiValue.Of(Defines.VV_HK_AUTO_RENAME)))));
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(Window(boss, "TextInputModal").Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of("Bent Bar")))));
        w.Run(Second / 2);
        Assert.Equal("Bent Bar", In(w, () => crowbar.name));

        // FORCE: the number prompt sets the item's force
        Assert.True(boss.Session.UiAct(Vv(boss, crowbarRef).Window, "tweak", UiValue.ObjectOf(("var", UiValue.Of("force")))));
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(Window(boss, "NumberInputModal").Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of(33)))));
        w.Run(Second / 2);
        Assert.Equal(33f, In(w, () => crowbar.force));

        // BRUTE on a mob's header deals that much brute damage
        boss.Session.DevCommand("admin-verb debug_variables Mod");
        w.Run(Second / 2);
        float bruteBefore = In(w, () => Dm.num(modMob.get_brute_loss()));
        Assert.True(boss.Session.UiAct(Vv(boss, modRef).Window, "damage", UiValue.ObjectOf(("type", UiValue.Of("brute")))));
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(Window(boss, "NumberInputModal").Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of(10)))));
        w.Run(Second / 2);
        Assert.Equal(bruteBefore + 10, In(w, () => Dm.num(modMob.get_brute_loss())));
    }

    [Fact]
    public void An_admin_lists_tagged_datums_marks_one_and_untags_it()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Join("Mod");
        w.Run(Second);

        mob modMob = In(w, () => ((client)GlobalProcs.GLOB.directory["mod"]).mob);
        obj_item crowbar = In(w, () => Dm.@new<obj_item_crowbar>(modMob.loc));
        string crowbarRef = In(w, () => Dm.@ref(crowbar));
        boss.Session.DevCommand("admin-verb debug_variables #" + In(w, () => crowbar.dm_id));
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(Vv(boss, crowbarRef).Window, "option", UiValue.ObjectOf(("key", UiValue.Of(Defines.VV_HK_TAG)))));
        w.Run(Second / 2);

        // View Tags: one row, the crowbar, with its coordinates; not marked
        boss.Session.DevCommand("admin-verb display_tags");
        w.Run(Second / 2);
        UiWindowState tags = Window(boss, "ViewTags");
        Assert.NotNull(tags);
        UiValue row = Assert.Single(tags.Merged.Get("tags").Items);
        Assert.Equal(crowbarRef, row.Get("ref").Text);
        Assert.False(row.Get("marked").Truthy);
        Assert.False(string.IsNullOrEmpty(row.Get("coords").Text));

        // MARK makes it the marked datum and the row says so
        Assert.True(boss.Session.UiAct(tags.Window, "mark", UiValue.ObjectOf(("ref", UiValue.Of(crowbarRef)))));
        w.Run(Second / 2);
        Assert.Same(crowbar, In(w, () => ((client)GlobalProcs.GLOB.directory["boss"]).holder.marked_datum));
        Assert.True(Assert.Single(Window(boss, "ViewTags").Merged.Get("tags").Items).Get("marked").Truthy);

        // UNTAG removes it; the list is empty
        Assert.True(boss.Session.UiAct(Window(boss, "ViewTags").Window, "untag", UiValue.ObjectOf(("ref", UiValue.Of(crowbarRef)))));
        w.Run(Second / 2);
        Assert.Empty(Window(boss, "ViewTags").Merged.Get("tags").Items);
        Assert.Equal(0, In(w, () => Dm.length(((client)GlobalProcs.GLOB.directory["boss"]).holder.tagged_datums)));
    }

    [Fact]
    public void Closing_the_mass_removal_confirmation_removes_nothing()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(Second);
        obj_item crowbar = In(w, () => Dm.@new<obj_item_crowbar>(w.MobOf(boss).loc));
        string crowbarRef = In(w, () => Dm.@ref(crowbar));
        boss.Session.DevCommand("admin-verb debug_variables #" + In(w, () => crowbar.dm_id));
        w.Run(Second / 2);

        void StartMassRemoval()
        {
            Assert.True(boss.Session.UiAct(Vv(boss, crowbarRef).Window, "option", UiValue.ObjectOf(("key", UiValue.Of(Defines.VV_HK_MASS_REMOVECOMPONENT)))));
            w.Run(Second / 2);
            Assert.True(boss.Session.UiAct(Window(boss, "ListInputWindow").Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of("/datum/element/connect_loc")))));
            w.Run(Second / 2);
            if (Window(boss, "AlertModal")?.Merged.Get("title").Text == "Type detection")
            {
                Assert.True(boss.Session.UiAct(Window(boss, "AlertModal").Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of("Strictly this type")))));
                w.Run(Second / 2);
            }
            Assert.Equal("Mass Remove Confirmation", Window(boss, "AlertModal")?.Merged.Get("title").Text);
        }

        // a closed confirmation is no "Yes": the element's arguments are never asked
        StartMassRemoval();
        Assert.True(boss.Session.UiClose(Window(boss, "AlertModal").Window));
        w.Run(Second);
        Assert.Null(Window(boss, "NumberInputModal"));
        Assert.Null(Window(boss, "AlertModal"));

        // "Yes" goes on to the arguments
        StartMassRemoval();
        Assert.True(boss.Session.UiAct(Window(boss, "AlertModal").Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of("Yes")))));
        w.Run(Second);
        Assert.NotNull(Window(boss, "NumberInputModal"));
    }

    [Fact]
    public void The_log_and_savefile_datums_tg_protects_cannot_be_viewed_or_edited()
    {
        using var w = new RealHeadlessWorld(config: Config());
        w.Join("Boss");
        w.Run(Second);
        using (w.World.Enter())
        {
            foreach (datum d in new datum[] { GlobalProcs.logger, Dm.@new<datum_json_savefile>(), Dm.@new<datum_log_category>(), Dm.@new<datum_log_entry>() })
            {
                Assert.Equal(Dm.FALSE, d.can_vv_get("tag"));
                Assert.Equal(Dm.FALSE, d.CanProcCall("Destroy"));
                Assert.Equal(Dm.FALSE, Waiting.NoSleep(d.vv_edit_var("tag", "forged")));
                Assert.Null(d.tag);
            }
        }
    }
}

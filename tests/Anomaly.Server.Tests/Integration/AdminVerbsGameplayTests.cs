using System.IO;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// D362: tg's admin verb registry (SSadmin_verbs) and the Admin Verb Panel through the real server. An admin of the Host rank opens the
/// panel from the console (admin-verb) and sees the ported verbs, R_DEBUG ones too; a moderator's panel has no R_DEBUG verb; a verb
/// invoked from the panel and one typed with its mob argument open their windows; a player who is no admin gets nothing.
/// </summary>
public sealed class AdminVerbsGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminverbs-" + Guid.NewGuid().ToString("N"));

    public AdminVerbsGameplayTests()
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

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == @interface);

    private static List<string> VerbNames(UiWindowState panel) => panel.Merged.Get("verbs").Items.Select(v => v.Get("name").Text).ToList();

    [Fact]
    public void An_admin_opens_the_admin_verb_panel_and_runs_verbs_from_it_and_the_console()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(Second);

        using (w.World.Enter())
        {
            Assert.NotNull(GlobalProcs.SSadmin_verbs);
            Assert.Null(GlobalProcs.SSadmin_verbs.admins_pending_subsytem_init);
            // the verbs are the client's own (tg's add_verb of the verb proc), given at the association
            var bossClient = (client)GlobalProcs.GLOB.directory["boss"];
            Assert.True(Dm.@in("/client/proc/__avd_check_antagonists", bossClient.verbs));
            Assert.True(Dm.@in("/client/proc/__avd_dynamic_tester", bossClient.verbs));
            var modClient = (client)GlobalProcs.GLOB.directory["mod"];
            Assert.False(Dm.@in("/client/proc/__avd_dynamic_tester", modClient.verbs), "a moderator has no +DEBUG");
        }

        pleb.Session.DevCommand("admin-verb");
        w.Run(Second / 2);
        Assert.Null(Window(pleb, "AdminVerbPanel"));

        mod.Session.DevCommand("admin-verb");
        w.Run(Second / 2);
        List<string> modVerbs = VerbNames(Window(mod, "AdminVerbPanel"));
        Assert.Contains("Check Antagonists", modVerbs);
        Assert.DoesNotContain("Dynamic Tester", modVerbs);

        boss.Session.DevCommand("admin-verb");
        w.Run(Second / 2);
        UiWindowState panel = Window(boss, "AdminVerbPanel");
        List<string> bossVerbs = VerbNames(panel);
        Assert.Contains("Dynamic Tester", bossVerbs);
        Assert.Contains("Secrets", bossVerbs);
        UiValue skill = panel.Merged.Get("verbs").Items.Single(v => v.Get("name").Text == "Show Skill Panel");
        Assert.Equal("target_mob", skill.Get("arguments").Items.Single().Get("name").Text);

        // the panel's invoke runs the verb (Secrets opens its window)
        Assert.True(boss.Session.UiAct(panel.Window, "invoke", UiValue.ObjectOf(("verb_type", UiValue.Of("/datum/admin_verb/secrets")))));
        w.Run(Second / 2);
        Assert.NotNull(Window(boss, "Secrets"));

        // selecting a verb with a mob argument lists the mobs it may take
        Assert.True(boss.Session.UiAct(panel.Window, "select_verb", UiValue.ObjectOf(("verb_type", UiValue.Of("/datum/admin_verb/show_skill_panel")))));
        w.Run(Second / 2);
        Assert.Contains(Window(boss, "AdminVerbPanel").Merged.Get("targets").Items, t => t.Get("ckey").Text == "mod");

        // invoked with its argument filled in the panel: the target's ref, as the window sends it
        string modRef = Window(boss, "AdminVerbPanel").Merged.Get("targets").Items.First(t => t.Get("ckey").Text == "mod").Get("ref").Text;
        Assert.True(boss.Session.UiAct(panel.Window, "invoke", UiValue.ObjectOf(("verb_type", UiValue.Of("/datum/admin_verb/show_skill_panel")),
            ("args", UiValue.ObjectOf(("target_mob", UiValue.Of(modRef)))))));
        w.Run(Second / 2);
        UiWindowState skills = Window(boss, "SkillPanel");
        Assert.NotNull(skills);
        Assert.True(boss.Session.UiClose(skills.Window));
        w.Run(Second / 2);
        Assert.Null(Window(boss, "SkillPanel"));

        // typed with its argument: the skill panel of Mod
        boss.Session.DevCommand("admin-verb show_skill_panel Mod");
        w.Run(Second / 2);
        Assert.NotNull(Window(boss, "SkillPanel"));

        // a moderator cannot run an R_DEBUG verb by typing it
        mod.Session.DevCommand("admin-verb dynamic_tester");
        w.Run(Second / 2);
        Assert.Null(Window(mod, "DynamicTester"));

        // the panel's verb closes it when it is open
        boss.Session.DevCommand("admin-verb admin_verb_panel");
        w.Run(Second / 2);
        Assert.Null(Window(boss, "AdminVerbPanel"));
    }

    [Fact]
    public void Admins_talk_in_asay_set_a_notice_deadmin_readmin_and_reload()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        var modChat = new List<ServerText>();
        mod.Client.ServerTextReceived += modChat.Add;
        var plebChat = new List<ServerText>();
        pleb.Client.ServerTextReceived += plebChat.Add;
        w.Run(4 * Second);

        // ASay: every admin hears it, a pinged admin's name is underlined; a player hears nothing
        boss.Session.DevCommand("admin-verb cmd_admin_say hello @mod");
        w.Run(Second / 2);
        Assert.Contains(modChat, t => t.Html != null && t.Html.Contains("hello <u>@mod</u>", StringComparison.Ordinal) && t.Html.Contains("ADMIN:", StringComparison.Ordinal));
        Assert.DoesNotContain(plebChat, t => t.Html != null && t.Html.Contains("hello", StringComparison.Ordinal));

        // DSay: the dead hear it under the admin's rank; admins with dead chat on hear it too
        boss.Session.DevCommand("admin-verb dsay boo");
        w.Run(Second / 2);
        Assert.Contains(modChat, t => t.Html != null && t.Html.Contains("DEAD:", StringComparison.Ordinal) && t.Html.Contains("boo", StringComparison.Ordinal));

        // Set Admin Notice: the text prompt, then everyone reads it and it is kept for new players
        boss.Session.DevCommand("admin-verb set_admin_notice");
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(Window(boss, "TextInputModal").Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of("Be nice")))));
        w.Run(Second / 2);
        Assert.Contains(plebChat, t => t.Html != null && t.Html.Contains("Admin Notice:", StringComparison.Ordinal) && t.Html.Contains("Be nice", StringComparison.Ordinal));
        using (w.World.Enter())
            Assert.Equal("Be nice", GlobalProcs.GLOB.admin_notice);

        // Stop All Playing Sounds and Reload Admins run (the reload asks first); the admins stay admins
        boss.Session.DevCommand("admin-verb stop_sounds");
        boss.Session.DevCommand("admin-verb reload_admins");
        w.Run(Second / 2);
        Assert.True(boss.Session.UiAct(Window(boss, "AlertModal").Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of("Yes")))));
        w.Run(Second / 2);
        Assert.Contains(modChat, t => t.Html != null && t.Html.Contains("manually reloaded admins", StringComparison.Ordinal));
        using (w.World.Enter())
            Assert.NotNull(((client)GlobalProcs.GLOB.directory["mod"]).holder);

        // DeAdmin sheds the powers; readmin brings them back; a player's readmin does nothing
        mod.Session.DevCommand("admin-verb deadmin");
        w.Run(Second / 2);
        using (w.World.Enter())
            Assert.Null(((client)GlobalProcs.GLOB.directory["mod"]).holder);
        mod.Session.DevCommand("readmin");
        pleb.Session.DevCommand("readmin");
        w.Run(Second / 2);
        using (w.World.Enter())
        {
            Assert.NotNull(((client)GlobalProcs.GLOB.directory["mod"]).holder);
            Assert.Null(((client)GlobalProcs.GLOB.directory["pleb"]).holder);
        }
        Assert.Contains(modChat, t => t.Html != null && t.Html.Contains("You are now an admin.", StringComparison.Ordinal));
    }

    private string AdminsFile => Path.Combine(_folder, "admins.txt");

    // Reload Admins as the host runs it: the verb asks first
    private static void ReloadAdmins(RealHeadlessWorld w, RealHeadlessWorld.Player admin)
    {
        admin.Session.DevCommand("admin-verb reload_admins");
        w.Run(Second / 2);
        Assert.True(admin.Session.UiAct(Window(admin, "AlertModal").Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of("Yes")))));
        w.Run(Second / 2);
    }

    private static bool IsAdmin(RealHeadlessWorld w, string ckey)
    {
        using (w.World.Enter())
            return ((client)GLOB.directory[ckey]).holder != null;
    }

    [Fact]
    public void Reload_Admins_reads_the_admin_files_from_disk_again()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Join("Pleb");
        w.Run(Second);
        Assert.False(IsAdmin(w, "pleb"));

        // a line added to the file makes a connected player an admin without a restart; one removed takes the rank away
        File.WriteAllText(AdminsFile, "Boss = Host\nPleb = Moderator\n");
        ReloadAdmins(w, boss);
        Assert.True(IsAdmin(w, "pleb"));
        File.WriteAllText(AdminsFile, "Boss = Host\n");
        ReloadAdmins(w, boss);
        Assert.False(IsAdmin(w, "pleb"));

        // a file that is gone leaves the admins the world had
        File.Delete(AdminsFile);
        ReloadAdmins(w, boss);
        Assert.True(IsAdmin(w, "boss"));
    }

    // the click of a link of the admin holder (the player panel's and the chat's): the call of the Topic that the admin's href reaches
    private static void Click(RealHeadlessWorld w, RealHeadlessWorld.Player who, string query)
    {
        using (w.World.Enter())
        {
            client admin = (client)GLOB.directory[who.Name.ToLowerInvariant()];
            DmList href = Dm.params2list($"_src_=holder;{HrefToken(forceGlobal: Dm.TRUE)};{query}");
            World.Current.usr = admin.mob;
            Waiting.NoSleep(admin.holder.Topic("?" + query, href));
        }
        w.Run(Second / 2);
    }

    [Fact]
    public void The_coordinate_jump_link_jumps_the_admin_and_an_untranslated_link_says_it_is_not_available()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        var bossChat = new List<ServerText>();
        boss.Client.ServerTextReceived += bossChat.Add;
        w.Run(4 * Second);

        // the JMP link of an admin message
        (int x, int y, int z) = In(w, () =>
        {
            turf at = get_turf(w.MobOf(boss));
            return ((int)at.x + 3, (int)at.y + 2, (int)at.z);
        });
        string query = $"adminplayerobservecoodjump=1;X={x};Y={y};Z={z}";
        Click(w, boss, query);
        Assert.Equal((x, y, z), In(w, () => { turf at = get_turf(w.MobOf(boss)); return ((int)at.x, (int)at.y, (int)at.z); }));

        // a moderator has R_ADMIN, which the verb needs
        Click(w, mod, query);
        Assert.Equal((x, y, z), In(w, () => { turf at = get_turf(w.MobOf(mod)); return ((int)at.x, (int)at.y, (int)at.z); }));

        // the player panel's Ban button (the ban panel is not translated) and a key tg has and the port has not: the admin is told
        Click(w, boss, "newbankey=Mod");
        Assert.Contains(bossChat, t => t.Html != null && t.Html.Contains("is not available yet", StringComparison.Ordinal) && t.Html.Contains("ban panel", StringComparison.Ordinal));
        bossChat.Clear();
        Click(w, boss, "unbanid=1");
        Assert.Contains(bossChat, t => t.Html != null && t.Html.Contains("is not available yet", StringComparison.Ordinal));
    }

    [Fact]
    public void Atom_ProcCall_lists_mobs_objects_turfs_and_areas_as_its_targets()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        (string mobRef, string turfRef, string areaRef) = In(w, () =>
        {
            mob me = w.MobOf(boss);
            var made = Dm.@new<area>(); // the test room has no area in the game's list of them
            require_area_resort();
            return (Dm.str(REF(me)), Dm.str(REF(get_turf(me))), Dm.str(REF(made)));
        });

        boss.Session.DevCommand("admin-verb");
        w.Run(Second / 2);
        UiWindowState panel = Window(boss, "AdminVerbPanel");
        Assert.NotNull(panel);
        Assert.True(boss.Session.UiAct(panel.Window, "select_verb", UiValue.ObjectOf(("verb_type", UiValue.Of("/datum/admin_verb/call_proc_datum")))));
        w.Run(Second / 2);
        List<string> targets = Window(boss, "AdminVerbPanel").Merged.Get("targets").Items.Select(t => t.Get("ref").Text).ToList();
        Assert.Contains(mobRef, targets);
        Assert.Contains(turfRef, targets);
        Assert.Contains(areaRef, targets);
    }
}

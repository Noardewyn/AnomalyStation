using System.IO;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The admin's Player Panel list and individual player panel through the real server, in the client's PlayersPanel and PlayerPanel
/// windows (DV912): an admin sees a second player in the list, opens that player's panel and uses Heal, Jump to, Get, Subtle
/// message and Mute through the panel's ui_act; a player without R_ADMIN gets no window.
/// </summary>
public sealed class PlayerPanelGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-pp-" + Guid.NewGuid().ToString("N"));

    public PlayerPanelGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING

            Name = Jester
            Include = FUN
            Exclude =
            Edit =
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nJester = Jester\n");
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

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface)
        => p.Session.Replica.UiWindows.Values.Where(v => v.Interface == @interface).SingleOrDefault();

    private static T In<T>(RealHeadlessWorld w, Func<T> read)
    {
        using (w.World.Enter())
            return read();
    }

    private static UiValue Params(params (string Key, UiValue Value)[] pairs) => UiValue.ObjectOf(pairs);

    [Fact]
    public void An_admin_lists_players_opens_a_panel_and_uses_its_links()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(Second);

        mob plebMob = In(w, () => ((client)GlobalProcs.GLOB.directory["pleb"]).mob);
        mob bossMob = In(w, () => ((client)GlobalProcs.GLOB.directory["boss"]).mob);
        string plebRef = In(w, () => Dm.str(GlobalProcs.REF(plebMob)));

        // a player who is no admin gets no window
        pleb.Session.DevCommand("admin-verb cmd_player_panel");
        pleb.Session.DevCommand("admin-verb show_player_panel Boss");
        w.Run(Second / 2);
        Assert.Null(Window(pleb, "PlayersPanel"));
        Assert.Null(Window(pleb, "PlayerPanel"));

        // an admin whose rank lacks R_ADMIN is refused by the verbs' own right
        RealHeadlessWorld.Player jester = w.Join("Jester");
        w.Run(Second);
        jester.Session.DevCommand("admin-verb cmd_player_panel");
        jester.Session.DevCommand("admin-verb show_player_panel Pleb");
        w.Run(Second / 2);
        Assert.Null(Window(jester, "PlayersPanel"));
        Assert.Null(Window(jester, "PlayerPanel"));

        // the list shows both players, the second one with its key and a ref
        boss.Session.DevCommand("admin-verb cmd_player_panel");
        w.Run(Second / 2);
        UiWindowState list = Window(boss, "PlayersPanel");
        Assert.True(list != null, w.Out.ToString() + w.Err.ToString());
        Assert.True(list.Merged.Get("players").Items.Count > 0, list.Merged.ToJson());
        UiValue row = list.Merged.Get("players").Items.Single(r => string.Equals(r.Get("key").Text, "pleb", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(plebRef, row.Get("ref").Text);
        Assert.Contains("pleb", row.Get("filter").Text, StringComparison.OrdinalIgnoreCase);
        Assert.True(list.Merged.Get("players").Items.Count >= 2);

        // PP opens the individual panel of that row
        Assert.True(boss.Session.UiAct(list.Window, "pp", Params(("ref", UiValue.Of(plebRef)))));
        w.Run(Second / 2);
        UiWindowState panel = Window(boss, "PlayerPanel");
        Assert.NotNull(panel);
        Assert.Equal(plebRef, panel.Merged.Get("ref").Text);
        Assert.True(panel.Merged.Get("has_client").Truthy);
        Assert.Contains("carbon/human", panel.Merged.Get("mob_type").Text);

        // Heal revives a dead player
        In(w, () => { Waiting.NoSleep(((mob_living)plebMob).death()); return 0; });
        w.Run(Second / 2);
        Assert.Equal(Defines.DEAD, In(w, () => ((mob_living)plebMob).stat));
        Assert.True(boss.Session.UiAct(panel.Window, "revive", Params()));
        w.Run(Second);
        Assert.NotEqual(Defines.DEAD, In(w, () => ((mob_living)plebMob).stat));

        // Get brings the player to the admin; Jump to takes the admin back to the player
        Assert.NotSame(In(w, () => GlobalProcs.get_turf(bossMob)), In(w, () => GlobalProcs.get_turf(plebMob)));
        Assert.True(boss.Session.UiAct(panel.Window, "getmob", Params()));
        w.Run(Second / 2);
        Assert.Same(In(w, () => GlobalProcs.get_turf(bossMob)), In(w, () => GlobalProcs.get_turf(plebMob)));
        In(w, () =>
        {
            turf at = GlobalProcs.get_turf(bossMob);
            Waiting.NoSleep(bossMob.forceMove(Builtins.locate(at.x + 3, at.y, at.z) ?? Builtins.locate(at.x - 3, at.y, at.z)));
            return 0;
        });
        Assert.NotSame(In(w, () => GlobalProcs.get_turf(plebMob)), In(w, () => GlobalProcs.get_turf(bossMob)));
        Assert.True(boss.Session.UiAct(panel.Window, "jumpto", Params()));
        w.Run(Second / 2);
        Assert.Same(In(w, () => GlobalProcs.get_turf(plebMob)), In(w, () => GlobalProcs.get_turf(bossMob)));

        // Mute IC toggles the player's mute and the panel's data follows
        Assert.True(boss.Session.UiAct(panel.Window, "mute", Params(("mute_type", UiValue.Of(1)))));
        w.Run(Second / 2);
        Assert.Equal(1, (int)In(w, () => ((client)GlobalProcs.GLOB.directory["pleb"]).prefs.muted) & 1);
        Assert.Equal(1, (int)Window(boss, "PlayerPanel").Merged.Get("muted").Number & 1);

        // a mute type off the panel's list, or a link the panel does not have, changes nothing
        Assert.True(boss.Session.UiAct(panel.Window, "mute", Params(("mute_type", UiValue.Of(3)))));
        Assert.True(boss.Session.UiAct(panel.Window, "foo", Params(("mute_type", UiValue.Of(1)))));
        w.Run(Second / 2);
        Assert.Equal(1f, In(w, () => ((client)GlobalProcs.GLOB.directory["pleb"]).prefs.muted));

        // Subtle message opens tg's text prompt for the admin
        Assert.True(boss.Session.UiAct(panel.Window, "subtlemessage", Params()));
        w.Run(Second / 2);
        UiWindowState prompt = boss.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == "TextInputModal");
        Assert.NotNull(prompt);
    }

    [Fact]
    public void An_admin_messages_JMP_and_VV_links_work()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(Second);
        mob bossMob = In(w, () => ((client)GlobalProcs.GLOB.directory["boss"]).mob);
        turf target = In(w, () =>
        {
            turf at = GlobalProcs.get_turf(bossMob);
            return Builtins.locate(at.x + 3, at.y, at.z) ?? Builtins.locate(at.x - 3, at.y, at.z);
        });
        // the links reach the admin as tg's admin chat lines do: the server takes only a link it sent to that player
        string link = In(w, () => GlobalProcs.ADMIN_JMP(target));
        string vvLink = In(w, () => GlobalProcs.ADMIN_VV(target));
        In(w, () => { GlobalProcs.message_admins(link + " " + vvLink); return 0; });
        w.Run(Second / 2);
        string href = System.Text.RegularExpressions.Regex.Match(link, "href='([^']*)'").Groups[1].Value;
        Assert.Contains("adminplayerobservecoodjump=1", href);
        Assert.True(boss.Session.Topic(href));
        w.Run(Second / 2);
        Assert.Same(target, In(w, () => GlobalProcs.get_turf(bossMob)));

        // VV (a _src_=vars link) opens the view variables of the thing it names
        string vv = System.Text.RegularExpressions.Regex.Match(vvLink, "href='([^']*)'").Groups[1].Value;
        Assert.True(boss.Session.Topic(vv));
        w.Run(Second / 2);
        Assert.NotNull(Window(boss, "ViewVariables"));
    }

    [Fact]
    public void Show_occupants_opens_the_panel_of_the_player_in_a_closet()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(Second);
        mob plebMob = In(w, () => ((client)GlobalProcs.GLOB.directory["pleb"]).mob);
        obj_structure_closet closet = In(w, () =>
        {
            var c = Dm.@new<obj_structure_closet>(GlobalProcs.get_turf(plebMob));
            Waiting.NoSleep(plebMob.forceMove(c));
            return c;
        });

        boss.Session.DevCommand("admin-verb show_occupants_player_panel #" + In(w, () => closet.dm_id));
        w.Run(Second / 2);
        UiWindowState panel = Window(boss, "PlayerPanel");
        Assert.True(panel != null, w.Err.ToString());
        Assert.Equal(In(w, () => Dm.str(GlobalProcs.REF(plebMob))), panel.Merged.Get("ref").Text);
    }
}

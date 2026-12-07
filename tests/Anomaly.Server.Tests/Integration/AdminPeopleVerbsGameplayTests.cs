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
/// tg's people verbs of the admin tools (jumps and gets, Send Mob, the narrates, Subtle Message, Announce, Drop Everything, Rejuvenate,
/// Check Contents, OSay, the mute proc) as an admin of the Host rank runs them on a real server through the console's admin-verb
/// command: the verb's prompts are answered in their windows.
/// </summary>
public sealed class AdminPeopleVerbsGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminpeople-" + Guid.NewGuid().ToString("N"));

    public AdminPeopleVerbsGameplayTests()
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

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == @interface);

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // answers the player's open prompt window (TextInputModal, NumberInputModal, ListInputWindow) with its entry
    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.NotNull(window);
        Assert.True(p.Session.UiAct(window.Window, "submit", UiValue.ObjectOf(("entry", entry))));
        w.Run(Second / 2);
    }

    // the Yes or No button of the alert the verb asks
    private static void Choose(RealHeadlessWorld w, RealHeadlessWorld.Player p, string choice)
    {
        UiWindowState window = Window(p, "AlertModal");
        Assert.NotNull(window);
        Assert.True(p.Session.UiAct(window.Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of(choice)))));
        w.Run(Second / 2);
    }

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.Ordinal));

    [Fact]
    public void An_admin_jumps_to_coordinates_gets_a_mob_and_sends_it_to_an_area()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        mob bossMob = w.MobOf(boss), plebMob = w.MobOf(pleb);

        // Jump To Coordinate: the admin's own mob stands on the turf at the typed coordinates
        (float x, float y, float z) spot = In(w, () =>
        {
            turf at = get_turf(plebMob);
            turf next = locate(at.x + 2, at.y, at.z) ?? locate(at.x - 2, at.y, at.z);
            Assert.NotNull(next);
            return (next.x, next.y, next.z);
        });
        boss.Session.DevCommand($"admin-verb jump_to_coord {spot.x} {spot.y} {spot.z}");
        w.Run(Second / 2);
        Assert.Equal(spot, In(w, () => (get_turf(bossMob).x, get_turf(bossMob).y, get_turf(bossMob).z)));

        // Get Mob: Pleb comes to the admin's turf
        Assert.NotEqual(In(w, () => get_turf(plebMob)), In(w, () => get_turf(bossMob)));
        boss.Session.DevCommand("admin-verb get_mob Pleb");
        w.Run(Second / 2);
        Assert.Equal(In(w, () => get_turf(bossMob)), In(w, () => get_turf(plebMob)));

        // a bad coordinate moves nobody; Jump To Mob takes the admin back to where the mob stands
        boss.Session.DevCommand("admin-verb jump_to_coord 999 999 999");
        w.Run(Second / 2);
        Assert.Equal(In(w, () => get_turf(plebMob)), In(w, () => get_turf(bossMob)));
        (float x, float y, float z) away = In(w, () =>
        {
            turf other = locate(spot.x, spot.y + 3, spot.z) ?? locate(spot.x, spot.y - 3, spot.z);
            Assert.NotNull(other);
            return (other.x, other.y, other.z);
        });
        boss.Session.DevCommand($"admin-verb jump_to_coord {away.x} {away.y} {away.z}");
        w.Run(Second / 2);
        Assert.NotEqual(In(w, () => get_turf(plebMob)), In(w, () => get_turf(bossMob)));
        boss.Session.DevCommand("admin-verb jump_to_mob Pleb");
        w.Run(Second / 2);
        Assert.Equal(In(w, () => get_turf(plebMob)), In(w, () => get_turf(bossMob)));

        // Send Mob: the area is picked in a list window; the mob ends up in it (the test room's area list is sorted afresh, as the map
        // loading does for a real map)
        In(w, () => { require_area_resort(); return 0; });
        boss.Session.DevCommand("admin-verb send_mob Pleb");
        w.Run(Second / 2);
        UiWindowState list = Window(boss, "ListInputWindow");
        Assert.True(list != null, "areas " + In(w, () => Dm.length(get_sorted_areas())) + " " + In(w, () => string.Join(";", Dm.each_cast<area>(get_sorted_areas()).Select(a => Dm.str(a.name)))) + string.Join(",", boss.Session.Replica.UiWindows.Values.Select(v => v.Interface)));
        string areaName = list.Merged.Get("items").Items.Last().Text;
        Submit(w, boss, "ListInputWindow", UiValue.Of(areaName));
        Assert.Equal(areaName, In(w, () => Dm.str((get_area(plebMob) as area).name)));
    }

    [Fact]
    public void The_narrates_subtle_message_and_announce_reach_the_right_players()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> modChat = Listen(mod), plebChat = Listen(pleb);
        w.Run(4 * Second);

        // Global Narrate: everyone hears it after the format question
        boss.Session.DevCommand("admin-verb cmd_admin_world_narrate");
        w.Run(Second / 2);
        Submit(w, boss, "TextInputModal", UiValue.Of("The lights flicker."));
        Choose(w, boss, "No");
        Assert.True(Heard(plebChat, "The lights flicker."));
        Assert.True(Heard(modChat, "The lights flicker."));

        // Direct Narrate reaches its target, and the admins read the log line
        boss.Session.DevCommand("admin-verb cmd_admin_direct_narrate Pleb");
        w.Run(Second / 2);
        Submit(w, boss, "TextInputModal", UiValue.Of("You feel watched."));
        Choose(w, boss, "No");
        Assert.True(Heard(plebChat, "You feel watched."));

        // Subtle Message: the target hears the voice, the other admin only reads the admin notice
        boss.Session.DevCommand("admin-verb cmd_admin_subtle_message Pleb");
        w.Run(Second / 2);
        Submit(w, boss, "TextInputModal", UiValue.Of("Run."));
        Choose(w, boss, "No");
        Assert.True(Heard(plebChat, "You hear a voice in your head"));
        Assert.False(Heard(modChat, "You hear a voice in your head"));
        Assert.True(Heard(modChat, "SubtleMessage:"));
        Assert.False(Heard(plebChat, "SubtleMessage:"));

        // Announce: everyone gets the announcement under the admin's key
        boss.Session.DevCommand("admin-verb announce");
        w.Run(Second / 2);
        Submit(w, boss, "TextInputModal", UiValue.Of("The shuttle is coming."));
        Assert.True(Heard(plebChat, "The shuttle is coming."));
        Assert.True(Heard(plebChat, "From Boss"));
    }

    [Fact]
    public void Drop_everything_empties_the_hands_and_rejuvenate_heals_and_check_contents_lists_the_things()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> bossChat = Listen(boss);
        w.Run(4 * Second);
        var plebMob = (mob_living_carbon_human)w.MobOf(pleb);

        obj_item pen = In(w, () =>
        {
            var held = Dm.@new<obj_item_crowbar>(get_turf(plebMob));
            Assert.True(Dm.truthy(Waiting.NoSleep(plebMob.put_in_active_hand(held))));
            Waiting.NoSleep(plebMob.adjust_brute_loss(30));
            return held;
        });
        Assert.Equal(pen, In(w, () => plebMob.get_active_held_item()));
        Assert.True(In(w, () => Dm.num(plebMob.get_brute_loss())) > 0);

        // Check Contents prints every thing the mob carries, with its VV and TAG links
        boss.Session.DevCommand("admin-verb cmd_check_contents Pleb");
        w.Run(Second / 2);
        Assert.True(Heard(bossChat, "crowbar"));

        // Drop Everything asks first; No does nothing, Yes empties the hands
        boss.Session.DevCommand("admin-verb drop_everything Pleb");
        w.Run(Second / 2);
        Choose(w, boss, "No");
        Assert.Equal(pen, In(w, () => plebMob.get_active_held_item()));
        boss.Session.DevCommand("admin-verb drop_everything Pleb");
        w.Run(Second / 2);
        Choose(w, boss, "Yes");
        Assert.Null(In(w, () => plebMob.get_active_held_item()));
        Assert.True(In(w, () => pen.loc is turf));

        // Rejuvenate heals the damage
        boss.Session.DevCommand("admin-verb cmd_admin_rejuvenate Pleb");
        w.Run(Second);
        Assert.Equal(0f, In(w, () => Dm.num(plebMob.get_brute_loss())));
    }

    [Fact]
    public void The_mute_proc_toggles_the_flag_and_tells_the_player()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);

        using (w.World.Enter())
        {
            w.World.usr = w.MobOf(boss);
            var plebClient = (client)GLOB.directory["pleb"];
            Assert.Equal(0, (int)plebClient.prefs.muted & MUTE_OOC);

            cmd_admin_mute(plebClient, MUTE_OOC);
            Assert.Equal(MUTE_OOC, (int)plebClient.prefs.muted & MUTE_OOC);
            // by key, the way the player panel passes it, the second call lifts it
            cmd_admin_mute("pleb", MUTE_OOC);
            Assert.Equal(0, (int)plebClient.prefs.muted & MUTE_OOC);
            cmd_admin_mute(plebClient, MUTE_PRAY);
            Assert.Equal(MUTE_PRAY, (int)plebClient.prefs.muted & MUTE_PRAY);
            // a type the proc does not know changes nothing
            cmd_admin_mute(plebClient, 1 << 20);
            Assert.Equal(MUTE_PRAY, (int)plebClient.prefs.muted);
        }
        w.Run(Second / 2);
        Assert.True(Heard(plebChat, "You have been muted from OOC"));
        Assert.True(Heard(plebChat, "You have been unmuted from OOC"));
    }

    [Fact]
    public void Get_key_brings_the_chosen_player_to_the_admin()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        mob bossMob = w.MobOf(boss), plebMob = w.MobOf(pleb);
        In(w, () =>
        {
            turf at = get_turf(bossMob);
            Waiting.NoSleep(plebMob.forceMove(locate(at.x + 3, at.y, at.z) ?? locate(at.x - 3, at.y, at.z)));
            return 0;
        });
        w.Run(Second / 2);
        Assert.NotEqual(In(w, () => get_turf(bossMob)), In(w, () => get_turf(plebMob)));

        boss.Session.DevCommand("admin-verb get_key");
        w.Run(Second / 2);
        UiWindowState list = Window(boss, "ListInputWindow");
        Assert.NotNull(list);
        string[] entries = list.Merged.Get("items").Items.Select(i => i.Text).ToArray();
        Assert.True(entries.Count(t => t.Contains("pleb", StringComparison.OrdinalIgnoreCase)) == 1, string.Join(" | ", entries));
        string entry = entries.Single(t => t.Contains("pleb", StringComparison.OrdinalIgnoreCase));
        Submit(w, boss, "ListInputWindow", UiValue.Of(entry));
        Assert.Equal(In(w, () => get_turf(bossMob)), In(w, () => get_turf(plebMob)));
    }

    [Fact]
    public void A_moderator_cannot_use_osay_and_a_player_cannot_use_any_admin_verb()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        mob modMob = w.MobOf(mod), plebMob = w.MobOf(pleb);
        (turf modAt, turf plebAt) = In(w, () => (get_turf(modMob), get_turf(plebMob)));

        // OSay needs R_FUN, which the Moderator rank (ADMIN only) lacks: no prompt opens
        mod.Session.DevCommand("admin-verb object_say");
        w.Run(Second / 2);
        Assert.Null(Window(mod, "ListInputWindow"));
        Assert.Null(Window(mod, "TextInputModal"));

        // a player without a rank gets nothing from the people verbs
        pleb.Session.DevCommand("admin-verb get_mob Mod");
        pleb.Session.DevCommand("admin-verb cmd_admin_world_narrate");
        w.Run(Second / 2);
        Assert.Equal(modAt, In(w, () => get_turf(modMob)));
        Assert.Equal(plebAt, In(w, () => get_turf(plebMob)));
        Assert.Null(Window(pleb, "TextInputModal"));
    }

    [Fact]
    public void A_muted_player_cannot_speak_or_use_ooc()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);
        In(w, () =>
        {
            w.World.usr = w.MobOf(boss);
            var plebClient = (client)GLOB.directory["pleb"];
            cmd_admin_mute(plebClient, MUTE_IC);
            cmd_admin_mute(plebClient, MUTE_OOC);
            return 0;
        });

        pleb.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, "Testing one two", false));
        pleb.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Ooc, "brb", false));
        w.Run(Second);
        Assert.True(Heard(plebChat, "You cannot speak IC (muted)."));
        Assert.True(Heard(plebChat, "You cannot use OOC (muted)."));
    }
}

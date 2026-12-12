using System.IO;
using Anomaly.Client.Shared;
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
/// D430 through the real server (protocol version 109): a key bound on the client's Controls page to one of tg's keybinding datums the client has no
/// action of its own for sends the datum's name, and the server runs tg's keyDown for it: a bound emote key emotes, a target key moves the zone
/// selector; an admin's ghost opens a mob's player panel with Ctrl and a click (tg's admin_hotkeys.dm). The client's table of those datums is
/// the server's registry's.
/// </summary>
public sealed class KeybindingDatumGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-keybindings-" + Guid.NewGuid().ToString("N"));

    public KeybindingDatumGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), "Name = Host\nInclude = EVERYTHING\nExclude =\nEdit = EVERYTHING\n");
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config(ulong seed) => new()
    {
        Seed = seed, RoomWidth = 16, RoomHeight = 16, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = false,
    };

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // the datums the client does with an action of its own (moving, the say channels, the hands, the quick-equip keys, rest, combat mode, throw mode,
    // resist, the pet commands, the admin help, the fullscreen, the minimal HUD, closing the windows) and BYOND's screenshot keys
    private static readonly HashSet<string> ClientOwn = new(StringComparer.Ordinal)
    {
        "North", "South", "East", "West", "Upwards", "Downwards", "Say", "Radio", "OOC", "Me", "Pray",
        "quick_equip", "quick_equip_belt", "quick_equip_bag", "quick_equip_suit_storage", "quick_equip_lpocket", "quick_equip_rpocket",
        "resist", "rest", "toggle_combat_mode", "toggle_move_intent", "toggle_move_intent_alt", "toggle_throw_mode", "hold_throw_mode",
        "view_pet_commands", "stop_pulling", "swap_hands", "activate_inhand", "drop_item", "admin_help", "toggle_fullscreen", "minimal_hud",
        "close_every_ui", "quick screenshot", "screenshot as",
    };

    // tg's key name (full_key: Alt, Ctrl, Shift, then the key) as the client names it
    private static string ClientKey(string tg)
    {
        string mods = "";
        foreach (string mod in new[] { "Alt", "Ctrl", "Shift" })
            if (tg.Length > mod.Length && tg.StartsWith(mod, StringComparison.Ordinal))
                (mods, tg) = (mods + mod + "_", tg[mod.Length..]);
        string key = tg switch
        {
            [>= '0' and <= '9'] => "Key" + tg,
            _ when tg.StartsWith("Numpad", StringComparison.Ordinal) => "Kp" + tg[6..],
            ";" => "Semicolon", "-" => "Minus", "=" => "Equal", "`" => "Quoteleft",
            _ => tg,
        };
        return mods + key;
    }

    [Fact]
    public void TheClientsDatumsAreTheRegistrysWithTgsTitlesAndKeys()
    {
        using var w = new RealHeadlessWorld(config: Config(19088));
        w.Run(2);
        In(w, () =>
        {
            var problems = new List<string>();
            var table = TgKeybindings.All.ToDictionary(kb => kb.Name);
            foreach (object name in Dm.each(GLOB.keybindings_by_name))
            {
                var kb = (datum_keybinding)GLOB.keybindings_by_name[name];
                string n = Dm.str(name);
                if (!table.TryGetValue(n, out TgKeybinding mine))
                {
                    if (!ClientOwn.Contains(n))
                        problems.Add("no Controls row for " + n);
                    continue;
                }
                table.Remove(n);
                if (mine.Title != Dm.str(kb.full_name) || mine.Category != Dm.str(kb.category))
                    problems.Add($"{n}: '{mine.Title}' {mine.Category}, tg '{Dm.str(kb.full_name)}' {Dm.str(kb.category)}");
                var tgKeys = (kb.hotkey_keys == null ? Enumerable.Empty<object>() : Dm.each(kb.hotkey_keys)).Select(k => ClientKey(Dm.str(k))).ToHashSet();
                // DV1321: tg's admin F keys take Shift here, so the plain F keys stay the port's own
                string Tg(string key) => mine.Category == "ADMIN" ? key.Replace("Shift_", "") : key;
                foreach (string key in mine.ClassicKeys.Where(k => !tgKeys.Contains(Tg(k))))
                    problems.Add($"{n}: Classic TG's {key} is not tg's");
            }
            problems.AddRange(table.Keys.Select(n => "no datum named " + n));
            Assert.True(problems.Count == 0, string.Join("; ", problems));
            return 0;
        });
    }

    [Fact]
    public void ABoundEmoteKeyEmotesAndATargetKeyMovesTheZoneSelector()
    {
        using var w = new RealHeadlessWorld(config: Config(19089));
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var heard = new List<string>();
        alice.Client.ServerTextReceived += t => heard.Add(t.Html ?? "");
        w.Run(2 * Second);

        // Alice binds wave to K on her Controls page; K's press is the datum, which the client sends by name
        var keys = KeyBindings.Defaults();
        keys.Bind(TgKeybindings.All.Single(kb => kb.Name == "wave").Action, "K");
        TgKeybinding pressed = TgKeybindings.Of(keys.ActionOfPress("K", shift: false).Value);
        Assert.Equal("wave", pressed.Name);
        alice.Session.NamedKeybinding(pressed.Name);
        pressed = TgKeybindings.Of(keys.ActionOfPress("K", shift: false).Value);
        alice.Session.NamedKeybinding(pressed.Name, up: true); // an emote has no up: nothing more
        w.Run(Second);
        Assert.Contains(heard, h => h.Contains("waves", StringComparison.Ordinal)); // tg's emote shows the emoter its own message

        // Classic TG's keypad 8 is tg's head cycle: the zone selector goes to the head
        Assert.NotEqual(BODY_ZONE_HEAD, In(w, () => Dm.str(w.MobOf(alice).zone_selected)));
        TgKeybinding target = TgKeybindings.Of(KeyBindings.ClassicTg().ActionOfPress("Kp8", shift: false).Value);
        alice.Session.NamedKeybinding(target.Name, tile: (3, 3, 1));
        w.Run(Second / 2);
        Assert.Equal(BODY_ZONE_HEAD, In(w, () => Dm.str(w.MobOf(alice).zone_selected)));

        // a name no datum has does nothing, and the session goes on
        alice.Session.NamedKeybinding("no_such_key");
        w.Run(Second / 2);
        Assert.Equal(BODY_ZONE_HEAD, In(w, () => Dm.str(w.MobOf(alice).zone_selected)));
    }

    [Fact]
    public void AnAdminsGhostOpensAMobsPlayerPanelWithCtrlAndAClick()
    {
        using var w = new RealHeadlessWorld(config: Config(19090));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(2 * Second);
        mob plebMob = w.MobOf(pleb);

        // tg's admin key F5 (Aghost), sent by name, makes Boss's ghost
        boss.Session.NamedKeybinding("admin_ghost");
        w.Run(Second);
        Assert.IsType<mob_dead_observer>(In(w, () => (GLOB.directory["boss"] as client).mob));

        Assert.True(boss.Session.Click(In(w, () => plebMob.dm_id), ClickButton.Left, ClickModifiers.Ctrl));
        w.Run(Second);
        Assert.Contains(In(w, () => (GLOB.directory["boss"] as client).holder.player_panels.Values.ToList()), p => p.player == plebMob);

        // a plain player's Ctrl-click opens nothing: the admin key is the admin's alone
        pleb.Session.NamedKeybinding("admin_ghost");
        w.Run(Second);
        Assert.IsNotType<mob_dead_observer>(In(w, () => (GLOB.directory["pleb"] as client).mob));
    }
}

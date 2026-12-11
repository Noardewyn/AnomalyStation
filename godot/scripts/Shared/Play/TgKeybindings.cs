using System.Linq;

namespace Anomaly.Client.Shared;

// Owner: the Controls page and the keys (D53, D70). Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>One of tg's <c>/datum/keybinding</c> datums the client has no action of its own for, by its name in tg's <c>GLOB.keybindings_by_name</c>.</summary>
/// <param name="Name">tg's <c>name</c>, which the client sends (protocol version 109, <c>ActionKind.NamedKeybinding</c>).</param>
/// <param name="Title">tg's <c>full_name</c>, the Controls page's label.</param>
/// <param name="Category">tg's <c>category</c>: the Controls page's group.</param>
/// <param name="ClassicKeys">The keys the Classic TG preset gives it (<see cref="KeyBindings.ClassicTg"/>): tg's <c>hotkey_keys</c> in the client's key names, but those
/// the preset keeps for the port's own keys (DV1321).</param>
public sealed record TgKeybinding(string Name, string Title, string Category, params string[] ClassicKeys)
{
    /// <summary>The bindable action of this datum (<see cref="TgKeybindings.ActionOf"/>).</summary>
    public PlayAction Action { get; internal set; }
}

/// <summary>
/// D430: tg's keybinding datums run on the server, and the client's Controls page binds them: the datums the client has an action of its own for
/// (moving, the say channels, the hands, the quick-equip keys, rest, combat mode, throw mode, resist, the pet commands, the admin help, the
/// fullscreen, the minimal HUD, closing the windows) keep it; every other datum is listed here, bound to no key in the default and SS14 presets and to
/// tg's default key in Classic TG, and its key sends the datum's name (<c>PlaySession.NamedKeybinding</c>). Each is a <see cref="PlayAction"/> past the
/// named ones (<see cref="FirstAction"/> and on), so every binding rule of <see cref="KeyBindings"/> holds for it. tg's screenshot keys are BYOND's skin's
/// and are left out. A test keeps this table equal to the server's registry.
/// </summary>
public static class TgKeybindings
{
    /// <summary>The first datum's action; the named <see cref="PlayAction"/> members stay below it.</summary>
    public const int FirstAction = 1000;

    /// <summary>The emote category: one datum per emote key, unbound in tg (<c>init_emote_keybinds</c>).</summary>
    public const string EmoteCategory = "EMOTE";

    // tg: code/datums/keybinding/*.dm, in tg's order within each file
    private static readonly TgKeybinding[] Named =
    {
        // living.dm
        new("look up", "Look Up", "HUMAN", "L"),
        new("look down", "Look Down", "HUMAN", "Semicolon"),
        new("enable_combat_mode", "Enable Combat Mode", "HUMAN"), // tg's 4 and 1: the number row stays the belt bar's (DV1321)
        new("disable_combat_mode", "Disable Combat Mode", "HUMAN"),
        new("Give_Item", "Give item", "HUMAN"), // tg's G stays the crafting menu's (DV1321)
        new("stop_interactions", "Cancel Interactions", "HUMAN"),
        // mob.dm
        new("select_right_hand", "Swap to Right Hand", "HUMAN"),
        new("select_left_hand", "Swap to Left Hand", "HUMAN"),
        new("drop_item_specific", "Drop Item (Specific)", "HUMAN", "Ctrl_X"),
        new("target_head_cycle", "Target: Cycle head", "HUMAN", "Kp8"),
        new("target_head", "Target: Head", "HUMAN"),
        new("target_eyes", "Target: Eyes", "HUMAN", "Kp7"),
        new("target_mouths", "Target: Mouth", "HUMAN", "Kp9"),
        new("target_r_arm", "Target: Right arm", "HUMAN", "Kp4"),
        new("target_body_chest", "Target: Body", "HUMAN", "Kp5"),
        new("target_left_arm", "Target: Left arm", "HUMAN", "Kp6"),
        new("target_right_leg", "Target: Right leg", "HUMAN", "Kp1"),
        new("target_body_groin", "Target: Groin", "HUMAN", "Kp2"),
        new("target_left_leg", "Target: Left leg", "HUMAN", "Kp3"),
        new("block_movement", "Block movement", "HUMAN", "Alt"),
        // robot.dm: tg's 1, 2, 3 and Q are the belt bar's and the drop key's here (DV1321)
        new("module_one", "Toggle module 1", "ROBOT"),
        new("module_two", "Toggle module 2", "ROBOT"),
        new("module_three", "Toggle module 3", "ROBOT"),
        new("unequip_module", "Unequip module", "ROBOT"),
        new("undeploy", "Disconnect from shell", "AI", "Equal"),
        // artificial_intelligence.dm
        new("reconnect", "Reconnect to shell", "AI", "Minus"),
        // admin.dm: tg's ` stays the console's, and tg's F keys take Shift so the plain F keys stay the port's own (DV1321)
        new("Admin", "Admin say", "ADMIN", "Shift_F3"),
        new("admin_ghost", "Aghost", "ADMIN", "Shift_F5"),
        new("jump_to_ghost", "Jump to Aghost", "ADMIN", "Shift_F4"),
        new("player_panel_new", "Player Panel New", "ADMIN", "Shift_F6"),
        new("toggle_buildmode_self", "Toggle Buildmode Self", "ADMIN", "Shift_F7"),
        new("stealth_mode", "Stealth mode", "ADMIN", "Ctrl_Shift_F8"),
        new("invisimin", "Admin invisibility", "ADMIN", "Shift_F8"),
        new("dsay", "deadsay", "ADMIN", "Shift_F10"),
        new("deadmin", "Deadmin", "ADMIN"),
        new("readmin", "Readmin", "ADMIN"),
        new("view_tags", "View Tags", "ADMIN", "Shift_F9"),
        new("admin_verb_panel", "Admin Verb Panel", "ADMIN"),
    };

    // tg: code/_globalvars/lists/keybindings.dm:24 init_emote_keybinds, one per emote type's key (full_name: the key capitalized)
    private static readonly string[] EmoteKeys =
    {
        "aflap", "airguitar", "airquote", "alarm", "alert", "awesome", "backflip", "beckon", "beep", "blank", "blink", "blink_r", "bloop",
        "blueglow", "blush", "boop", "bounce", "bow", "bsod", "burp", "buzz", "buzz2", "chime", "chirp", "chitter", "choke", "chuckle", "circle", "clack",
        "clap", "clear", "cluck", "collapse", "confused", "cough", "crack", "crazy", "cross", "cry", "dance", "dap", "dead", "deathgasp", "dorfy",
        "download", "drool", "exhale", "eyebrow", "facepalm", "faint", "flap", "flare", "flash", "flicker", "flip", "friendcomputer", "frown",
        "gag", "gasp", "gaspshock", "giggle", "glare", "glasses", "glow", "gnarl", "grimace", "grin", "groan", "grumble", "gurgle", "halt", "hand",
        "handshake", "happy", "help", "hiss", "honk", "hop", "hug", "inhale", "jiggle", "jump", "kiss", "laugh", "light", "listen", "look", "me",
        "meow", "moan", "moo", "moodangry", "moodcat", "moodnone", "moodpout", "moodsad", "moodsmile", "moodsneaky", "mumble", "neutral", "nod",
        "noogie", "notice", "oink", "ooga", "pale", "ping", "point", "pout", "purr", "raise", "redglow", "roar", "roll", "rub", "sad", "salute",
        "scowl", "scratch", "scratchhead", "scream", "screech", "shake", "shiver", "shoesteal", "shrug", "shush", "sigh", "sign", "signal", "sit", "slap",
        "slit", "slowclap", "smile", "smug", "snap", "sneeze", "sniff", "snore", "spin", "squeak", "squint", "ssmile", "stare", "stretch", "sulk",
        "surrender", "sway", "swear", "tail", "tap", "taunt", "think", "thinking", "thumbsdown", "thumbsup", "tilt", "time", "tongue", "tremble",
        "trollface", "tunesing", "twitch", "twitch_s", "unsure", "veryhappy", "vibrate", "wag", "warble", "warn", "wave", "wheeze", "whicker",
        "whimper", "whistle", "wing", "wink", "woof", "wsmile", "yap", "yawn"
    };

    /// <summary>Every datum the Controls page binds, in its order: <see cref="Named"/>, then the emotes.</summary>
    public static readonly IReadOnlyList<TgKeybinding> All = Build();

    /// <summary>The actions of <see cref="All"/>, in the same order.</summary>
    public static readonly PlayAction[] Actions = All.Select(kb => kb.Action).ToArray();

    private static TgKeybinding[] Build()
    {
        TgKeybinding[] all = Named.Concat(EmoteKeys.Select(key => new TgKeybinding(key, char.ToUpperInvariant(key[0]) + key[1..], EmoteCategory))).ToArray();
        for (int i = 0; i < all.Length; i++)
            all[i].Action = (PlayAction)(FirstAction + i);
        return all;
    }

    /// <summary>The datum of <paramref name="action"/>, or null for a named action.</summary>
    public static TgKeybinding Of(PlayAction action)
    {
        int i = (int)action - FirstAction;
        return i >= 0 && i < All.Count ? All[i] : null;
    }

    /// <summary>The Controls page's heading of a category (tg's preferences page names them so too).</summary>
    public static string CategoryTitle(string category) => category switch
    {
        "HUMAN" => "tg: Human",
        "ROBOT" => "tg: Robot",
        "AI" => "tg: AI",
        "ADMIN" => "tg: Admin",
        EmoteCategory => "tg: Emotes",
        _ => "tg: " + category,
    };
}

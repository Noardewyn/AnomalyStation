// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/playsound.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Play Global Sound, Play Local Sound, Play Direct Mob Sound and Stop All Playing Sounds. Not translated: Play Internet Sound (it needs
// yt-dlp), its web_sound proc and cooldown, and Set Round End Sound (the port's round end does not play the sound).
// DEVIATION(DV1011): the sound an admin plays is one of the game's own sound files, picked by its path (tg: input as sound, a file the
// admin uploads from their computer, which the client cannot do); the prompt searches the files the server knows (SSsounds.all_sounds).

// tg: code/modules/admin/verbs/playsound.dm:219  ADMIN_VERB(stop_sounds, R_NONE, "Stop All Playing Sounds", "Stops all playing sounds for EVERYONE.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_stop_sounds : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        log_admin(Dm.text("[] stopped all currently playing sounds.", key_name(user)));
        message_admins(Dm.text("[] stopped all currently playing sounds.", key_name_admin(user)));
        foreach (object item in Dm.each(GLOB.player_list))
        {
            var player = (mob)item;
            Dm.output_to(player, sound(null)); // SEND_SOUND(player, sound(null)) (DIRECT_OUTPUT, rules 12)
            // player_client?.tgui_panel?.stop_music(): the chat panel's web music player, which comes with Play Internet Sound (AD13)
        }

        // CLIENT_COOLDOWN_RESET(GLOB, web_sound_cooldown): the internet sound's cooldown, with Play Internet Sound (AD13)
        // BLACKBOX_LOG_ADMIN_VERB("Stop All Playing Sounds"): the blackbox (not translated)
        await DmTask.CompletedTask;
    }
}

public static partial class GlobalProcs
{
    /// <summary>How many sound paths the picker offers at once.</summary>
    private const int MAX_SOUND_CHOICES = 200;

    /// <summary>Whether a text is the path of one of the game's own sounds (the files the server knows).</summary>
    public static bool is_game_sound(object path)
    {
        if (path is not string text || SSsounds == null)
            return false;
        if (SSsounds.all_sounds == null || Dm.length(SSsounds.all_sounds) == 0)
            SSsounds.find_all_available_sounds();
        return Dm.@in(text, SSsounds.all_sounds);
    }

    /// <summary>
    /// input(...) as null|sound: an admin picks one of the game's sound files. A text prompt takes the path or part of it (a path that is
    /// a file is taken as it is), and the files that contain the text are offered in a list. Null when cancelled or when nothing matches.
    /// </summary>
    public static async DmTask<object> pick_game_sound(object user, object message = null, object title = null)
    {
        if (SSsounds == null)
            return null;
        if (SSsounds.all_sounds == null || Dm.length(SSsounds.all_sounds) == 0)
            SSsounds.find_all_available_sounds();

        object typed = await tgui_input_text(user, message ?? "Enter the path of a sound, or part of it (sound/machines/...)", title ?? "Select a sound file", "sound/", encode: FALSE);
        if (typed == null)
            return null;
        string wanted = Dm.str(typed).Trim();
        if (wanted.Length == 0)
            return null;
        if (is_game_sound(wanted))
            return wanted;

        DmList matches = Dm.list();
        float found = 0;
        foreach (string path in Dm.each_cast<string>(SSsounds.all_sounds))
        {
            if (path.Contains(wanted, StringComparison.OrdinalIgnoreCase))
            {
                found++;
                if (found <= MAX_SOUND_CHOICES)
                    Dm.append(matches, path);
            }
        }
        if (found == 0)
        {
            await tgui_alert(user, Dm.text("No sound has \"[]\" in its path.", wanted), "Select a sound file", Dm.list("Ok"));
            return null;
        }
        if (found > MAX_SOUND_CHOICES)
        {
            await tgui_alert(user, Dm.text("[] sounds match: type more of the path.", found), "Select a sound file", Dm.list("Ok"));
            return null;
        }
        if (found == 1)
            return matches[1];
        return await tgui_input_list(user, "Select a sound", title ?? "Select a sound file", matches);
    }
}

// tg: code/modules/admin/verbs/playsound.dm:7  ADMIN_VERB(play_sound, R_SOUND, "Play Global Sound", "Play a sound to all connected players.", ADMIN_CATEGORY_FUN)
public partial class datum_admin_verb_play_sound : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_play_sound), "/datum/admin_verb/play_sound/proc/__avd_do_verb", "sound", VERB_ARG_TYPE_SOUND, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object sound_file = structured_args["sound"];
        if (!is_game_sound(sound_file))
            return;
        float freq = 1;
        object vol = await tgui_input_number(user, "What volume would you like the sound to play at?", max_value: 100);
        if (!Dm.truthy(vol))
            return;
        vol = Dm.clamp(Dm.num(vol), 1, 100);

        sound admin_sound = Dm.sound();
        admin_sound.file = Dm.resource(Dm.str(sound_file));
        admin_sound.priority = 250;
        admin_sound.channel = CHANNEL_ADMIN;
        admin_sound.frequency = freq;
        admin_sound.wait = 1;
        admin_sound.repeat = FALSE;
        admin_sound.status = SOUND_STREAM;
        admin_sound.volume = Dm.num(vol);

        object res = await tgui_alert(user, "Show the title of this song to the players?", "Play Sound", Dm.list("Yes", "No", "Cancel"));
        switch (Dm.str(res))
        {
            case "Yes":
                to_chat(Dm.world, span_boldannounce(Dm.text("An admin played: []", sound_file)), confidential: TRUE);
                break;
            case "Cancel":
                return;
        }

        log_admin(Dm.text("[] played sound []", key_name(user), sound_file));
        message_admins(Dm.text("[] played sound []", key_name_admin(user), sound_file));

        foreach (mob M in Dm.each<mob>(GLOB.player_list))
        {
            if (M.client == null)
                continue;
            float volume_modifier = Dm.num(M.client.prefs.read_preference(typeof(datum_preference_numeric_volume_sound_midi)));
            if (volume_modifier > 0)
            {
                admin_sound.volume = Dm.num(vol) * M.client.admin_music_volume * (volume_modifier / 100);
                Dm.output_to(M, admin_sound); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
                admin_sound.volume = Dm.num(vol);
            }
        }

        // BLACKBOX_LOG_ADMIN_VERB("Play Global Sound"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/verbs/playsound.dm:42  ADMIN_VERB(play_local_sound, R_SOUND, "Play Local Sound", "Plays a sound only you can hear.", ADMIN_CATEGORY_FUN)
public partial class datum_admin_verb_play_local_sound : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_play_local_sound), "/datum/admin_verb/play_local_sound/proc/__avd_do_verb", "sound", VERB_ARG_TYPE_SOUND, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object sound_file = structured_args["sound"];
        if (!is_game_sound(sound_file))
            return;
        log_admin(Dm.text("[] played a local sound []", key_name(user), sound_file));
        message_admins(Dm.text("[] played a local sound []", key_name_admin(user), sound_file));
        object volume = await tgui_input_number(user, "What volume would you like the sound to play at?", max_value: 100);
        playsound(get_turf(user.mob), Dm.resource(Dm.str(sound_file)), Dm.truthy(volume) ? volume : 50, FALSE);
        // BLACKBOX_LOG_ADMIN_VERB("Play Local Sound"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/verbs/playsound.dm:51  ADMIN_VERB(play_direct_mob_sound, R_SOUND, "Play Direct Mob Sound", "Play a sound directly to a mob.", ADMIN_CATEGORY_FUN)
public partial class datum_admin_verb_play_direct_mob_sound : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_play_direct_mob_sound), "/datum/admin_verb/play_direct_mob_sound/proc/__avd_do_verb", "sound", VERB_ARG_TYPE_SOUND, null, VERB_ARG_SOURCE_INPUT);
        ____register_verb_arg(typeof(datum_admin_verb_play_direct_mob_sound), "/datum/admin_verb/play_direct_mob_sound/proc/__avd_do_verb", "target", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object sound_file = structured_args["sound"];
        if (!is_game_sound(sound_file))
            return;
        var target = structured_args["target"] as mob;
        if (target == null)
            target = await tgui_input_list(user, "Choose a mob to play the sound to. Only they will hear it.", "Play Mob Sound", sort_names(GLOB.player_list) as DmList) as mob;
        if (target == null || QDELETED(target))
            return;
        log_admin(Dm.text("[] played a direct mob sound [] to [].", key_name(user), sound_file, key_name_admin(target)));
        message_admins(Dm.text("[] played a direct mob sound [] to [].", key_name_admin(user), sound_file, ADMIN_LOOKUPFLW(target)));
        object volume = await tgui_input_number(user, "What volume would you like the sound to play at?", max_value: 100);
        sound admin_sound = Dm.sound(Dm.resource(Dm.str(sound_file)));
        if (Dm.truthy(volume))
            admin_sound.volume = Dm.num(volume);
        Dm.output_to(target, admin_sound); // SEND_SOUND (DIRECT_OUTPUT, rules 12); tg sends the file and not the sound with the volume
        // BLACKBOX_LOG_ADMIN_VERB("Play Direct Mob Sound"): the blackbox (not translated)
    }
}

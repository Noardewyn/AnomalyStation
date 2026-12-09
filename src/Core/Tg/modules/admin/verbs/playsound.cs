// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/playsound.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Play Global Sound, Play Local Sound, Play Direct Mob Sound, Stop All Playing Sounds, Play Internet Sound with its web_sound proc and cooldown.
// Not translated: Set Round End Sound (the port's round end does not play the sound). DEVIATION(DV1070): web_sound asks the server's yt-dlp
// (Infrastructure/InternetSoundSeam.cs) for the metadata and the audio instead of shelling out and handing the clients the media site's URL; the
// clients get the track as an Ogg Vorbis file (client.play_music). DEVIATION(DV1071): what a media site writes (the title, the artist, the page's
// address, yt-dlp's error text) is escaped before it reaches a chat line, only an http(s) page is linked, and a track over 15 minutes or a live
// stream is refused; the download starts after the admin's confirmations, not before them (the metadata is fetched first, as tg does).
// DEVIATION(DV1039): the sound an admin plays is one of the game's own sound files, picked by its path (tg: input as sound, a file the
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
            player.client?.stop_music(); // player_client?.tgui_panel?.stop_music()
        }

        GLOB.web_sound_cooldown = 0; // CLIENT_COOLDOWN_RESET(GLOB, web_sound_cooldown)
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

public partial class datum_controller_global_vars
{
    /// When an internet sound ends, in the real-time clock's deciseconds (0: none plays)
    // tg: code/modules/admin/verbs/playsound.dm:67  GLOBAL_VAR_INIT(web_sound_cooldown, 0)
    public object web_sound_cooldown;

    // tg: code/modules/admin/verbs/playsound.dm:67  (GLOBAL_MANAGED(web_sound_cooldown, 0), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalweb_sound_cooldown()
    {
        web_sound_cooldown = 0;
        Dm.append(ref gvars_datum_init_order, "web_sound_cooldown");
    }
}

public static partial class GlobalProcs
{
    /// <summary>The longest a yt-dlp job may take before the proc gives up on it.</summary>
    private static async DmTask<InternetSoundResult> wait_for_internet_sound(IInternetSounds host, long job)
    {
        float deadline = Dm.num(Dm.world.time) + InternetSoundSeam.JobTimeout;
        while (Dm.num(Dm.world.time) < deadline)
        {
            InternetSoundResult result = host.Poll(job);
            if (result.Done)
                return result;
            await sleep(10);
        }

        host.Cancel(job);
        return new InternetSoundResult(true, "the server's sound fetcher did not answer in time", false, null, 0);
    }

    /// Takes an input from either proc/play_web_sound or the request manager and runs it through yt-dlp and prompts the user before playing it to the server.
    // tg: code/modules/admin/verbs/playsound.dm:70
    public static async DmTask web_sound(mob user = null, object input = null, object credit = null)
    {
        if (!Dm.truthy(check_rights(R_SOUND)))
            return;
        object ytdl = config.Get(typeof(datum_config_entry_string_invoke_youtubedl));
        if (!Dm.truthy(ytdl))
        {
            to_chat(user, span_boldwarning("yt-dlp was not configured, action unavailable"), confidential: TRUE); //Check config.txt for the INVOKE_YOUTUBEDL value
            return;
        }
        IInternetSounds host = InternetSoundSeam.Current;
        if (host == null)
        {
            to_chat(user, span_boldwarning("This server has no way to run yt-dlp, action unavailable"), confidential: TRUE);
            return;
        }

        uint web_sound_id = 0;
        bool stop_web_sounds = false;
        DmList music_extra_data = Dm.list();
        float duration = 0;
        if (Dm.istext(input))
        {
            // shell_url_scrub(input) is not needed: the URL goes to the program as one argument, never through a shell
            string url = Dm.str(input);
            if (url.Length > 2048 || !Dm.truthy(findtext(url, GLOB.is_http_protocol)))
            {
                to_chat(user, span_boldwarning("Non-http(s) URIs are not allowed."), confidential: TRUE);
                return;
            }

            InternetSoundResult looked_up = await wait_for_internet_sound(host, host.Begin(false, url));
            if (looked_up.BadJson)
            {
                to_chat(user, span_boldwarning("yt-dlp JSON parsing FAILED:"), confidential: TRUE);
                to_chat(user, span_warning(html_encode(looked_up.Error)), confidential: TRUE);
                return;
            }
            if (looked_up.Error != null || looked_up.Info == null)
            {
                to_chat(user, span_boldwarning("yt-dlp URL retrieval FAILED:"), confidential: TRUE);
                to_chat(user, span_warning(html_encode(looked_up.Error ?? "yt-dlp told nothing")), confidential: TRUE);
                return;
            }

            InternetSoundInfo data = looked_up.Info;
            string title = html_encode(data.Title);
            string webpage_url = title;
            if (!string.IsNullOrEmpty(data.WebpageUrl) && Dm.truthy(findtext(data.WebpageUrl, GLOB.is_http_protocol)))
                webpage_url = "<a href=\"" + html_encode(data.WebpageUrl) + "\">" + title + "</a>";
            music_extra_data["duration"] = DisplayTimeText(data.Seconds * 10);
            music_extra_data["link"] = data.WebpageUrl;
            music_extra_data["artist"] = data.Artist;
            music_extra_data["upload_date"] = data.UploadDate;
            music_extra_data["album"] = data.Album;
            duration = (float)(data.Seconds * 10);
            if (data.Seconds > InternetSoundSeam.MaxSeconds || data.Seconds <= 0)
            {
                to_chat(user, span_boldwarning(data.Seconds <= 0 ? "This server does not fetch a stream with no length." : Dm.text("This server does not fetch a sound over []: this one is [].", DisplayTimeText(InternetSoundSeam.MaxSeconds * 10), DisplayTimeText(duration))), confidential: TRUE);
                return;
            }
            if (duration > 10 * MINUTES)
            {
                if (!Dm.eq(await tgui_alert(user, "This song is over 10 minutes long. Are you sure you want to play it?", "Length Warning", Dm.list("No", "Yes", "Cancel")), "Yes"))
                    return;
            }
            object include_song_data = await tgui_alert(user, Dm.text("Show the title of and link to this song to the players?\n[]", copytext(data.Title, 1, 201)), "Song Info", Dm.list("Yes", "No", "Cancel"));
            switch (Dm.str(include_song_data))
            {
                case "Yes":
                    music_extra_data["title"] = data.Title;
                    music_extra_data["artist"] = data.Artist;
                    break;
                case "No":
                    music_extra_data["link"] = "[[HYPERLINK BLOCKED]]";
                    music_extra_data["title"] = "Untitled";
                    music_extra_data["artist"] = "Unknown";
                    music_extra_data["upload_date"] = "XX.YY.ZZZZ";
                    music_extra_data["album"] = "Default";
                    break;
                default: // "Cancel", null
                    return;
            }
            object credit_yourself = await tgui_alert(user, "Display who played the song?", "Credit Yourself", Dm.list("Yes", "No", "Cancel"));

            DmList to_chat_message = Dm.list();

            switch (Dm.str(credit_yourself))
            {
                case "Yes":
                    if (Dm.eq(include_song_data, "Yes"))
                        to_chat_message.Add(span_notice(Dm.text("[] played: []", html_encode(user.ckey), span_linkify(webpage_url))));
                    else
                        to_chat_message.Add(span_notice(Dm.text("[] played a sound.", html_encode(user.ckey))));
                    break;
                case "No":
                    if (Dm.eq(include_song_data, "Yes"))
                        to_chat_message.Add(span_notice(Dm.text("An admin played: []", span_linkify(webpage_url))));
                    else
                        to_chat_message.Add(span_notice("An admin played a sound."));
                    break;
                default: // "Cancel", null
                    return;
            }

            if (Dm.truthy(credit))
                to_chat_message.Add(span_notice(Dm.text("<br>[]", html_encode(credit))));

            // the download: the metadata above is what the admin confirmed, and the track is fetched only now
            if (!Dm.truthy(check_rights_for(user.client, R_SOUND))) // the admin may have been deadmined during the prompts
                return;
            to_chat(user, span_notice("Fetching the sound..."), confidential: TRUE);
            InternetSoundResult fetched = await wait_for_internet_sound(host, host.Begin(true, url));
            if (fetched.Error != null || fetched.SoundId == 0)
            {
                to_chat(user, span_boldwarning("yt-dlp download FAILED:"), confidential: TRUE);
                to_chat(user, span_warning(html_encode(fetched.Error ?? "yt-dlp left no file")), confidential: TRUE);
                return;
            }
            web_sound_id = fetched.SoundId;
            if (!Dm.truthy(check_rights_for(user.client, R_SOUND))) // the same, while the track was fetched
                return;

            DmList recipients = Dm.list();
            foreach (client client in Dm.each<client>(GLOB.clients))
            {
                if (Dm.num(client.prefs.read_preference(typeof(datum_preference_numeric_volume_sound_midi))) > 0)
                    recipients.Add(client);
            }
            if (user.client != null && !Dm.@in(user.client, recipients))
                recipients.Add(user.client);
            to_chat(recipients, fieldset_block(Dm.text("Now Playing: [] by []", span_bold(html_encode(music_extra_data["title"])), span_bold(html_encode(music_extra_data["artist"]))), jointext(to_chat_message, ""), "boxed_message"));

            // SSblackbox.record_feedback("nested tally", "played_url", 1, list("[user.ckey]", "[input]")): the blackbox (not translated)
            log_admin(Dm.text("[] played web sound: []", key_name(user), html_encode(input)));
            message_admins(Dm.text("[] played web sound: []", key_name(user), html_encode(input)));
        }
        else
        {
            //pressed ok with blank
            log_admin(Dm.text("[] stopped web sounds.", key_name(user)));

            message_admins(Dm.text("[] stopped web sounds.", key_name(user)));
            stop_web_sounds = true;
        }
        // tg: :164  the content URL the media site returned had to be http(s): the clients never read one, the server fetched the file
        if (web_sound_id != 0 || stop_web_sounds)
        {
            foreach (mob M in Dm.each<mob>(GLOB.player_list))
            {
                client C = M.client;
                if (C == null)
                    continue;
                float volume_modifier = Dm.num(C.prefs.read_preference(typeof(datum_preference_numeric_volume_sound_midi)));
                if (volume_modifier > 0)
                {
                    // Stops playing lobby music and admin loaded music automatically.
                    Dm.output_to(C, sound(null, channel: CHANNEL_LOBBYMUSIC)); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
                    Dm.output_to(C, sound(null, channel: CHANNEL_ADMIN));
                    if (!stop_web_sounds)
                        C.play_music(web_sound_id, (int)Math.Round(volume_modifier * C.admin_music_volume)); // C.tgui_panel?.play_music(web_sound_url, music_extra_data)
                    else
                        C.stop_music(); // C.tgui_panel?.stop_music()
                }
            }
        }

        GLOB.web_sound_cooldown = REALTIMEOFDAY() + duration; // CLIENT_COOLDOWN_START(GLOB, web_sound_cooldown, duration)

        // BLACKBOX_LOG_ADMIN_VERB("Play Internet Sound"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/verbs/playsound.dm:189  ADMIN_VERB(play_web_sound, R_SOUND, "Play Internet Sound", "Play a given internet sound to all players.", ADMIN_CATEGORY_FUN)
public partial class datum_admin_verb_play_web_sound : datum_admin_verb
{
    // tg: code/modules/admin/verbs/playsound.dm:186  ADMIN_VERB_CUSTOM_EXIST_CHECK: the verb exists only when INVOKE_YOUTUBEDL is set
    public override object __avd_check_should_exist() => Dm.truthy(config.Get(typeof(datum_config_entry_string_invoke_youtubedl))) ? TRUE : FALSE;

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // CLIENT_COOLDOWN_FINISHED(GLOB, web_sound_cooldown): (cd_source.cd_index <= REALTIMEOFDAY)
        if (!(Dm.num(GLOB.web_sound_cooldown) <= REALTIMEOFDAY()))
        {
            if (!Dm.eq(await tgui_alert(user, Dm.text("Someone else is already playing an Internet sound! It has [] remaining. Would you like to override?", DisplayTimeText(Math.Max(0, Dm.num(GLOB.web_sound_cooldown) - REALTIMEOFDAY()), 1)), "Musicalis Interruptus", Dm.list("No", "Yes")), "Yes"))
                return;
        }

        object web_sound_input = await tgui_input_text(user, "Enter content URL (supported sites only, leave blank to stop playing)", "Play Internet Sound", null);

        if (Dm.truthy(length(web_sound_input)))
        {
            web_sound_input = trim(web_sound_input);
            if (Dm.truthy(findtext(web_sound_input, ":")) && !Dm.truthy(findtext(web_sound_input, GLOB.is_http_protocol)))
            {
                to_chat(user, span_boldwarning("Non-http(s) URIs are not allowed."), confidential: TRUE);
                to_chat(user, span_warning("For youtube-dl shortcuts like ytsearch: please use the appropriate full URL from the website."), confidential: TRUE);
                return;
            }
            await web_sound(user.mob, web_sound_input);
        }
        else
            await web_sound(user.mob, null);
    }
}

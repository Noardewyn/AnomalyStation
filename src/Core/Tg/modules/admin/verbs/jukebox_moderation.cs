// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/jukebox_moderation.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but the Download button and the blackbox tally. DEVIATION(DV1073): the file the admin picks (input as sound|null) comes through
// the file prompt (Infrastructure/FilePromptSeam.cs), and what a client sends is not trusted: the name must be a plain name that still ends in
// .ogg once tg's SANITIZE_FILENAME has run, and the bytes must be an Ogg Vorbis file (OggVorbis), neither of which BYOND's own dialog checks.
// Play sends the track to the admin's own client through the internet sound channel (SEND_SOUND of a file the client does not have); Download (ftp) has
// no counterpart in the port's client and tells the admin so. The rights are checked again after every prompt, as the admin may have been deadmined.

public static partial class GlobalProcs
{
    /// <summary>The folder of the uploaded tracks in the world's files, with its trailing slash.</summary>
    internal static string jukebox_sounds_folder => datum_jukebox.CONFIG_JUKEBOX_SOUNDS;

    /// <summary>Whether the admin still holds a right (the verb's own is checked when it starts; the prompts take time).</summary>
    internal static bool still_holds(client user, int rights) => Dm.truthy(check_rights_for(user, rights));
}

// tg: code/modules/admin/verbs/jukebox_moderation.dm:1  ADMIN_VERB(upload_jukebox_music, R_SERVER, "Jukebox Upload Music", "Upload a valid .ogg file to be accessed via the jukebox.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_upload_jukebox_music : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmUploadedFile file = await FilePromptSeam.Ask(user, "Select a .ogg file to upload to the jukebox.", "Jukebox Upload Music", ".ogg");
        if (file == null || !still_holds(user, R_SERVER))
            return;

        // we could theorticly support other sound types but OGG is the better format from what I am aware and I am 100% sure its length is properly fetched.
        if (!Dm.truthy(IS_OGG_FILE(file.Name))) // is_file_type reads "[file]", the file's name
        {
            await tgui_alert(user, "Invalid file type. Please select an OGG file.", "Loading error", Dm.list("Ok"));
            return;
        }
        // the port: a client's file is what it says it is only when its bytes are, and its name is a plain name
        if (!FilePromptSeam.PlainName(file.Name) || !OggVorbis.TryRead(file.Bytes, out _, out _))
        {
            await tgui_alert(user, "Invalid file. Please select a valid OGG Vorbis file.", "Loading error", Dm.list("Ok"));
            return;
        }

        DmList track_data = splittext(file.Name, "+");
        if (track_data.len < 2)
        {
            if (!Dm.eq(await tgui_alert(user, "Your song currently does not have a beat in deciseconds added to its title, e.g: SS13+5.ogg. Continue?", "Confirmation", Dm.list("Yes", "No")), "Yes"))
                return;
        }
        if (track_data.len > 2)
        {
            await tgui_alert(user, "Titles should only have its title and beat in deciseconds, e.g: SS13+5.ogg", "Loading error", Dm.list("Ok"));
            return;
        }
        if (!still_holds(user, R_SERVER))
            return;

        string clean_name = Dm.str(SANITIZE_FILENAME(file.Name)); // "[file]"
        // tg's sanitizing drops ".." and the separators; a name that no longer ends in .ogg or is only its extension is no track
        if (!Dm.eq(IS_OGG_FILE(clean_name), TRUE) || clean_name.Length <= ".ogg".Length || !FilePromptSeam.PlainName(clean_name))
        {
            await tgui_alert(user, "Invalid file name. Please rename the file.", "Loading error", Dm.list("Ok"));
            return;
        }
        string save_path = Dm.text("[][]", jukebox_sounds_folder, clean_name);

        // Copy uploaded file to the server
        fcopy(file, save_path);

        message_admins(Dm.text("[] uploaded [] to the jukebox!", key_name_admin(user), clean_name));
        to_chat(user, span_notice(Dm.text("Successfully uploaded []!", clean_name)));
        refresh_jukebox_songs();
    }
}

// tg: code/modules/admin/verbs/jukebox_moderation.dm:30  ADMIN_VERB(browse_jukebox_music, R_SERVER, "Jukebox Browse Music", "Browse music files for moderation.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_browse_jukebox_music : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList files = flist(jukebox_sounds_folder);
        // Filter out things that are not sound files, like the exclude
        foreach (object thing in Dm.each(files.Copy()))
        {
            if (!Dm.truthy(IS_SOUND_FILE(thing)))
                files.Remove(thing);
        }
        if (!Dm.truthy(files.len))
        {
            to_chat(user, span_warning("No uploaded tracks found."));
            return;
        }

        object choice = await tgui_input_list(user, "Select a track:", "Select Jukebox Music", files);
        if (!Dm.truthy(choice) || !Dm.@in(choice, files) || !still_holds(user, R_SERVER))
            return;

        string path = Dm.text("[][]", jukebox_sounds_folder, choice);

        string picked = Dm.str(await tgui_alert(user, "Play, Delete, or Download?", choice, Dm.list("Play", "Delete", "Download")));
        if (!still_holds(user, R_SERVER))
            return;
        switch (picked)
        {
            case "Play":
                // SEND_SOUND(user, sound(path)): the track goes to the admin's client as an internet sound
                user.play_file_music(path, 100);
                break;
            case "Delete":
            {
                fdel(path);
                string msg = Dm.text("[] deleted [] from the jukebox!", key_name_admin(user), choice);
                message_admins(msg);
                log_admin(msg);
                // SSblackbox.record_feedback("associative", "jukebox_deletion", ...): the blackbox (not translated)
                refresh_jukebox_songs();
                break;
            }
            case "Download":
                // user << ftp(file(path)): the admin's client has no way to be given a file to save
                Dm.Deferred("code/modules/admin/verbs/jukebox_moderation.dm:57", "Jukebox Browse Music: Download (ftp of the file to the admin's computer)");
                to_chat(user, span_warning("Download is not available in this client: the track is in the server's config/jukebox_music folder."));
                break;
            default:
                return;
        }
    }
}

public static partial class GlobalProcs
{
    /// Recache the songs from config then force replace all the songs.
    // tg: code/modules/admin/verbs/jukebox_moderation.dm:62
    public static void refresh_jukebox_songs()
    {
        bool refreshed = false;
        foreach (obj_machinery_jukebox jukebox in Dm.each<obj_machinery_jukebox>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_jukebox))))
        {
            if (!refreshed)
            {
                jukebox.music_player.load_songs_from_config(TRUE);
                refreshed = true;
            }

            jukebox.music_player.songs = jukebox.music_player.init_songs() as DmList;
        }
    }
}

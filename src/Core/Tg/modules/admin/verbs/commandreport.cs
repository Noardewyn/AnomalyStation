// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/commandreport.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION: the custom sound upload (input(...) as sound|null, a file the admin's computer sends) takes tg's cancelled
// branch: the standard sound is kept and the admin is told. What the window sends is checked: the sound must be one the window lists,
// and the name, the subheader and the report have a length limit (tg takes any text). BLACKBOX_LOG_ADMIN_VERB: the blackbox (not translated).

public partial class datum_command_report_menu : datum
{
    // tg: code/modules/admin/verbs/commandreport.dm:4  #define DEFAULT_ANNOUNCEMENT_SOUND, CENTCOM_PRESET, SYNDICATE_PRESET, WIZARD_PRESET, CUSTOM_PRESET, CUSTOM_SOUND_PRESET
    private const string DEFAULT_ANNOUNCEMENT_SOUND = "default_announcement";
    private const string CENTCOM_PRESET = "Central Command";
    private const string SYNDICATE_PRESET = "The Syndicate";
    private const string WIZARD_PRESET = "The Wizard Federation";
    private const string CUSTOM_PRESET = "Custom Command Name";
    private const string CUSTOM_SOUND_PRESET = "Custom Sound";
    // the limits of what the window sends
    private const int MAX_NAME = 64, MAX_SUBHEADER = 200, MAX_REPORT = 8192;

    // tg: code/modules/admin/verbs/commandreport.dm:49
    public override async DmTask New(params object[] __extra)
    {
        ui_user = Dm.arg(__extra, 0) as mob;
        if (!Dm.eq(GlobalProcs.command_name(), CENTCOM_PRESET))
        {
            command_name = Dm.str(GlobalProcs.command_name());
            preset_names.Insert(1, GlobalProcs.command_name());
        }
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/verbs/commandreport.dm:55
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_ADMIN);
    }

    // tg: code/modules/admin/verbs/commandreport.dm:58
    public override void ui_close(mob user = null)
    {
        qdel(this);
    }

    // tg: code/modules/admin/verbs/commandreport.dm:61
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "CommandReport");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/commandreport.dm:67
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        data["command_name"] = command_name;
        data["custom_name"] = custom_name;
        data["command_report_content"] = command_report_content;
        data["announce_contents"] = announce_contents;
        data["print_report"] = print_report;
        data["played_sound"] = played_sound;
        data["announcement_color"] = announcement_color;
        data["subheader"] = subheader;

        return data;
    }

    // tg: code/modules/admin/verbs/commandreport.dm:80
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        data["command_name_presets"] = preset_names;
        data["announcer_sounds"] = announcer_sounds();
        data["announcement_colors"] = announcement_colors();

        return data;
    }

    // tg: code/__HELPERS/priority_announce.dm:16  #define ANNOUNCEMENT_COLORS
    private static DmList announcement_colors() => Dm.list("default", "green", "blue", "pink", "yellow", "orange", "red", "purple");

    private DmList announcer_sounds()
    {
        DmList sounds = Dm.list(DEFAULT_ANNOUNCEMENT_SOUND);
        // tg: code/__DEFINES/sound.dm:139  GLOBAL_LIST_INIT(announcer_keys)
        foreach (string key in new[] { ANNOUNCER_AIMALF, ANNOUNCER_ALIENS, ANNOUNCER_ANIMES, ANNOUNCER_GRANOMALIES, ANNOUNCER_INTERCEPT, ANNOUNCER_IONSTORM,
            ANNOUNCER_METEORS, ANNOUNCER_OUTBREAK5, ANNOUNCER_OUTBREAK7, ANNOUNCER_POWEROFF, ANNOUNCER_POWERON, ANNOUNCER_RADIATION,
            ANNOUNCER_SHUTTLECALLED, ANNOUNCER_SHUTTLEDOCK, ANNOUNCER_SHUTTLERECALLED, ANNOUNCER_SPANOMALIES })
            sounds.Add(key);
        sounds.Add(CUSTOM_SOUND_PRESET);
        return sounds;
    }

    // a text from the window within a length limit, or null
    private static string bounded(object text, int max) => text is string s && s.Length <= max ? s : null;

    // tg: code/modules/admin/verbs/commandreport.dm:89
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;

        switch (Dm.str(action))
        {
            case "update_command_name":
            {
                string updated_name = bounded(@params["updated_name"], MAX_NAME);
                if (updated_name == null)
                    break;
                if (updated_name == CUSTOM_PRESET)
                    custom_name = TRUE;
                else if (Dm.truthy(Dm.@in(updated_name, preset_names)))
                    custom_name = FALSE;

                command_name = updated_name;
                break;
            }
            case "set_report_sound":
            {
                object picked_sound = @params["picked_sound"];
                if (Dm.eq(picked_sound, CUSTOM_SOUND_PRESET))
                {
                    played_sound = DEFAULT_ANNOUNCEMENT_SOUND; // fallback by default
                    // input(ui_user, "Select sound file", "Upload sound") as sound|null: the port has no upload, the cancelled branch
                    await tgui_alert(ui_user, "The custom sound could not be loaded. The standard sound will be played.", "Loading error", Dm.list("Ok"));
                    return null;
                }
                if (picked_sound is string sound_text && Dm.truthy(Dm.@in(sound_text, announcer_sounds())))
                    played_sound = sound_text;
                break;
            }
            case "toggle_announce":
                announce_contents = Dm.truthy(announce_contents) ? FALSE : TRUE;
                break;
            case "toggle_printing":
                print_report = Dm.truthy(print_report) ? FALSE : TRUE;
                break;
            case "update_announcement_color":
            {
                object chosen_color = @params["updated_announcement_color"];
                if (Dm.truthy(Dm.@in(chosen_color, announcement_colors())))
                    announcement_color = Dm.str(chosen_color);
                break;
            }
            case "set_subheader":
                subheader = bounded(@params["new_subheader"], MAX_SUBHEADER) ?? subheader;
                break;
            case "submit_report":
            {
                if (!Dm.truthy(command_name))
                {
                    to_chat(ui_user, span_danger("You can't send a report with no command name."));
                    return TRUE;
                }
                if (!Dm.truthy(@params["report"]))
                {
                    to_chat(ui_user, span_danger("You can't send a report with no contents."));
                    return TRUE;
                }
                string report = bounded(@params["report"], MAX_REPORT);
                if (report == null)
                {
                    to_chat(ui_user, span_danger("The report is too long."));
                    return TRUE;
                }
                command_report_content = report;
                await send_announcement();
                break;
            }
        }

        return TRUE;
    }

    /*
     * The actual proc that sends the priority announcement and reports
     *
     * Uses the variables set by the user on our datum as the arguments for the report.
     */
    // tg: code/modules/admin/verbs/commandreport.dm:140
    public virtual async DmTask send_announcement()
    {
        /// Our current command name to swap back to after sending the report.
        object original_command_name = GlobalProcs.command_name();
        change_command_name(command_name);

        /// The sound we're going to play on report.
        object report_sound = played_sound;
        if (played_sound == DEFAULT_ANNOUNCEMENT_SOUND)
            report_sound = ((datum_centcom_announcer)SSstation.announcer).get_rand_report_sound();

        if (Dm.truthy(announce_contents))
        {
            object chosen_color = announcement_color;
            if (Dm.eq(chosen_color, "default"))
            {
                if (command_name == SYNDICATE_PRESET)
                    chosen_color = "red";
                else if (command_name == WIZARD_PRESET)
                    chosen_color = "purple";
            }
            priority_announce(command_report_content, subheader == "" ? null : subheader, report_sound, has_important_message: TRUE, color_override: chosen_color);
        }

        if (!Dm.truthy(announce_contents) || Dm.truthy(print_report))
            print_command_report(command_report_content, Dm.text("[][] Update", Dm.truthy(announce_contents) ? "" : "Classified ", command_name), Dm.truthy(announce_contents) ? FALSE : TRUE, contains_advanced_html: TRUE);

        change_command_name(original_command_name);

        log_admin(Dm.text("[] has created a command report: \"[]\", sent from \"[]\" with the sound \"[]\".", key_name(ui_user), command_report_content, command_name, played_sound));

        message_admins(Dm.text("[] has created a command report, sent from \"[]\" with the sound \"[]\"", key_name_admin(ui_user), command_name, played_sound));
        if (!Dm.truthy(announce_contents))
            message_admins(Dm.text("The message was: []", command_report_content));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/commandreport.dm:11  ADMIN_VERB(change_command_name, R_ADMIN, "Change Command Name", ...)
public partial class datum_admin_verb_change_command_name : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object input = await tgui_input_text(user, "Please input a new name for Central Command.", "What?", "", encode: FALSE);
        if (!Dm.truthy(input))
            return;
        change_command_name(input);
        message_admins(Dm.text("[] has changed Central Command's name to []", key_name_admin(user), input));
        log_admin(Dm.text("[] has changed the Central Command name to: []", key_name(user), input));
    }
}

// tg: code/modules/admin/verbs/commandreport.dm:19  ADMIN_VERB(create_command_report, R_ADMIN, "Create Command Report", ...)
public partial class datum_admin_verb_create_command_report : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var tgui = await Dm.new_async<datum_command_report_menu>(user.mob);
        await tgui.ui_interact(user.mob);
    }
}

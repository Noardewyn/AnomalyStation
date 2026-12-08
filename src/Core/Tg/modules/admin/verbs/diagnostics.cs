// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/diagnostics.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Every verb of the file but Toggle CDN (the CDN asset transport is BYOND's asset cache: the client downloads the game's assets from the server).

// tg: code/modules/admin/verbs/diagnostics.dm:66  ADMIN_VERB(reload_admins, R_NONE, "Reload Admins", "Reloads all admins from the database.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_reload_admins : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object confirm = await tgui_alert(user, "Are you sure you want to reload all admins?", "Confirm", Dm.list("Yes", "No"));
        if (!Dm.eq(confirm, "Yes"))
            return;

        load_admins();
        // BLACKBOX_LOG_ADMIN_VERB("Reload All Admins"): the blackbox (not translated)
        message_admins(Dm.text("[] manually reloaded admins", key_name_admin(user)));
    }
}

// tg: code/modules/admin/verbs/diagnostics.dm:3  ADMIN_VERB(debug_air_status, R_DEBUG, "Debug Air Status", ADMIN_VERB_NO_DESCRIPTION, ADMIN_CATEGORY_HIDDEN)
public partial class datum_admin_verb_debug_air_status : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_debug_air_status), "/datum/admin_verb/debug_air_status/proc/__avd_do_verb", "target", VERB_ARG_TYPE_TURF, typeof(turf), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var target = structured_args["target"] as turf;
        if (target == null)
            return;
        atmos_scan(user.mob, target, silent: TRUE);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/diagnostics.dm:9  ADMIN_VERB(fix_next_move, R_DEBUG, "Fix Next Move", "Unfreezes all frozen mobs.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_fix_next_move : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        float largest_move_time = 0;
        float largest_click_time = 0;
        mob largest_move_mob = null;
        mob largest_click_mob = null;
        foreach (mob frozen_mob in Dm.each_cast<mob>(GLOB.player_list))
        {
            if (Dm.ge(frozen_mob.next_move, largest_move_time))
            {
                largest_move_mob = frozen_mob;
                if (Dm.gt(frozen_mob.next_move, world.time))
                    largest_move_time = Dm.num(frozen_mob.next_move) - world.time;
                else
                    largest_move_time = 1;
            }
            if (Dm.ge(frozen_mob.next_click, largest_click_time))
            {
                largest_click_mob = frozen_mob;
                if (Dm.gt(frozen_mob.next_click, world.time))
                    largest_click_time = Dm.num(frozen_mob.next_click) - world.time;
                else
                    largest_click_time = 0;
            }
            log_admin(Dm.text("DEBUG: []  next_move = []  lastDblClick = []  world.time = []", key_name(frozen_mob), frozen_mob.next_move, frozen_mob.next_click, world.time));
            frozen_mob.next_move = 1;
            frozen_mob.next_click = 0;
        }
        message_admins(Dm.text("[] had the largest move delay with [] frames / []!", ADMIN_LOOKUPFLW(largest_move_mob), largest_move_time, DisplayTimeText(largest_move_time)));
        message_admins(Dm.text("[] had the largest click delay with [] frames / []!", ADMIN_LOOKUPFLW(largest_click_mob), largest_click_time, DisplayTimeText(largest_click_time)));
        message_admins(Dm.text("world.time = []", world.time));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/diagnostics.dm:36  ADMIN_VERB(radio_report, R_DEBUG, "Radio Report", "Shows a report of all radio devices and their filters.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_radio_report : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        string output = "<b>Radio Report</b><hr>";
        foreach (object fq in Dm.each(SSradio.frequencies))
        {
            output += Dm.text("<b>Freq: []</b><br>", fq);
            var fqs = SSradio.frequencies[fq] as datum_radio_frequency;
            if (fqs == null)
            {
                output += "&nbsp;&nbsp;<b>ERROR</b><br>";
                continue;
            }
            foreach (object filter in Dm.each(fqs.devices))
            {
                var filtered = fqs.devices[filter] as DmList;
                if (filtered == null)
                {
                    output += Dm.text("&nbsp;&nbsp;[]: ERROR<br>", filter);
                    continue;
                }
                output += Dm.text("&nbsp;&nbsp;[]: []<br>", filter, filtered.len);
                foreach (datum_weakref device_ref in Dm.each_cast<datum_weakref>(filtered))
                {
                    object device = device_ref.resolve();
                    if (!Dm.truthy(device))
                    {
                        Dm.remove(filtered, device_ref);
                        continue;
                    }
                    if (device is atom A)
                        output += Dm.text("&nbsp;&nbsp;&nbsp;&nbsp;[] ([])<br>", device, AREACOORD(A));
                    else
                        output += Dm.text("&nbsp;&nbsp;&nbsp;&nbsp;[]<br>", device);
                }
            }
        }

        var browser = Dm.@new<datum_browser>(user, "radioreport", "Radio Logs", 400, 440);
        browser.set_content(output);
        browser.open();
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/diagnostics.dm:75  ADMIN_VERB(toggle_cdn, R_SERVER|R_DEBUG, "Toggle CDN", ...)
public partial class datum_admin_verb_toggle_cdn : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // the CDN asset transport is BYOND's asset cache (the client downloading the game's files from a web server): the 3D client
        // has its assets installed with the game
        Dm.Deferred("code/modules/admin/verbs/diagnostics.dm:76", "Toggle CDN: the CDN asset transport (SSassets) of BYOND's asset cache");
        to_chat(user, span_warning("The CDN asset transport is BYOND's asset cache: the game's assets are installed with the client."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

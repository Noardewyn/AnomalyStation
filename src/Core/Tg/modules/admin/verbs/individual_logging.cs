// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/individual_logging.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The admin to show the page to is passed (tg's usr).

public static partial class GlobalProcs
{
    // tg: code/modules/admin/verbs/individual_logging.dm:1
    public static async DmTask show_individual_logging_panel(mob M = null, object source = null, object type = null, mob user = null)
    {
        user ??= usr;
        source ??= LOGSRC_CKEY;
        type ??= INDIVIDUAL_ATTACK_LOG;
        if (M == null)
            return;

        object ntype = text2num(type);

        //Add client links
        DmList dat = Dm.list();
        if (Dm.truthy(M.ckey))
        {
            dat.Add("<center><p>Ckey</p></center>");
            dat.Add("<center>");
            dat.Add(individual_logging_panel_link(M, INDIVIDUAL_GAME_LOG, LOGSRC_CKEY, "Game Log", source, ntype));
            dat.Add(" | ");
            dat.Add(individual_logging_panel_link(M, INDIVIDUAL_ATTACK_LOG, LOGSRC_CKEY, "Attack Log", source, ntype));
            dat.Add(" | ");
            dat.Add(individual_logging_panel_link(M, INDIVIDUAL_SAY_LOG, LOGSRC_CKEY, "Say Log", source, ntype));
            dat.Add(" | ");
            dat.Add(individual_logging_panel_link(M, INDIVIDUAL_EMOTE_LOG, LOGSRC_CKEY, "Emote Log", source, ntype));
            dat.Add(" | ");
            dat.Add(individual_logging_panel_link(M, INDIVIDUAL_COMMS_LOG, LOGSRC_CKEY, "Comms Log", source, ntype));
            dat.Add(" | ");
            dat.Add(individual_logging_panel_link(M, INDIVIDUAL_OOC_LOG, LOGSRC_CKEY, "OOC Log", source, ntype));
            dat.Add(" | ");
            dat.Add(individual_logging_panel_link(M, INDIVIDUAL_SHOW_ALL_LOG, LOGSRC_CKEY, "Show All", source, ntype));
            dat.Add("</center>");
        }
        else
            dat.Add("<p> No ckey attached to mob </p>");

        dat.Add("<hr style='background:#000000; border:0; height:1px'>");
        dat.Add("<center><p>Mob</p></center>");
        //Add the links for the mob specific log
        dat.Add("<center>");
        dat.Add(individual_logging_panel_link(M, INDIVIDUAL_GAME_LOG, LOGSRC_MOB, "Game Log", source, ntype));
        dat.Add(" | ");
        dat.Add(individual_logging_panel_link(M, INDIVIDUAL_ATTACK_LOG, LOGSRC_MOB, "Attack Log", source, ntype));
        dat.Add(" | ");
        dat.Add(individual_logging_panel_link(M, INDIVIDUAL_SAY_LOG, LOGSRC_MOB, "Say Log", source, ntype));
        dat.Add(" | ");
        dat.Add(individual_logging_panel_link(M, INDIVIDUAL_EMOTE_LOG, LOGSRC_MOB, "Emote Log", source, ntype));
        dat.Add(" | ");
        dat.Add(individual_logging_panel_link(M, INDIVIDUAL_COMMS_LOG, LOGSRC_MOB, "Comms Log", source, ntype));
        dat.Add(" | ");
        dat.Add(individual_logging_panel_link(M, INDIVIDUAL_OOC_LOG, LOGSRC_MOB, "OOC Log", source, ntype));
        dat.Add(" | ");
        dat.Add(individual_logging_panel_link(M, INDIVIDUAL_SHOW_ALL_LOG, LOGSRC_MOB, "Show All", source, ntype));
        dat.Add("</center>");

        dat.Add("<hr style='background:#000000; border:0; height:1px'>");

        DmList log_source = M.logging;
        if (Dm.eq(source, LOGSRC_CKEY) && M.persistent_client != null)
            log_source = M.persistent_client.logging;

        DmList concatenated_logs = Dm.list();
        foreach (object log_type in Dm.each(log_source))
        {
            object nlog_type = text2num(log_type);
            if (Dm.truthy(Dm.bitand(nlog_type, ntype)))
            {
                DmList all_the_entrys = log_source[log_type] as DmList;
                foreach (object entry in Dm.each(all_the_entrys))
                    concatenated_logs.Add(Dm.text("<b>[]</b><br>[]", entry, all_the_entrys[entry]));
            }
        }

        if (Dm.truthy(length(concatenated_logs)))
        {
            sortTim(concatenated_logs, "/proc/" + nameof(cmp_text_dsc)); //Sort by timestamp.
            dat.Add("<font size=2px>");
            dat.Add(Dm.jointext(concatenated_logs, "<br>"));
            dat.Add("</font>");
        }

        var popup = Dm.@new<datum_browser>(user, Dm.text("invidual_logging_[]", key_name(M)), "Individual Logs", 600, 600);
        popup.set_content(Dm.jointext(dat, ""));
        popup.open();
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/verbs/individual_logging.dm:67
    public static string individual_logging_panel_link(mob M = null, object log_type = null, object log_src = null, object label = null, object selected_src = null, object selected_type = null)
    {
        object slabel = label;
        if (Dm.eq(selected_type, log_type) && Dm.eq(selected_src, log_src))
            slabel = Dm.text("<b>\\[[]\\]</b>", label);
        //This is necessary because num2text drops digits and rounds on big numbers. If more defines get added in the future it could break again.
        log_type = num2text(Dm.num(log_type), MAX_BITFLAG_DIGITS);
        return Dm.text("<a href='byond://?_src_=holder;[];individuallog=[];log_type=[];log_src=[]'>[]</a>", HrefToken(forceGlobal: TRUE), REF(M), log_type, log_src, slabel);
    }
}

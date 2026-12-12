// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/statpanel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. Each client's stat panel is its tgui window "statbrowser" (client/New); what this subsystem sends there goes
// out as the window's messages (tgui_window send_message, DV44), which the replicator hands to the client's stat panel window.
// DEVIATION(DV1310): the Status tab leaves out what has no source in the port: the
// time dilation line (SStime_track is not ported, as DV205's escape menu) and BYOND's map feedback and web map links. The MC
// tab's byond-tracy lines are under MC_TAB_TRACY_INFO, not defined in a build.
// The var block (name, wait 4, priority, runlevels, SS_NO_INIT, currentrun, global_data, mc_data, the waits, num_fires) is generated.

// tg: code/controllers/subsystem/statpanel.dm:1  SUBSYSTEM_DEF(statpanels)
public partial class datum_controller_subsystem_statpanels : datum_controller_subsystem
{
    // The New() that SUBSYSTEM_DEF(statpanels) defines (__DEFINES/MC.dm:93-96), with NEW_SS_GLOBAL(SSstatpanels) inline.
    // tg: code/controllers/subsystem/statpanel.dm:1
    public override async DmTask New(params object[] __extra)
    {
        if (SSstatpanels != this)
        {
            if (SSstatpanels is datum_controller_subsystem_statpanels)
            {
                Recover();
                qdel(SSstatpanels);
            }
            SSstatpanels = this;
        }
        PreInit();
        await DmTask.CompletedTask;
    }

    // tg: code/controllers/subsystem/statpanel.dm:20
    public override async DmTask fire(float? resumed = null, params object[] __extra)
    {
        resumed ??= 0;
        if (!Dm.truthy(resumed))
        {
            num_fires++;
            datum_map_config cached = SSmap_vote?.next_map_config; // PORT(harness): a test world may run without SSmap_vote

            datum_map_config current_map = SSmapping?.current_map;
            if (current_map == null)
                global_data = Dm.list("Loading");
            else
                global_data = Dm.list(Dm.text("Map: []", current_map.map_name)); // DV1310: the feedback link is not shown

            if (cached != null)
                global_data.Add(Dm.text("Next Map: []", cached.map_name));

            global_data.Add(
                Dm.text("Round ID: []", Dm.truthy(GLOB.round_id) ? GLOB.round_id : "NULL"),
                Dm.text("Server Time/NST: []", server_timestamp(format: "YYYY-MM-DD hh:mm:ss", ic_time: TRUE)),
                Dm.text("Shift Time/PT: []", SSticker.round_start_time == 0 ? "Pre-Game" : round_timestamp()));
            // "Time Dilation: ...": DV1310

            if (Dm.truthy(SSshuttle?.emergency))
            {
                object ETA = SSshuttle.emergency.getModeStr();
                if (Dm.truthy(ETA))
                    global_data.Add(Dm.text("[] []", ETA, SSshuttle.emergency.getTimerStr()));
            }

            this.currentrun = GLOB.clients.Copy();
            mc_data = null;
        }

        DmList currentrun = this.currentrun;
        while (Dm.truthy(length(currentrun)))
        {
            client target = currentrun[currentrun.len] as client;
            currentrun.len--;

            if (target?.stat_panel == null || !Dm.truthy(target.stat_panel.is_ready()))
                continue;

            if (Dm.eq(target.stat_tab, "Status") && num_fires % status_wait == 0)
                set_status_tab(target);

            if (!Dm.truthy(target.holder))
                target.stat_panel.send_message("remove_admin_tabs");
            else
            {
                target.stat_panel.send_message("update_split_admin_tabs", Dm.truthy(Dm.bitand(target.prefs?.toggles, SPLIT_ADMIN_TABS)) ? TRUE : FALSE);

                if (!Dm.@in("MC", target.panel_tabs) || !Dm.@in("Tickets", target.panel_tabs))
                    target.stat_panel.send_message("add_admin_tabs", target.holder.href_token);

                if (Dm.eq(target.stat_tab, "MC") && ((num_fires % mc_wait == 0) || Dm.truthy(target.prefs?.read_preference(typeof(datum_preference_toggle_fast_mc_refresh)))))
                    set_MC_tab(target);

                if (Dm.eq(target.stat_tab, "Tickets") && num_fires % default_wait == 0)
                    set_tickets_tab(target);

                if (!Dm.truthy(length(GLOB.sdql2_queries)) && Dm.@in("SDQL2", target.panel_tabs))
                    target.stat_panel.send_message("remove_sdql2");

                else if (Dm.truthy(length(GLOB.sdql2_queries)) && (Dm.eq(target.stat_tab, "SDQL2") || !Dm.@in("SDQL2", target.panel_tabs)) && num_fires % default_wait == 0)
                    set_SDQL2_tab(target);
            }

            if (Dm.truthy((world.tick_usage > datum_controller_master.current_ticklimit || !Dm.eq(this.state, SS_RUNNING)) ? pause() : 0)) // MC_TICK_CHECK
                return;
        }
    }

    /*
     * send_message for the stat panel can be sent 1 of 4 things:
     * 1- A string entry, to show up as plain text.
     * 2- An empty string (""), which will translate to a new line, to for a break between lines.
     * 3- a list, in which the first entry is plain text, the second entry is highlighted text, and the third entry is a link
     * that clicking the second entry will take you to.
     * 4- a list with "same_line" as the first entry, which will automatically put it on the line above it,
     * with the second/third entry matching #3 (text & url), allowing you to have 2 clickable links on one line.
     */
    // tg: code/controllers/subsystem/statpanel.dm:97
    public virtual void set_status_tab(client target)
    {
        if (!Dm.truthy(global_data)) //statbrowser hasnt fired yet and we were called from immediate_send_stat_data()
            return;
        target.stat_panel.send_message("update_stat", Dm.list(
            Dm.kv("global_data", global_data),
            Dm.kv("other_str", target.mob?.get_status_tab_items())));
    }

    // tg: code/controllers/subsystem/statpanel.dm:105
    public virtual void set_MC_tab(client target)
    {
        turf eye_turf = get_turf(target.eye as atom);
        string coord_entry = COORD(eye_turf);
        if (!Dm.truthy(mc_data))
            generate_mc_data();
        target.stat_panel.send_message("update_mc", Dm.list(Dm.kv("mc_data", mc_data), Dm.kv("coord_entry", coord_entry)));
    }

    // tg: code/controllers/subsystem/statpanel.dm:112
    public virtual void set_tickets_tab(client target)
    {
        DmList ahelp_tickets = GLOB.ahelp_tickets.stat_entry() as DmList;
        target.stat_panel.send_message("update_tickets", ahelp_tickets);
        datum_interview_manager m = GLOB.interviews;

        // get open interview count
        int dc = 0;
        foreach (object ckey in Dm.each(m.open_interviews))
        {
            var current_interview = m.open_interviews[ckey] as datum_interview;
            if (current_interview != null && current_interview.owner == null)
                dc++;
        }
        string stat_string = Dm.text("([] online / [] disconnected)", m.open_interviews.len - dc, dc);

        // Prepare each queued interview
        DmList queued = Dm.list();
        foreach (datum_interview queued_interview in Dm.each<datum_interview>(m.interview_queue))
        {
            Dm.append(ref queued, Dm.list(Dm.list(
                Dm.kv("ref", REF(queued_interview)),
                Dm.kv("status", Dm.text("\\[[]\\]: [][] \\[INT-[]\\]", queued_interview.pos_in_queue, queued_interview.owner_ckey,
                    queued_interview.owner == null ? " (DC)" : "", queued_interview.id)))));
        }

        DmList data = Dm.list(
            Dm.kv("status", Dm.list(
                Dm.kv("Active:", Dm.text("[] []", m.open_interviews.len, stat_string)),
                Dm.kv("Queued:", Dm.text("[]", m.interview_queue.len)),
                Dm.kv("Closed:", Dm.text("[]", m.closed_interviews.len)))),
            Dm.kv("interviews", queued));

        // Push update
        target.stat_panel.send_message("update_interviews", data);
    }

    // tg: code/controllers/subsystem/statpanel.dm:143
    public virtual void set_SDQL2_tab(client target)
    {
        DmList sdql2A = Dm.list();
        sdql2A.Add(Dm.list(Dm.list("", "Access Global SDQL2 List", REF(GLOB.sdql2_vv_statobj))));
        object sdql2B = Dm.list();
        // tg keeps only the last query's lines (each pass overwrites sdql2B)
        foreach (datum_sdql2_query query in Dm.each<datum_sdql2_query>(GLOB.sdql2_queries))
            sdql2B = query.generate_stat();

        Dm.append(ref sdql2A, sdql2B);
        target.stat_panel.send_message("update_sdql2", sdql2A);
    }

    // tg: code/controllers/subsystem/statpanel.dm:154
    public virtual void generate_mc_data()
    {
        // world.contents.len, counted without building the list
        float instances = 0;
        foreach (object _ in Dm.each(world))
            instances++;
        mc_data = Dm.list(
            Dm.list("", "CPU:", world.cpu),
            Dm.list("", "Instances:", Dm.text("[]", num2text(instances, 10))),
            Dm.list("", "World Time:", Dm.text("[]", world.time)),
            Dm.list("", "Globals:", GLOB.stat_entry(), text_ref(GLOB)),
            Dm.list("", Dm.text("[]:", config), config.stat_entry(), text_ref(config)),
            Dm.list("", "Byond:", Dm.text("(FPS:[]) (TickCount:[]) (TickDrift:[]([]%))\n  (Internal Tick Usage: []%)", world.fps, world.time / world.tick_lag,
                round(Master.tickdrift, 1), round((Master.tickdrift / (world.time / world.tick_lag)) * 100, 0.1f), round(MAPTICK_LAST_INTERNAL_TICK_USAGE(), 0.1f))),
            Dm.list("", "Master Controller:", Master.stat_entry(), text_ref(Master)),
            Dm.list("", "Failsafe Controller:", Failsafe.stat_entry(), text_ref(Failsafe)),
            Dm.list("", "", ""));
        foreach (datum_controller_subsystem sub_system in Dm.each<datum_controller_subsystem>(Master.subsystems))
            mc_data.Add(Dm.list(Dm.list(Dm.text("\\[[]]", sub_system.state_letter()), sub_system.name, sub_system.stat_entry(), text_ref(sub_system))));
    }

    ///immediately update the active statpanel tab of the target client
    // tg: code/controllers/subsystem/statpanel.dm:187
    public virtual object immediate_send_stat_data(client target)
    {
        if (!Dm.truthy(target.stat_panel.is_ready()))
            return FALSE;

        if (Dm.eq(target.stat_tab, "Status"))
        {
            set_status_tab(target);
            return TRUE;
        }

        if (!Dm.truthy(target.holder))
            return FALSE;

        if (Dm.eq(target.stat_tab, "MC"))
        {
            set_MC_tab(target);
            return TRUE;
        }

        if (Dm.eq(target.stat_tab, "Tickets"))
        {
            set_tickets_tab(target);
            return TRUE;
        }

        if (!Dm.truthy(length(GLOB.sdql2_queries)) && Dm.@in("SDQL2", target.panel_tabs))
            target.stat_panel.send_message("remove_sdql2");

        else if (Dm.truthy(length(GLOB.sdql2_queries)) && Dm.eq(target.stat_tab, "SDQL2"))
            set_SDQL2_tab(target);
        return null;
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/statpanel.dm:1  SUBSYSTEM_DEF(statpanels): GLOBAL_REAL(SSstatpanels, /datum/controller/subsystem/statpanels)
    internal datum_controller_subsystem_statpanels SSstatpanels;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_statpanels SSstatpanels => ref TgState.Current.SSstatpanels;
}

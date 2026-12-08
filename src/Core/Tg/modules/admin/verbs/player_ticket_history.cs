// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/player_ticket_history.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the Player Ticket History window over the ticket table of the host's database (AdminSqlSeam, rules 13), which the
// admin help's ticket log fills (SSblackbox.LogAhelp). DEVIATION(DV1063): the per ticket queries tg runs side by side are run one after
// the other; a key is cached under its ckey (what the table holds), at most 50 keys are cached (a new one replaces the oldest), and a request caches at most 50 tickets.

public partial class datum_controller_global_vars
{
    // tg: code/modules/admin/verbs/player_ticket_history.dm:19  GLOBAL_DATUM_INIT(player_ticket_history, /datum/ticket_history_holder, new)
    public datum_ticket_history_holder player_ticket_history;

    // tg: code/modules/admin/verbs/player_ticket_history.dm:19
    public virtual void InitGlobalplayer_ticket_history()
    {
        player_ticket_history = Dm.@new<datum_ticket_history_holder>();
        Dm.append(ref gvars_datum_init_order, "player_ticket_history");
        gvars_datum_protected_varlist["player_ticket_history"] = TRUE; // GLOBAL_PROTECT(player_ticket_history)
    }
}

/// Holds information about a ticket
// tg: code/modules/admin/verbs/player_ticket_history.dm:2
[DmPath("/datum/ticket_history")]
public partial class datum_ticket_history : datum
{
    public object player_ckey;
    /// Number of the ticket *for that round*
    public object ticket_number;
    public object round_id;
    public DmList ticket_log;

    // tg: code/__DEFINES/_protect.dm:4  GENERAL_PROTECT_DATUM(/datum/ticket_history)
    public override object can_vv_get(object var_name = null) => FALSE;

    // tg: code/__DEFINES/_protect.dm:7
    public override DmTask<object> vv_edit_var(object var_name = null, object var_value = null) => DmTask<object>.FromResult(FALSE);

    // tg: code/__DEFINES/_protect.dm:10 (WrapAdminProcCall asks it before an admin's proc call)
    public override object CanProcCall(object procname = null) => FALSE;
}

// tg: code/modules/admin/verbs/player_ticket_history.dm:10
[DmPath("/datum/ticket_log_entry")]
public partial class datum_ticket_log_entry : datum
{
    public object timestamp;
    public object origin_ckey;
    public object target_ckey;
    public object action;
    public object message;

    // tg: code/__DEFINES/_protect.dm:4  GENERAL_PROTECT_DATUM(/datum/ticket_log_entry)
    public override object can_vv_get(object var_name = null) => FALSE;

    // tg: code/__DEFINES/_protect.dm:7
    public override DmTask<object> vv_edit_var(object var_name = null, object var_value = null) => DmTask<object>.FromResult(FALSE);

    // tg: code/__DEFINES/_protect.dm:10 (WrapAdminProcCall asks it before an admin's proc call)
    public override object CanProcCall(object procname = null) => FALSE;
}

// tg: code/modules/admin/verbs/player_ticket_history.dm:22  ADMIN_VERB(player_ticket_history, R_ADMIN, "Player Ticket History", "Allows you to view the ticket history of a player.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_player_ticket_history : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await GLOB.player_ticket_history.ui_interact(user.mob);
    }
}

// tg: code/modules/admin/verbs/player_ticket_history.dm:27
[DmPath("/datum/ticket_history_holder")]
public partial class datum_ticket_history_holder : datum
{
    private const int MAX_CACHED_KEYS = 50;
    private const int MAX_ENTRIES = 50;

    /// Assosciative list of ticket histories. ckey -> list/datum/ticket_history
    public DmList ticket_histories;
    /// Assosciative list of user_ckey -> target_ckey
    public DmList user_selections;

    // tg: code/modules/admin/verbs/player_ticket_history.dm:27
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        ticket_histories = Dm.list();
        user_selections = Dm.list();
    }

    // tg: code/modules/admin/verbs/player_ticket_history.dm:32
    public virtual void cache_history_for_ckey(object ckey = null, object entries = null)
    {
        entries ??= 5;
        // DEVIATION(DV1063): tg's LOWER_TEXT(ckey); the table holds ckeys, so a key is cached under its ckey
        ckey = Dm.ckey(ckey);
        if (!Dm.truthy(ckey))
            return;

        if (!isnum(entries) || float.IsNaN(Dm.num(entries)) || Dm.num(entries) <= 0)
            return;
        entries = Math.Max(1, Math.Min(Dm.num(entries), MAX_ENTRIES));
        // the oldest cached key makes room for a new one
        if (!Dm.@in(ckey, ticket_histories) && Dm.num(length(ticket_histories)) >= MAX_CACHED_KEYS)
        {
            foreach (object oldest in Dm.each(ticket_histories))
            {
                ticket_histories.Remove(Dm.list(oldest));
                break;
            }
        }

        DmList history_cache = Dm.list();
        ticket_histories[ckey] = history_cache;

        IAdminSql sql = admin_sql();
        List<TicketRef> lookup_targets = sql?.TicketLookup(Dm.str(ckey), GLOB.round_id == null ? null : Dm.str(GLOB.round_id), (int)Dm.num(entries));
        if (lookup_targets == null)
        {
            ticket_histories.Remove(Dm.list(ckey));
            to_chat(usr, Dm.text("Failed to query ticket history for []!", ckey));
            return;
        }

        // round-ticket
        foreach (TicketRef target in lookup_targets)
        {
            string round = target.RoundId;
            long ticket = target.Ticket;
            var ticket_history = Dm.@new<datum_ticket_history>();
            history_cache.Add(ticket_history);

            ticket_history.round_id = text2num(round);
            ticket_history.ticket_number = (float)ticket;

            List<TicketLogRow> ticket_lookup_instance = sql.TicketLog(round, ticket);
            if (ticket_lookup_instance == null)
                continue;

            DmList ticket_log = Dm.list();
            foreach (TicketLogRow row in ticket_lookup_instance)
            {
                var log_entry = Dm.@new<datum_ticket_log_entry>();
                ticket_log.Add(log_entry);
                log_entry.action = row.Action;
                log_entry.message = row.Message;
                log_entry.timestamp = row.Timestamp;
                log_entry.target_ckey = row.Recipient;
                log_entry.origin_ckey = row.Sender;
            }
            ticket_history.ticket_log = ticket_log;
        }

        if (!Dm.truthy(length(history_cache)))
        {
            to_chat(usr, span_adminnotice(Dm.text("No ticket history found for []!", ckey)));
            ticket_histories.Remove(Dm.list(ckey)); // ticket_histories -= ckey
            return;
        }

        to_chat(usr, span_adminnotice(Dm.text("Finished caching ticket history for []!", ckey)));
    }

    // tg: code/modules/admin/verbs/player_ticket_history.dm:111
    public override object ui_state(mob user = null) => ADMIN_STATE(R_ADMIN);

    // tg: code/modules/admin/verbs/player_ticket_history.dm:114
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        if (!Dm.truthy(check_rights_for(user?.client, R_ADMIN)))
            return Dm.list();

        if (admin_sql() == null) // !SSdbcore.IsConnected()
            return Dm.list(Dm.kv("db_connected", 0));

        DmList data = Dm.list(Dm.kv("db_connected", TRUE));
        DmList cached_ckeys = Dm.list();
        foreach (object ckey in Dm.each(ticket_histories))
            cached_ckeys.Add(ckey);
        data["cached_ckeys"] = cached_ckeys;

        if (Dm.@in(user.ckey, user_selections))
        {
            DmList ticket_cache = Dm.list();
            foreach (datum_ticket_history ticket_history in Dm.each<datum_ticket_history>(ticket_histories[user_selections[user.ckey]] as DmList))
            {
                DmList ticket_data = Dm.list(
                    Dm.kv("ticket_number", ticket_history.ticket_number),
                    Dm.kv("round_id", ticket_history.round_id));
                DmList ticket_log = Dm.list();
                foreach (datum_ticket_log_entry entry in Dm.each<datum_ticket_log_entry>(ticket_history.ticket_log))
                {
                    ticket_log.Add(Dm.list(Dm.list(
                        Dm.kv("timestamp", entry.timestamp),
                        Dm.kv("origin_ckey", entry.origin_ckey),
                        Dm.kv("target_ckey", entry.target_ckey),
                        Dm.kv("action", entry.action),
                        Dm.kv("message", entry.message))));
                }

                ticket_data["ticket_log"] = ticket_log;
                ticket_cache.Add(Dm.list(ticket_data));
            }
            data["ticket_cache"] = ticket_cache;
            data["target_ckey"] = user_selections[user.ckey];
        }

        return data;
    }

    // tg: code/modules/admin/verbs/player_ticket_history.dm:144
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        // the window's state already asked for the right; it is asked again for an admin who was deadmined since
        if (!Dm.truthy(check_rights_for(ui.user.client, R_ADMIN)))
            return FALSE;

        switch (Dm.str(action))
        {
            case "select-user":
            {
                object target = @params["target"];
                if (!Dm.@in(target, ticket_histories))
                    return TRUE;
                user_selections[ui.user.ckey] = target;
                await SStgui.update_static_data(ui.user, ui);
                return TRUE;
            }

            case "cache-user":
            {
                object target = @params["target"];
                object amount = Dm.@in("amount", @params) ? @params["amount"] : 5;
                if (target is not string)
                    return TRUE;
                cache_history_for_ckey(target, amount);
                await SStgui.update_static_data(ui.user, ui);
                return TRUE;
            }

            default:
                stack_trace(Dm.text("[]/ui_act: unknown action type []", type, action), "code/modules/admin/verbs/player_ticket_history.dm", 170);
                break;
        }
        return null;
    }

    // tg: code/modules/admin/verbs/player_ticket_history.dm:178
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui != null)
        {
            await ui.send_full_update();
            return null;
        }

        ui = Dm.@new<datum_tgui>(user, this, "PlayerTicketHistory");
        ui.set_autoupdate(FALSE);
        await ui.open();
        return null;
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/admin_verbs.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but stat_entry (the MC stat panel, rules 13: a deferred stub). The var block is generated.

// tg: code/controllers/subsystem/admin_verbs.dm:3  SUBSYSTEM_DEF(admin_verbs)
public partial class datum_controller_subsystem_admin_verbs : datum_controller_subsystem
{
    // The New() that SUBSYSTEM_DEF defines (__DEFINES/MC.dm), with NEW_SS_GLOBAL(SSadmin_verbs) expanded inline.
    public override async DmTask New(params object[] __extra)
    {
        if (SSadmin_verbs != this)
        {
            if (SSadmin_verbs is datum_controller_subsystem_admin_verbs)
            {
                Recover();
                qdel(SSadmin_verbs);
            }
            SSadmin_verbs = this;
        }
        PreInit();
    }

    // GENERAL_PROTECT_DATUM(/datum/controller/subsystem/admin_verbs) (:1, __DEFINES/_protect.dm:3): no variable viewing or editing, no proc calls, no savefile
    // tg: code/__DEFINES/_protect.dm:4
    public override object can_vv_get(object var_name = null) => FALSE;

    // tg: code/__DEFINES/_protect.dm:7
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        await DmTask.CompletedTask;
        return FALSE;
    }

    // tg: code/__DEFINES/_protect.dm:10 (BYOND calls it before an admin's proc call; the port has no proc call verbs yet)
    public virtual object CanProcCall(object procname = null) => FALSE;

    // tg: code/__DEFINES/_protect.dm:13  del(src): a savefile load (BYOND's savefiles, rules 13)
    public virtual void Read(object savefile = null) => Dm.NotTranslated("code/__DEFINES/_protect.dm:14", "Read: BYOND's savefile load of a protected datum (savefiles, rules 13)");

    // tg: code/__DEFINES/_protect.dm:16
    public virtual void Write(object savefile = null)
    {
    }

    // tg: code/controllers/subsystem/admin_verbs.dm:18
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        setup_verb_list();
        process_pending_admins();
        return SS_INIT_SUCCESS;
    }

    // tg: code/controllers/subsystem/admin_verbs.dm:23
    public override void Recover()
    {
        admin_verbs_by_type = SSadmin_verbs.admin_verbs_by_type;
    }

    // tg: code/controllers/subsystem/admin_verbs.dm:26
    public override object stat_entry(object msg = null)
    {
        Dm.Deferred("code/controllers/subsystem/admin_verbs.dm:26", "stat_entry: the MC stat panel line (stat panels, translation-rules.md 13)");
        return null;
    }

    // tg: code/controllers/subsystem/admin_verbs.dm:30
    public virtual void process_pending_admins()
    {
        DmList pending_admins = admins_pending_subsytem_init;
        admins_pending_subsytem_init = null;
        foreach (object admin_ckey in Dm.each(pending_admins))
            assosciate_admin(GLOB.directory[admin_ckey] as client);
    }

    // tg: code/controllers/subsystem/admin_verbs.dm:36
    public virtual void setup_verb_list()
    {
        if (Dm.truthy(Dm.length(admin_verbs_by_type)))
            throw Dm.CRASH("Attempting to setup admin verbs twice!", "code/controllers/subsystem/admin_verbs.dm", 38);
        // GAP(M3 P1 -> admin tools): generated-only types skipped until translated (DV25; types-converter.md 8). A verb whose body is not
        // translated has no __avd_do_verb and does not exist for the admins (D362, as DV351's Secrets buttons).
        foreach (Type verb_type in Dm.each_cast<Type>(subtypesof_written(typeof(datum_admin_verb))))
        {
            var verb_singleton = Dm.@new(verb_type) as datum_admin_verb;
            if (!Dm.truthy(verb_singleton.__avd_check_should_exist()))
            {
                qdel(verb_singleton, force: TRUE);
                continue;
            }

            // The VERB_ARG statics of the verb's body run here, where BYOND runs them: at world start, before this list is read.
            verb_singleton.__avd_register_args();
            var pending = GLOB.____pending_verb_args[verb_type] as DmList;
            if (Dm.truthy(pending))
                verb_singleton.arguments = pending;
            admin_verbs_by_type[verb_type] = verb_singleton;
            admin_verbs_by_verb_path[verb_singleton.get_verb_path()] = verb_singleton;
            if (Dm.truthy(verb_singleton.visibility_flag))
            {
                if (!Dm.@in(verb_singleton.visibility_flag, admin_verbs_by_visibility_flag))
                    admin_verbs_by_visibility_flag[verb_singleton.visibility_flag] = Dm.list();
                Dm.combine((DmList)admin_verbs_by_visibility_flag[verb_singleton.visibility_flag], Dm.list(verb_singleton));
            }
        }
    }

    // tg: code/controllers/subsystem/admin_verbs.dm:55
    public virtual DmList get_valid_verbs_for_admin(client admin)
    {
        if (admin.holder == null)
            throw Dm.CRASH("Why are we checking a non-admin for their valid... ahem... admin verbs?", "code/controllers/subsystem/admin_verbs.dm", 57);

        DmList has_permission = Dm.list();
        foreach (object permission_flag in Dm.each(GLOB.bitflags))
        {
            if (Dm.truthy(admin.holder.check_for_rights(permission_flag)))
                has_permission[Dm.text("[]", permission_flag)] = TRUE;
        }

        DmList valid_verbs = Dm.list();
        foreach (object verb_type in Dm.each(admin_verbs_by_type))
        {
            var verb_singleton = admin_verbs_by_type[verb_type] as datum_admin_verb;
            if (!verify_visibility(admin, verb_singleton))
                continue;

            object verb_permissions = verb_singleton.permissions;
            if (Dm.eq(verb_permissions, R_NONE))
                Dm.combine(valid_verbs, Dm.list(verb_singleton));
            else
            {
                foreach (object permission_flag in Dm.each(bitfield_to_list(Dm.num(verb_permissions))))
                {
                    if (!Dm.truthy(has_permission[Dm.text("[]", permission_flag)]))
                        continue;
                    Dm.combine(valid_verbs, Dm.list(verb_singleton));
                }
            }
        }

        return valid_verbs;
    }

    // tg: code/controllers/subsystem/admin_verbs.dm:80
    public virtual bool verify_visibility(client admin, datum_admin_verb verb_singleton)
    {
        object needed_flag = verb_singleton.visibility_flag;
        return !Dm.truthy(needed_flag) || Dm.@in(needed_flag, admin_visibility_flags[admin.ckey]);
    }

    // DEVIATION(DV1044): the port's panel and console name a verb by type, where tg's client only runs the verbs on its own list; a verb the
    // admin has not made visible is refused at those two doors, not in dynamic_invoke_verb (code like VV's Modify organs calls that for any admin).
    public virtual bool verb_hidden_from(client admin, datum_admin_verb verb_singleton)
    {
        if (verify_visibility(admin, verb_singleton))
            return false;
        string how = Dm.eq(verb_singleton.visibility_flag, ADMIN_VERB_VISIBLITY_FLAG_MAPPING_DEBUG)
            ? "is hidden: use Enable Mapping Verbs first."
            : "is not available to you.";
        to_chat(admin, span_adminnotice(Dm.text("'[]' []", verb_singleton.name, how)));
        return true;
    }

    // tg: code/controllers/subsystem/admin_verbs.dm:84
    public virtual async DmTask update_visibility_flag(client admin, object flag, object state)
    {
        if (Dm.truthy(state))
        {
            admin_visibility_flags[admin.ckey] ??= Dm.list(); // `|=` makes the list of a key that has none
            Dm.combine((DmList)admin_visibility_flags[admin.ckey], Dm.list(flag));
            assosciate_admin(admin);
        }
        else
        {
            ((DmList)admin_visibility_flags[admin.ckey])?.Remove(Dm.list(flag));
            foreach (object verb_singleton in Dm.each(admin_verbs_by_visibility_flag[flag] as DmList))
                (verb_singleton as datum_admin_verb).unassign_from_client(admin);
            admin.init_verbs();
        }

        if (admin.admin_verb_panel != null)
        {
            var ui = SStgui.get_open_ui(admin.mob, admin.admin_verb_panel) as datum_tgui;
            if (ui != null)
                await ui.send_full_update();
        }
    }

    // tg: code/controllers/subsystem/admin_verbs.dm:98
    public virtual async DmTask dynamic_invoke_verb(object admin, Type verb_type, params object[] __extra)
    {
        if (Dm.truthy(IsAdminAdvancedProcCall()))
        {
            message_admins(Dm.text("PERMISSION ELEVATION: [] attempted to dynamically invoke admin verb '[]'.", key_name_admin(admin), verb_type));
            return;
        }

        if (ismob(admin))
            admin = ((mob)admin).client;
        var admin_client = admin as client;

        if (verb_type == null || !verb_type.IsSubclassOf(typeof(datum_admin_verb)))
            throw Dm.CRASH(Dm.text("Attempted to dynamically invoke admin verb with invalid typepath '[]'.", verb_type), "code/controllers/subsystem/admin_verbs.dm", 108);
        if (admin_client?.holder == null)
            throw Dm.CRASH(Dm.text("Attempted to dynamically invoke admin verb '[]' with a non-admin.", verb_type), "code/controllers/subsystem/admin_verbs.dm", 110);

        var verb_singleton = admin_verbs_by_type[verb_type] as datum_admin_verb;
        if (verb_singleton == null)
            throw Dm.CRASH(Dm.text("Attempted to dynamically invoke admin verb '[]' that doesn't exist.", verb_type), "code/controllers/subsystem/admin_verbs.dm", 114);

        if (!Dm.truthy(admin_client.holder.check_for_rights(verb_singleton.permissions)))
        {
            to_chat(admin_client, span_adminnotice("You lack the permissions to do this."));
            return;
        }

        // var/list/extra_args = args.Copy(3)
        DmList extra_args = Dm.list(__extra ?? Array.Empty<object>());
        DmList positional_args = null;
        if (Dm.length(extra_args) == 1 && islist(extra_args[1]))
            positional_args = (DmList)extra_args[1];
        else if (Dm.truthy(Dm.length(extra_args)))
            positional_args = extra_args;

        DmList structured_args = await ____collect_verb_args(admin_client, verb_singleton.name, verb_singleton.arguments, positional_args);
        if (structured_args == null)
            return;

        mob old_usr = usr;
        usr = admin_client.mob;
        await verb_singleton.__avd_do_verb(admin_client, structured_args);
        usr = old_usr;
        // SSblackbox.record_feedback("tally", "dynamic_admin_verb_invocation", ...): the blackbox (not translated)
    }

    /**
     * Assosciates and/or resyncs an admin with their accessible admin verbs.
     */
    // tg: code/controllers/subsystem/admin_verbs.dm:140
    public virtual void assosciate_admin(client admin)
    {
        if (Dm.truthy(IsAdminAdvancedProcCall()))
            return;

        if (admins_pending_subsytem_init != null) // if the list exists we are still initializing
        {
            to_chat(admin, span_big(span_green("Admin Verbs are still initializing. Please wait and you will be automatically assigned your verbs when it is complete.")));
            Dm.combine(admins_pending_subsytem_init, Dm.list(admin.ckey));
            return;
        }

        // refresh their verbs
        admin_visibility_flags[admin.ckey] ??= Dm.list();
        if (Dm.truthy(admin.is_localhost()))
            Dm.combine((DmList)admin_visibility_flags[admin.ckey], Dm.list(ADMIN_VERB_VISIBLITY_FLAG_LOCALHOST));
        foreach (object verb_singleton in Dm.each(get_valid_verbs_for_admin(admin)))
            (verb_singleton as datum_admin_verb).assign_to_client(admin);
        admin.init_verbs();
    }

    /**
     * Unassosciates an admin from their admin verbs.
     */
    // tg: code/controllers/subsystem/admin_verbs.dm:162
    public virtual void deassosciate_admin(client admin)
    {
        if (Dm.truthy(IsAdminAdvancedProcCall()))
            return;

        UnregisterSignal(admin, COMSIG_CLIENT_MOB_LOGIN);
        foreach (object verb_type in Dm.each(admin_verbs_by_type))
            (admin_verbs_by_type[verb_type] as datum_admin_verb).unassign_from_client(admin);
        admin_visibility_flags.Remove(Dm.list(admin.ckey));
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/admin_verbs.dm:3  SUBSYSTEM_DEF(admin_verbs): GLOBAL_REAL(SSadmin_verbs, /datum/controller/subsystem/admin_verbs)
    internal datum_controller_subsystem_admin_verbs SSadmin_verbs;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_admin_verbs SSadmin_verbs => ref TgState.Current.SSadmin_verbs;
}

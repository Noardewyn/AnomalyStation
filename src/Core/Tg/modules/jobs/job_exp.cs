// Translated from tgstation (snapshot 1d99bd7f): code/modules/jobs/job_exp.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file, with the playtime in the host's database (AdminSqlSeam: tg's role_time table and the player's flags, rules 13): a world
// without one is tg without a database, where no job asks for playtime. job_exp.dm is the earliest file of tgstation.dme that declares
// something on /datum/job (/datum/job/proc/required_playtime_remaining, job_exp.dm:6), so this part carries its [DmPath] (rules 2.3).

public partial class datum_controller_global_vars
{
    // tg: code/modules/jobs/job_exp.dm:1  GLOBAL_LIST_EMPTY(exp_to_update)
    public DmList exp_to_update;

    // tg: code/modules/jobs/job_exp.dm:1
    public virtual void InitGlobalexp_to_update()
    {
        exp_to_update = Dm.list();
        Dm.append(ref gvars_datum_init_order, "exp_to_update");
        gvars_datum_protected_varlist["exp_to_update"] = TRUE; // GLOBAL_PROTECT(exp_to_update)
    }
}

// tg: code/modules/jobs/job_exp.dm:6
[DmPath("/datum/job")]
public partial class datum_job : datum
{
    // Procs
    // tg: code/modules/jobs/job_exp.dm:6
    public virtual object required_playtime_remaining(client C = null)
    {
        if (C == null)
            return 0;
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_tracking))))
            return 0;
        if (admin_sql() == null) // SSdbcore.Connect()
            return 0;
        // IS_XP_LOCKED(src)
        bool xp_locked = exp_requirements != 0
            && ((Dm.truthy(exp_required_type_department) && Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_restrictions_heads))))
                || (Dm.truthy(exp_required_type) && Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_restrictions_other)))));
        if (!xp_locked)
            return 0;
        if (Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_restrictions_admin_bypass))) && Dm.truthy(check_rights_for(C, R_ADMIN)))
            return 0;
        float isexempt = Dm.num(Dm.bitand(C.prefs.db_flags, DB_FLAG_EXEMPT));
        if (isexempt != 0)
            return 0;
        object my_exp = C.calc_exp_type(get_exp_req_type());
        object job_requirement = get_exp_req_amount();
        if (Dm.ge(my_exp, job_requirement))
            return 0;
        else
            return Dm.sub(job_requirement, my_exp);
    }

    // tg: code/modules/jobs/job_exp.dm:28
    public virtual object get_exp_req_amount()
    {
        if (Dm.truthy(exp_required_type_department))
        {
            object uerhh = config.Get(typeof(datum_config_entry_number_use_exp_restrictions_heads_hours));
            if (Dm.truthy(uerhh))
                return Dm.num(uerhh) * 60;
        }
        return exp_requirements;
    }

    // tg: code/modules/jobs/job_exp.dm:36
    public virtual object get_exp_req_type()
    {
        if (Dm.truthy(exp_required_type_department) && Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_restrictions_heads_department))))
            return exp_required_type_department;
        return exp_required_type;
    }
}

// The [DmPath] of /client, a BYOND builtin type, is on its engine part Builtin/client.builtin.cs (rules 2.3).
public partial class client : datum
{
    // tg: code/modules/jobs/job_exp.dm:44
    public virtual object calc_exp_type(object exptype = null)
    {
        DmList job_list = SSjob.experience_jobs_map[exptype] as DmList;
        if (job_list == null)
            return -1;
        DmList exp_map = prefs.exp.Copy();
        float dot = 0;
        foreach (datum_job job in Dm.each<datum_job>(job_list))
            dot += Dm.num(exp_map[job.title]);
        return dot;
    }

    // tg: code/modules/jobs/job_exp.dm:53
    public virtual object get_exp_living(float? pure_numeric = null)
    {
        pure_numeric ??= FALSE;
        if (prefs.exp == null || !Dm.truthy(prefs.exp[EXP_TYPE_LIVING]))
            return Dm.truthy(pure_numeric) ? 0 : "No data";
        float exp_living = Dm.num(text2num(prefs.exp[EXP_TYPE_LIVING]));
        return Dm.truthy(pure_numeric) ? exp_living : get_exp_format(exp_living);
    }

    //resets a client's exp to what was in the db.
    // tg: code/modules/jobs/job_exp.dm:88
    public virtual object set_exp_from_db()
    {
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_tracking))))
            return -1;
        IAdminSql sql = admin_sql(); // SSdbcore.Connect()
        if (sql == null)
            return -1;
        Dictionary<string, long> exp_read = sql.RoleTimes(ckey);
        if (exp_read == null)
            return -1;
        DmList play_records = Dm.list();
        foreach ((string job, long minutes) in exp_read)
            play_records[job] = (float)minutes;

        foreach (object rtype in Dm.each(SSjob.name_occupations))
        {
            if (!Dm.truthy(play_records[rtype]))
                play_records[rtype] = 0;
        }
        foreach (object rtype in Dm.each(GLOB.exp_specialmap))
        {
            if (!Dm.truthy(play_records[rtype]))
                play_records[rtype] = 0;
        }

        prefs.exp = play_records;
        return null;
    }

    //updates player db flags
    // tg: code/modules/jobs/job_exp.dm:112
    public virtual object update_flag_db(object newflag = null, object state = null)
    {
        state ??= FALSE;
        IAdminSql sql = admin_sql(); // SSdbcore.Connect()
        if (sql == null)
            return -1;

        if (!Dm.truthy(set_db_player_flags()))
            return -1;

        if (Dm.truthy(Dm.bitand(prefs.db_flags, newflag)) && !Dm.truthy(state))
            prefs.db_flags = Dm.num(Dm.bitand(prefs.db_flags, ~(int)Dm.num(newflag)));
        else
            prefs.db_flags = Dm.num(Dm.bitor(prefs.db_flags, newflag));

        if (!sql.SetPlayerFlags(ckey, (long)Dm.num(prefs.db_flags)))
            return -1;
        return null;
    }

    /**
     * Tallies up the exp for the playtime tracking and adds it to the global update list.
     *
     * For a client mob of [/mob/dead/observer], it adds EXP_TYPE_GHOST.
     *
     * For a client mob of [/mob/living], it grabs the exp list from a mob proc call.
     * Being dead but still in your body will tally time towards your /mob/living roles instead of ghost roles.
     * If /mob/living returns an empty list, uses "Unknown" instead.
     *
     * For anything else, it doesn't update anything.
     *
     * Arguments:
     * * minutes - The number of minutes to add to the playtime tally.
     */
    // tg: code/modules/jobs/job_exp.dm:148
    public virtual object update_exp_list(object minutes = null)
    {
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_tracking))))
            return -1;
        if (admin_sql() == null) // SSdbcore.Connect()
            return -1;
        if (!isnum(minutes))
            return -1;

        DmList play_records = Dm.list();

        if (isobserver(mob))
            play_records[EXP_TYPE_GHOST] = minutes;
        else if (isliving(mob) && mob.mind != null)
        {
            var living_mob = (mob_living)mob;
            DmList mob_exp_list = living_mob.get_exp_list(minutes) as DmList;
            if (!Dm.truthy(length(mob_exp_list)))
                play_records["Unknown"] = minutes;
            else
                foreach (object jtype in Dm.each(mob_exp_list)) // play_records |= mob_exp_list
                    play_records[jtype] = mob_exp_list[jtype];

            play_records[EXP_TYPE_LIVING] = minutes;
        }
        // Lobby surfing? /mob/dead/new_player? Not worth any exp!
        else
            return null;

        if (holder != null && !Dm.truthy(holder.deadmined) && Dm.truthy(holder.check_for_rights(R_BAN)))
            play_records[EXP_TYPE_ADMIN] = minutes;

        foreach (object jtype in Dm.each(play_records))
        {
            object jvalue = play_records[jtype];
            if (!Dm.truthy(jvalue))
                continue;
            if (!isnum(jvalue))
                throw Dm.CRASH(Dm.text("invalid job value []:[]", jtype, jvalue), "code/modules/jobs/job_exp.dm", 176);
            if (!Dm.truthy(GLOB.exp_to_update)) // LAZYINITLIST(GLOB.exp_to_update)
                GLOB.exp_to_update = Dm.list();
            GLOB.exp_to_update.Add(Dm.list(Dm.list(Dm.kv("job", jtype), Dm.kv("ckey", ckey), Dm.kv("minutes", jvalue))));
            prefs.exp[jtype] = Dm.add(prefs.exp[jtype], jvalue);
        }
        _addtimer(Dm.@new<datum_callback>(SSblackbox, nameof(datum_controller_subsystem_blackbox.update_exp_db)), 20, Dm.num(Dm.bitor(TIMER_OVERRIDE, TIMER_UNIQUE)), file: "code/modules/jobs/job_exp.dm", line: 183);
        return null;
    }

    //ALWAYS call this at beginning to any proc touching player flags, or your database admin will probably be mad
    // tg: code/modules/jobs/job_exp.dm:187
    public virtual object set_db_player_flags()
    {
        IAdminSql sql = admin_sql(); // SSdbcore.Connect()
        if (sql == null)
            return FALSE;

        PlayerFlagsRow flags_read = sql.PlayerFlags(ckey);
        if (flags_read == null)
            return FALSE;

        if (flags_read.Flags != null)
            prefs.db_flags = flags_read.Flags.Value;
        else if (prefs.db_flags == null)
            prefs.db_flags = NONE; //This PROBABLY won't happen, but better safe than sorry.
        return TRUE;
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/jobs/job_exp.dm:59
    public static object get_exp_format(object expnum = null)
    {
        if (Dm.gt(expnum, 60))
            return num2text(round(Dm.num(expnum) / 60)) + "h";
        else if (Dm.gt(expnum, 0))
            return num2text(Dm.num(expnum)) + "m";
        else
            return "0h";
    }
}

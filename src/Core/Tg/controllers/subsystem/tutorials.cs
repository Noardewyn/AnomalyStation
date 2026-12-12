// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/tutorials.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. tg's SQL queries of the tutorial_completions table are the host database's (AdminSqlSeam, rules 13): SSdbcore being
// connected is a database being installed, a failed query is a null answer. The var block is generated.

/// Namespace for housing code relating to giving contextual tutorials to users.
// tg: code/controllers/subsystem/tutorials.dm:2 SUBSYSTEM_DEF(tutorials)
public partial class datum_controller_subsystem_tutorials : datum_controller_subsystem
{
    // The New() that SUBSYSTEM_DEF(tutorials) defines (__DEFINES/MC.dm), with NEW_SS_GLOBAL(SStutorials) (__DEFINES/MC.dm:29)
    // expanded inline (it reads src).
    // tg: code/controllers/subsystem/tutorials.dm:2
    public override async DmTask New(params object[] __extra)
    {
        if (SStutorials != this)
        {
            if (SStutorials is datum_controller_subsystem_tutorials)
            {
                Recover();
                qdel(SStutorials);
            }
            SStutorials = this;
        }
        PreInit();
    }

    // tg: code/controllers/subsystem/tutorials.dm:12
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        init_tutorial_managers();
        load_initial_tutorial_completions();
        RegisterSignal(SSdcs, COMSIG_GLOB_CLIENT_CONNECT, nameof(on_client_connect));

        return SS_INIT_SUCCESS;
    }

    /// Will suggest the passed tutorial type to the user.
    /// Will check that they should actually see it, e.g. hasn't completed it yet, etc.
    /// Then, calls `/datum/tutorial/subtype/perform` with the extra arguments passed in.
    // tg: code/controllers/subsystem/tutorials.dm:22
    public virtual void suggest_tutorial(mob user, Type tutorial_type, params object[] __extra)
    {
        datum_tutorial_manager tutorial_manager = tutorial_managers[tutorial_type] as datum_tutorial_manager;
        if (tutorial_manager == null)
            throw Dm.CRASH(Dm.text("[] is not a valid tutorial type", tutorial_type), "code/controllers/subsystem/tutorials.dm", 25);

        if (!Dm.truthy(tutorial_manager.should_run(user)))
            return;

        // INVOKE_ASYNC(tutorial_manager, TYPE_PROC_REF(/datum/tutorial_manager, try_perform), user, args.Copy(3)): try_perform never sleeps
        tutorial_manager.try_perform(user, Dm.list(__extra));
    }

    // tg: code/controllers/subsystem/tutorials.dm:32
    [DmPrivate]
    public virtual void init_tutorial_managers()
    {
        foreach (Type tutorial_type in Dm.each<Type>(subtypesof(typeof(datum_tutorial))))
        {
            datum_tutorial_manager tutorial_manager = Dm.@new<datum_tutorial_manager>(tutorial_type);
            tutorial_managers[tutorial_type] = tutorial_manager;
            tutorial_managers_by_key[tutorial_manager.get_key()] = tutorial_manager;
        }
    }

    // tg: code/controllers/subsystem/tutorials.dm:40  (set waitfor = FALSE: the host's query does not sleep)
    [DmPrivate]
    public virtual void load_initial_tutorial_completions()
    {
        DmList ckeys = Dm.list();

        foreach (client client in Dm.each<client>(GLOB.clients))
        {
            object ckey = client?.ckey;
            if (!Dm.truthy(ckey))
                continue; // client shenanigans, never trust

            Dm.append(ckeys, ckey);
        }

        if (ckeys.len == 0)
            return;

        // SELECT ckey, tutorial_key FROM tutorial_completions WHERE ckey in (...)
        IAdminSql sql = admin_sql();
        var asked = new List<string>();
        foreach (object ckey in Dm.each<object>(ckeys))
            asked.Add(Dm.str(ckey));
        var rows = sql?.TutorialCompletions(asked);
        if (rows == null) // no database, or the query failed
            return;

        foreach ((string ckey, string tutorial_key) in rows)
            mark_ckey_completed_tutorial(ckey, tutorial_key);
    }

    // tg: code/controllers/subsystem/tutorials.dm:75
    [SignalHandler]
    public virtual void on_client_connect(datum source = null, client client = null)
    {
        object ckey = client.ckey;
        if (!Dm.truthy(ckey))
            return;

        // INVOKE_ASYNC(src, PROC_REF(check_completed_tutorials_for_ckey), ckey): the host's query does not sleep
        check_completed_tutorials_for_ckey(ckey);
    }

    // tg: code/controllers/subsystem/tutorials.dm:84
    public virtual void check_completed_tutorials_for_ckey(object ckey = null)
    {
        IAdminSql sql = admin_sql();
        if (sql == null) // !SSdbcore.IsConnected()
            return;

        // SELECT tutorial_key FROM tutorial_completions WHERE ckey = :ckey
        var rows = sql.TutorialCompletions(new[] { Dm.str(ckey) });
        if (rows == null)
            return;

        foreach ((string _, string tutorial_key) in rows)
            mark_ckey_completed_tutorial(ckey, tutorial_key);
    }

    // tg: code/controllers/subsystem/tutorials.dm:104
    public virtual void mark_ckey_completed_tutorial(object ckey = null, object tutorial_key = null)
    {
        datum_tutorial_manager tutorial_manager = tutorial_managers_by_key[tutorial_key] as datum_tutorial_manager;
        if (tutorial_manager == null)
        {
            // Not necessarily a bug.
            // Could be an outdated server or a removed tutorial.
            return;
        }

        tutorial_manager.mark_as_completed(ckey);
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/tutorials.dm:2  SUBSYSTEM_DEF(tutorials): GLOBAL_REAL(SStutorials, /datum/controller/subsystem/tutorials)
    internal datum_controller_subsystem_tutorials SStutorials;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_tutorials SStutorials => ref TgState.Current.SStutorials;
}

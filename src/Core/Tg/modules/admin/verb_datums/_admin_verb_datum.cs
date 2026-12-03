// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verb_datums/_admin_verb_datum.dm, with the base procs of
// code/__DEFINES/admin_verb.dm:77-82 and GENERAL_PROTECT_DATUM's (__DEFINES/_protect.dm)
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (D362). ADMIN_VERB(x, ...) defines /datum/admin_verb/x (its vars: the generated var blocks) and its body
// /datum/admin_verb/x/__avd_do_verb(client/user, list/structured_args); each translated verb overrides __avd_do_verb in a partial
// beside the translation of its tg file. The /client/proc/__avd_x verb proc that the macro also defines only hands itself to
// SSadmin_verbs.dynamic_invoke_verb; the port's client invokes the verb datum directly (the Admin Verb Panel, the console's
// admin-verb), so it is not declared.

// tg: code/modules/admin/verb_datums/_admin_verb_datum.dm:8
public partial class datum_admin_verb : datum
{
    // GENERAL_PROTECT_DATUM(/datum/admin_verb) (:1, __DEFINES/_protect.dm:3): no variable viewing or editing, no proc calls, no savefile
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

    // tg: code/modules/admin/verb_datums/_admin_verb_datum.dm:17
    public override object Destroy(float? force = null)
    {
        if (!Dm.truthy(force))
            return QDEL_HINT_LETMELIVE;
        return base.Destroy(force);
    }

    /// Assigns the verb to the admin.
    // tg: code/modules/admin/verb_datums/_admin_verb_datum.dm:23
    public virtual void assign_to_client(client admin)
    {
        add_verb(admin, verb_path);
    }

    /// Unassigns the verb from the admin.
    // tg: code/modules/admin/verb_datums/_admin_verb_datum.dm:27
    public virtual void unassign_from_client(client admin)
    {
        remove_verb(admin, verb_path);
    }

    // tg: code/modules/admin/verb_datums/_admin_verb_datum.dm:30
    public virtual object get_verb_path() => verb_path;

    // tg: code/__DEFINES/admin_verb.dm:77
    public virtual object __avd_get_verb_path()
    {
        throw Dm.CRASH("__avd_get_verb_path not defined. use the macro", "code/__DEFINES/admin_verb.dm", 78);
    }

    // tg: code/__DEFINES/admin_verb.dm:79
    public virtual async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        throw Dm.CRASH("__avd_do_verb not defined. use the macro", "code/__DEFINES/admin_verb.dm", 80);
    }

    // tg: code/__DEFINES/admin_verb.dm:81
    public virtual object __avd_check_should_exist() => TRUE;

    /// <summary>
    /// The port's home of the VERB_ARG statics in a verb's body (<c>var/static/____reg_x = ____register_verb_arg(...)</c>,
    /// __DEFINES/verb.dm:179-213): BYOND evaluates them at world start; SSadmin_verbs.setup_verb_list calls this just before it reads
    /// <c>GLOB.____pending_verb_args</c>. A verb with arguments overrides it with one register call per VERB_ARG line, in order.
    /// </summary>
    public virtual void __avd_register_args()
    {
    }
}

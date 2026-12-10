// Translated from tgstation (snapshot 1d99bd7f): code/controllers/admin.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the stat panel's clickable lines (/obj/effect/statclick) and the two verbs. DEVIATION(DV1043): Restart
// Controller does not restart the Master (its Recover, which hands a running Master's subsystems to a new one, is not translated, so a
// new Master would run a second set of subsystems beside the first): it says so; the Failsafe it restarts is the skeleton DV10 describes.

// Clickable stat() button.
// tg: code/controllers/admin.dm:2
public partial class obj_effect_statclick : obj_effect
{
    // The New() that INITIALIZE_IMMEDIATE(/obj/effect/statclick) defines (__DEFINES/subsystems.dm:96; inline, rules 11.1 (c), (d))
    // tg: code/controllers/admin.dm:7
    [DmParams("loc")]
    public override async DmTask New(params object[] __extra)
    {
        object loc = Dm.arg(__extra, 0);
        await base.New(Dm.forward(__extra, loc));
        if (SSatoms == null) // rules 10.6: a test harness makes GLOB (the ticket list statclicks) before SSatoms, which the Master makes first
            return;
        if (!Dm.truthy(Dm.bitand(flags_1, INITIALIZED_1)))
        {
            float previous_initialized_value = SSatoms.initialized;
            SSatoms.initialized = INITIALIZATION_INNEW_MAPLOAD;
            DmList args = Dm.args(Dm.forward(__extra, loc));
            args[1] = TRUE;
            SSatoms.InitAtom(this, FALSE, args);
            SSatoms.initialized = previous_initialized_value;
        }
    }

    // tg: code/controllers/admin.dm:9
    [DmParams("mapload", "text", "target")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object text = Dm.arg(__extra, 0);
        object target = Dm.arg(__extra, 1);
        object dot = base.Initialize(mapload, __extra);
        name = text as string ?? (text == null ? null : Dm.text("[]", text));
        this.target = target;
        if (isdatum(target)) //Harddel man bad
            RegisterSignal(target as datum, COMSIG_QDELETING, nameof(cleanup));
        return dot;
    }

    // tg: code/controllers/admin.dm:16
    public override object Destroy(float? force = null)
    {
        target = null;
        return base.Destroy(force);
    }

    // tg: code/controllers/admin.dm:20
    [SignalHandler]
    public virtual void cleanup()
    {
        qdel(this);
    }

    // tg: code/controllers/admin.dm:24
    public virtual obj_effect_statclick update(object text = null)
    {
        name = text as string ?? (text == null ? null : Dm.text("[]", text));
        return this;
    }
}

// tg: code/controllers/admin.dm:28
public partial class obj_effect_statclick_debug : obj_effect_statclick
{
    // tg: code/controllers/admin.dm:31
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (usr.client?.holder == null || target == null)
            return null;
        if (!Dm.truthy(@class))
        {
            if (target is datum_controller_subsystem)
                @class = "subsystem";
            else if (target is datum_controller)
                @class = "controller";
            else if (isdatum(target))
                @class = "datum";
            else
                @class = "unknown";
        }

        await usr.client.debug_variables(target);
        message_admins(Dm.text("Admin [] is debugging the [] [].", key_name_admin(usr), target, @class));
        return null;
    }
}

// tg: code/controllers/admin.dm:47  ADMIN_VERB(restart_controller, R_DEBUG, "Restart Controller", "Restart one of the various periodic loop controllers for the game (be careful!)", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_restart_controller : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg_list(typeof(datum_admin_verb_restart_controller), "/datum/admin_verb/restart_controller/proc/__avd_do_verb", "controller", Dm.list("Master", "Failsafe"));
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object controller = structured_args["controller"];
        switch (Dm.str(controller))
        {
            case "Master":
                // Recreate_MC(): see the file's header
                Dm.Deferred("code/controllers/admin.dm:51", "Restart Controller: the Master's Recover (a new Master takes over the old one's subsystems) is not translated");
                to_chat(user, span_warning("The Master Controller cannot be restarted in this game: a new one could not take over the running subsystems."), confidential: TRUE);
                return;
            case "Failsafe":
                await Dm.new_async<datum_controller_failsafe>();
                break;
            default:
                to_chat(user, span_warning("Pick Master or Failsafe."), confidential: TRUE);
                return;
        }

        message_admins(Dm.text("Admin [] has restarted the [] controller.", key_name_admin(user), controller));
    }
}

// tg: code/controllers/admin.dm:59  ADMIN_VERB(debug_controller, R_DEBUG, "Debug Controller", "Debug the various periodic loop controllers for the game (be careful!)", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_debug_controller : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList controllers = Dm.list();
        DmList controller_choices = Dm.list();

        // the controllers that are global vars and no subsystem (tg scans global.vars, which is not translated, rules 10.7)
        foreach (datum_controller var_controller in new datum_controller[] { Master, Failsafe, GLOB, config })
        {
            if (var_controller == null || var_controller is datum_controller_subsystem)
                continue;
            controllers[var_controller.name] = var_controller; //we use an associated list to ensure clients can't hold references to controllers
            Dm.append(ref controller_choices, var_controller.name);
        }

        object controller_string = await tgui_input_list(user, "Select controller to debug", "Debug Controller", controller_choices); // input() as null|anything in (DV217)
        var controller = controllers[controller_string] as datum_controller;

        if (controller == null)
            return;

        await user.debug_variables(controller);

        message_admins(Dm.text("Admin [] is debugging the [] controller.", key_name_admin(user), controller));
    }
}

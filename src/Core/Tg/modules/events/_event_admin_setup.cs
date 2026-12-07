// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/_event_admin_setup.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The prototypes but multiple_choice (tgui_input_checkboxes is not translated: the one event that uses it, the space vines, keeps its
// setup untranslated). The setups of the events are in the events' own files. An event whose setup type has no translated procs is
// asked through prompt_admin_setups below, which skips that setup and tells the admins.

public partial class datum_round_event_control
{
    // PORT: the loop of tg's force_event.dm:80 and secrets.dm:157, which both ask every setup of an event and stop at a cancel. A setup
    // type whose procs are not translated (the generated-only classes) is skipped with a message to the admins; false means cancelled.
    public virtual async DmTask<bool> prompt_admin_setups()
    {
        foreach (datum_event_admin_setup admin_setup_datum in Dm.each_cast<datum_event_admin_setup>(admin_setup))
        {
            if (Attribute.IsDefined(admin_setup_datum.GetType(), typeof(DmGeneratedOnlyAttribute), inherit: false))
            {
                message_admins(Dm.text("The options of the []'s admin setup [] are not ported: the event runs without them.", name, admin_setup_datum.GetType().Name));
                continue;
            }
            if (Dm.eq(await admin_setup_datum.prompt_admins(), ADMIN_CANCEL_EVENT))
                return false;
        }
        return true;
    }
}

/// Datum that holds a proc for additional options when running an event.
/// Prototypes are declared here, non-prototypes on the event files.
// tg: code/modules/events/_event_admin_setup.dm:3
public partial class datum_event_admin_setup : datum
{
    // tg: code/modules/events/_event_admin_setup.dm:8
    public override async DmTask New(params object[] __extra)
    {
        event_control = Dm.arg(__extra, 0) as datum_round_event_control;
        await DmTask.CompletedTask;
    }

    // tg: code/modules/events/_event_admin_setup.dm:11
    public virtual async DmTask<object> prompt_admins()
    {
        await DmTask.CompletedTask;
        CRASH(Dm.text("Unimplemented prompt_admins() on []'s admin setup.", event_control));
        return null;
    }

    // tg: code/modules/events/_event_admin_setup.dm:15
    public virtual object apply_to_event(datum_round_event @event = null)
    {
        CRASH(Dm.text("Unimplemented apply_to_event() on []'s admin setup.", event_control));
        return null;
    }
}

/// A very common pattern is picking from a tgui list input, so this does that.
/// Supply a list in `get_list` and prompt admins will have the admin pick from it or cancel.
// tg: code/modules/events/_event_admin_setup.dm:22
public partial class datum_event_admin_setup_listed_options : datum_event_admin_setup
{
    // tg: code/modules/events/_event_admin_setup.dm:31
    public virtual object get_list()
    {
        CRASH(Dm.text("Unimplemented get_list() on []'s admin setup.", event_control));
        return null;
    }

    // tg: code/modules/events/_event_admin_setup.dm:35
    public override async DmTask<object> prompt_admins()
    {
        DmList options = get_list() as DmList;
        if (Dm.truthy(special_run_option))
            options.Insert(1, special_run_option);
        if (Dm.truthy(normal_run_option))
            options.Insert(1, normal_run_option);
        chosen = await tgui_input_list(usr, input_text, event_control.name, options);
        if (!Dm.truthy(chosen))
            return ADMIN_CANCEL_EVENT;
        if (Dm.truthy(normal_run_option) && Dm.eq(chosen, normal_run_option))
            chosen = null; //no admin pick = runs as normal
        return null;
    }
}

/// For admin setups that want a custom string. Suggests what the event would have picked normally.
// tg: code/modules/events/_event_admin_setup.dm:50
public partial class datum_event_admin_setup_text_input : datum_event_admin_setup
{
    /// Returns a string to suggest to the admin, which would be what the event would have chosen.
    /// No suggestion if an empty string, which is default behavior.
    // tg: code/modules/events/_event_admin_setup.dm:56
    public virtual object get_text_suggestion()
    {
        return "";
    }

    // tg: code/modules/events/_event_admin_setup.dm:59
    public override async DmTask<object> prompt_admins()
    {
        object suggestion = get_text_suggestion();
        chosen = await tgui_input_text(usr, input_text, event_control.name, suggestion);
        if (!Dm.truthy(chosen))
            return ADMIN_CANCEL_EVENT;
        return null;
    }
}

/// Some events are not always a good idea when a game state is in a certain situation.
/// This runs a check and warns the admin.
// tg: code/modules/events/_event_admin_setup.dm:66
public partial class datum_event_admin_setup_warn_admin : datum_event_admin_setup
{
    // tg: code/modules/events/_event_admin_setup.dm:73
    public override async DmTask<object> prompt_admins()
    {
        if (!Dm.truthy(should_warn()))
            return null;
        var admin = usr;
        if (Dm.eq(await tgui_alert(usr, Dm.text("WARNING: []", warning_text), event_control.name, Dm.list("Yes", "No")), "Yes"))
        {
            if (Dm.truthy(snitch_text))
                message_admins(Dm.text("[] []", admin.ckey, snitch_text));
        }
        else
            return ADMIN_CANCEL_EVENT;
        return null;
    }

    /// Returns whether the admin should get an alert.
    // tg: code/modules/events/_event_admin_setup.dm:84
    public virtual object should_warn()
    {
        CRASH(Dm.text("Unimplemented should_warn() on []'s admin setup.", event_control));
        return null;
    }

    // tg: code/modules/events/_event_admin_setup.dm:88
    public override object apply_to_event(datum_round_event @event = null)
    {
        return null;
    }
}

// tg: code/modules/events/_event_admin_setup.dm:91
public partial class datum_event_admin_setup_set_location : datum_event_admin_setup
{
    // tg: code/modules/events/_event_admin_setup.dm:96
    public override async DmTask<object> prompt_admins()
    {
        object set_location = await tgui_alert(usr, input_text, event_control.name, Dm.list("Yes", "No", "Cancel"));
        switch (Dm.str(set_location))
        {
            case "Yes":
                chosen_turf = get_turf(usr);
                break;
            case "No":
                chosen_turf = null;
                break;
            default:
                return ADMIN_CANCEL_EVENT;
        }
        return null;
    }
}

// tg: code/modules/events/_event_admin_setup.dm:106
public partial class datum_event_admin_setup_input_number : datum_event_admin_setup
{
    // tg: code/modules/events/_event_admin_setup.dm:117
    public override async DmTask<object> prompt_admins()
    {
        chosen_value = await tgui_input_number(usr, input_text, event_control.name, default_value, max_value, min_value);
        if (chosen_value == null)
            return ADMIN_CANCEL_EVENT;
        return null;
    }
}

///For events that mandate a set number of candidates to function
// tg: code/modules/events/_event_admin_setup.dm:124
public partial class datum_event_admin_setup_minimum_candidate_requirement : datum_event_admin_setup
{
    // tg: code/modules/events/_event_admin_setup.dm:131
    public override async DmTask<object> prompt_admins()
    {
        float candidate_count = Dm.num(count_candidates());
        if (candidate_count < min_candidates)
        {
            await tgui_alert(usr, output_text, "Error");
            return ADMIN_CANCEL_EVENT;
        }
        await tgui_alert(usr, Dm.text("[] candidates found!", candidate_count), event_control.name);
        return null;
    }

    /// Checks for candidates. Should return the total number of candidates
    // tg: code/modules/events/_event_admin_setup.dm:139
    public virtual object count_candidates()
    {
        CRASH(Dm.text("Unimplemented count_candidates() on []'s admin setup.", event_control));
        return null;
    }

    // tg: code/modules/events/_event_admin_setup.dm:143
    public override object apply_to_event(datum_round_event @event = null)
    {
        return null;
    }
}

///For events that require a true/false question
// tg: code/modules/events/_event_admin_setup.dm:146
public partial class datum_event_admin_setup_question : datum_event_admin_setup
{
    // tg: code/modules/events/_event_admin_setup.dm:153
    public override async DmTask<object> prompt_admins()
    {
        object response = await tgui_alert(usr, input_text, event_control.name, Dm.list("Yes", "No", "Cancel"));
        switch (Dm.str(response))
        {
            case "Yes":
                chosen = TRUE;
                break;
            case "No":
                chosen = FALSE;
                break;
            default:
                return ADMIN_CANCEL_EVENT;
        }
        return null;
    }
}

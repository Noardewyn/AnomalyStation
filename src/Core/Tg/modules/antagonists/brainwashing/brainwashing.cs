// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/brainwashing/brainwashing.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: brainwash(), which imprints directives on a mind as the objectives of the brainwashed victim's antagonist datum
// (the brainwashing surgery, the neural imprinter and the admins' tool give it; a lobotomy or brain surgery clears it), and the
// datum itself with its info window (the client's Interfaces/AntagInfoBrainwashed.cs). The var blocks are generated
// (D111); the directive objective is var-only.

public static partial class GlobalProcs
{
    // tg: code/modules/antagonists/brainwashing/brainwashing.dm:1
    public static async DmTask brainwash(mob_living brainwash_victim = null, object directives = null)
    {
        if (brainwash_victim.mind == null)
            return;
        if (!islist(directives))
            directives = Dm.list(directives);
        datum_mind brainwash_mind = brainwash_victim.mind;
        var brainwashed_datum = brainwash_mind.has_antag_datum(typeof(datum_antagonist_brainwashed)) as datum_antagonist_brainwashed;
        if (brainwashed_datum != null)
        {
            foreach (object O in Dm.each(directives))
            {
                datum_objective_brainwashing objective = Dm.@new<datum_objective_brainwashing>(O);
                Dm.append(brainwashed_datum.objectives, objective);
            }
            await brainwashed_datum.greet();
        }
        else
        {
            brainwashed_datum = Dm.@new<datum_antagonist_brainwashed>();
            foreach (object O in Dm.each(directives))
            {
                datum_objective_brainwashing objective = Dm.@new<datum_objective_brainwashing>(O);
                Dm.append(brainwashed_datum.objectives, objective);
            }
            await brainwash_mind.add_antag_datum(brainwashed_datum);
        }

        string begin_message = I18n.T(" has been brainwashed with the following objectives: ");
        string obj_message = Dm.str(english_list(directives as DmList));
        string rendered = begin_message + obj_message;
        if (rendered.Length == 0 || ",:;.?!'-".IndexOf(rendered[^1]) < 0)
            rendered += "."; //Good punctuation is important :)
        deadchat_broadcast(rendered, Dm.text("<b>[]</b>", brainwash_victim), follow_target: brainwash_victim, turf_target: get_turf(brainwash_victim), message_type: DEADCHAT_ANNOUNCEMENT);
        if (Dm.truthy(check_holidays(APRIL_FOOLS)))
        {
            // Note: most of the time you're getting brainwashed you're unconscious
            await brainwash_victim.say(I18n.T("You son of a bitch! I'm in."), forced: "That son of a bitch! They're in. (April Fools)");
        }
    }
}

// tg: code/modules/antagonists/brainwashing/brainwashing.dm:31
public partial class datum_antagonist_brainwashed : datum_antagonist
{
    // tg: code/modules/antagonists/brainwashing/brainwashing.dm:44
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await base.ui_static_data(user);
        DmList data = Dm.list();
        data["objectives"] = get_objectives();
        return data;
    }

    // tg: code/modules/antagonists/brainwashing/brainwashing.dm:50
    public override async DmTask farewell()
    {
        to_chat(owner, span_warning(I18n.T("Your mind suddenly clears...")));
        to_chat(owner, Dm.text("<big>[]</big>", span_warning(Dm.text("<b>[]</b>", I18n.T("You feel the weight of the Directives disappear! You no longer have to obey them.")))));
        if (owner.current != null)
        {
            mob_living owner_mob = owner.current as mob_living;
            owner_mob?.log_message(Dm.text("is no longer brainwashed with the objectives: [].", english_list(objectives)), LOG_ATTACK);
        }
        await owner.announce_objectives();
        await base.farewell();
    }

    // tg: code/modules/antagonists/brainwashing/brainwashing.dm:59
    public override async DmTask admin_add(datum_mind new_owner = null, mob admin = null)
    {
        if (new_owner.current is not mob_living_carbon C)
            return;
        DmList objectives = Dm.list();
        do
        {
            object objective = await tgui_input_text(admin, "Add an objective", "Brainwashing", max_length: MAX_MESSAGE_LEN);
            if (Dm.truthy(objective))
                Dm.append(objectives, objective);
        }
        while (Dm.eq(await tgui_alert(admin, "Add another objective?", "More Brainwashing", Dm.list("Yes", "No")), "Yes"));

        if (Dm.eq(await tgui_alert(admin, "Confirm Brainwashing?", "Are you sure?", Dm.list("Yes", "No")), "No"))
            return;

        if (!Dm.truthy(LAZYLEN(objectives)))
            return;

        if (QDELETED(C))
        {
            to_chat(admin, "Mob doesn't exist anymore");
            return;
        }

        await brainwash(C, objectives);
        object obj_list = english_list(objectives);
        message_admins(Dm.text("[] has brainwashed [] with the following objectives: [].", key_name_admin(admin), key_name_admin(C), obj_list));
        C.log_message(Dm.text("has been force-brainwashed with the objective '[]' by admin []", obj_list, key_name(admin)), LOG_VICTIM, log_globally: FALSE);
        log_admin(Dm.text("[] has brainwashed [] with the following objectives: [].", key_name(admin), key_name(C), obj_list));
    }
}

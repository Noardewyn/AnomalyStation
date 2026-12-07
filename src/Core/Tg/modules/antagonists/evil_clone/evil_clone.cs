// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/evil_clone/evil_clone.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the evil clone, the experimental cloner's rare antagonist who must kill everyone else wearing their name, and its
// objective. The var blocks are generated.

/// Antag datum associated with the experimental cloner
// tg: code/modules/antagonists/evil_clone/evil_clone.dm:2
public partial class datum_antagonist_evil_clone : datum_antagonist
{
    // tg: code/modules/antagonists/evil_clone/evil_clone.dm:11
    public override async DmTask on_gain()
    {
        if (Dm.truthy(owner.current))
            name = Dm.text("[] Prime", owner.current.real_name);
        await forge_objectives();
        await base.on_gain();
    }

    // tg: code/modules/antagonists/evil_clone/evil_clone.dm:17
    public override async DmTask greet()
    {
        if (Dm.truthy(silent))
            return;
        play_stinger();
        mob_living current_mob = owner.current as mob_living;
        if (current_mob != null)
        {
            to_chat(current_mob, span_big(I18n.T("You are [].", current_mob.real_name)));
            to_chat(current_mob, span_hypnophrase(I18n.T("You are the <b>only</b> [].", current_mob.real_name)));
            to_chat(current_mob, span_boldwarning(I18n.T("Anyone else pretending to be [] must be punished.", current_mob.real_name)));
        }
        await owner.announce_objectives();
    }

    // tg: code/modules/antagonists/evil_clone/evil_clone.dm:27
    public override async DmTask forge_objectives(params object[] __extra)
    {
        await DmTask.CompletedTask;
        datum_objective_accept_no_substitutes objective = Dm.@new<datum_objective_accept_no_substitutes>();
        objective.owner = owner;
        objective.set_target_name(owner.current?.real_name);
        Dm.append(ref objectives, objective);
    }
}

/// Kill everyone with the same name as you
// tg: code/modules/antagonists/evil_clone/evil_clone.dm:35
public partial class datum_objective_accept_no_substitutes : datum_objective
{
    /// Set the name to check for
    // tg: code/modules/antagonists/evil_clone/evil_clone.dm:42
    public virtual void set_target_name(object new_name = null)
    {
        target_name = new_name;
        explanation_text = I18n.T("Ensure that nobody with the name [] remains alive.", target_name);
    }

    // tg: code/modules/antagonists/evil_clone/evil_clone.dm:46
    public override object check_completion()
    {
        if (!Dm.truthy(target_name))
            return FALSE; // Well we forgot to check for a name

        foreach (mob_living someone in Dm.each<mob_living>(GLOB.player_list)) // We will generously not include people who logged out or ghosted
        {
            if (someone.stat == DEAD)
                continue;
            if (someone == owner.current)
                continue;
            if (Dm.eq(someone.real_name, target_name))
                return FALSE;
        }

        return TRUE;
    }

    // tg: code/modules/antagonists/evil_clone/evil_clone.dm:59
    public override async DmTask admin_edit(mob admin = null)
    {
        await admin_simple_target_pick(admin);
        if (Dm.truthy(target.current))
            set_target_name(target.current.real_name);
    }
}

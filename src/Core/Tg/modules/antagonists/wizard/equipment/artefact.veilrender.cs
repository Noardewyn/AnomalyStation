// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/artefact.dm:3-160
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The veil renders: one blow on reality itself opens a rend that pours out what the blade calls for (a tear in reality for the
// veil render, cows for the veal render, clowns and clown hulks for the honk renders).

// tg: code/modules/antagonists/wizard/equipment/artefact.dm:6
public partial class obj_item_veilrender : obj_item
{
    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:29
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        if (charges > 0)
        {
            Dm.@new<obj_effect_rend>(get_turf(user), spawn_type, spawn_amt, rend_desc, spawn_fast);
            charges--;
            user.visible_message(span_bolddanger(I18n.T("[] hums with power as [] deals a blow to [] itself!", this, user, activate_descriptor)));
        }
        else
        {
            to_chat(user, span_danger(I18n.T("The unearthly energies that powered the blade are now dormant.")));
        }
        await DmTask.CompletedTask;
        return null;
    }
}

// tg: code/modules/antagonists/wizard/equipment/artefact.dm:37
public partial class obj_effect_rend : obj_effect
{
    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:48
    [DmParams("mapload", "spawn_type", "spawn_amt", "desc", "spawn_fast")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object spawn_type = Dm.arg(__extra, 0);
        object spawn_amt = Dm.arg(__extra, 1);
        object desc = Dm.arg(__extra, 2);
        object spawn_fast = Dm.arg(__extra, 3);
        object dot = base.Initialize(mapload, __extra);
        spawn_path = spawn_type as System.Type;
        spawn_amt_left = Dm.num(spawn_amt);
        this.desc = desc as string;
        this.spawn_fast = Dm.num(spawn_fast);
        START_PROCESSING(SSobj, this);
        return dot;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:56
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (!Dm.truthy(spawn_fast))
        {
            if (Dm.locate<mob>(loc) != null)
                return null;
        }
        Dm.@new(spawn_path, loc);
        spawn_amt_left--;
        if (spawn_amt_left <= 0)
        {
            qdel(this);
            return PROCESS_KILL;
        }
        return null;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:66
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (!HAS_TRAIT(tool, TRAIT_NULLROD_ITEM))
            return NONE;

        user.visible_message(span_danger(I18n.T("[] seals \\the [] with \\the [].", user, this, tool)));
        qdel(this);
        await DmTask.CompletedTask;
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:74
    public override async DmTask<object> singularity_act()
    {
        await DmTask.CompletedTask;
        return null;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:77
    public override async DmTask<object> singularity_pull(atom singularity = null, object current_size = null)
    {
        await DmTask.CompletedTask;
        return null;
    }
}

/// Tear in reality, spawned by the veil render
// tg: code/modules/antagonists/wizard/equipment/artefact.dm:111
public partial class obj_tear_in_reality : obj
{
    private const int TEAR_IN_REALITY_CONSUME_RANGE = 3; // tg: code/modules/antagonists/wizard/equipment/artefact.dm:107 (file-local)
    private const int TEAR_IN_REALITY_SINGULARITY_SIZE = STAGE_FOUR; // tg: code/modules/antagonists/wizard/equipment/artefact.dm:108 (file-local)

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:128
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);

        Waiting.NoSleep(AddComponent(
            typeof(datum_component_singularity),
            Dm.named("consume_range", TEAR_IN_REALITY_CONSUME_RANGE),
            Dm.named("notify_admins", !Dm.truthy(mapload) ? TRUE : FALSE),
            Dm.named("roaming", FALSE),
            Dm.named("singularity_size", TEAR_IN_REALITY_SINGULARITY_SIZE)
        ));
        return dot;
    }

    // A telekinetic touch shows the mind what lies behind the tear: its sanity drops to nothing, it takes every severe trauma,
    // and ten seconds later the body bleeds out its organs and dies.
    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:139
    public override async DmTask<object> attack_tk(mob user = null)
    {
        if (!iscarbon(user))
            return null;
        object dot = COMPONENT_CANCEL_ATTACK_CHAIN;
        var jedi = (mob_living_carbon)user;
        if (jedi.mob_mood.sanity < 15)
            return dot; //they've already seen it and are about to die, or are just too insane to care
        to_chat(jedi, span_userdanger(I18n.T("OH GOD! NONE OF IT IS REAL! NONE OF IT IS REEEEEEEEEEEEEEEEEEEEEEEEAL!")));
        jedi.mob_mood.sanity = 0;
        foreach (System.Type lore in Dm.each_cast<System.Type>(typesof(typeof(datum_brain_trauma_severe))))
            await jedi.gain_trauma(lore);
        _addtimer(Dm.@new<datum_callback>(this, nameof(deranged), jedi), 10 * SECONDS, file: "code/modules/antagonists/wizard/equipment/artefact.dm", line: 150);
        return dot;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:152
    public virtual async DmTask deranged(mob_living_carbon C = null)
    {
        if (C == null || C.stat == DEAD)
            return;
        await C.vomit(VOMIT_CATEGORY_BLOOD, lost_nutrition: 0, distance: 3);
        await C.spew_organ(3, 2);
        C.investigate_log("has died from using telekinesis on a tear in reality.", INVESTIGATE_DEATHS);
        await C.death();
    }
}

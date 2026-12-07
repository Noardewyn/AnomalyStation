// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/ruin_defender/blob_of_flesh.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the mass of flesh, a slow, painful blob that grabs whoever it hits and starts assimilating them, leaving a trail
// of blood; its devour action is the ooze's consume action with its own verb and time. The var blocks, the AI controller and its
// behaviour tree are generated.

// tg: code/modules/mob/living/basic/ruin_defender/blob_of_flesh.dm:12
public partial class mob_living_basic_fleshblob : mob_living_basic
{
    // tg: code/modules/mob/living/basic/ruin_defender/blob_of_flesh.dm:39
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        grant_actions_by_list(Dm.list(typeof(datum_action_consume_fleshblob)));
        ADD_TRAIT(this, TRAIT_STRONG_GRABBER, INNATE_TRAIT);
        Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), typeof(obj_effect_gibspawner_generic)));
        Waiting.NoSleep(AddComponent(
            typeof(datum_component_blood_walk),
            Dm.named("blood_type", typeof(obj_effect_decal_cleanable_blood_trail_holder)),
            Dm.named("target_dir_change", TRUE)));
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/blob_of_flesh.dm:49
    public override async DmTask<object> container_resist_act(mob_living user = null, params object[] __extra)
    {
        object dot = await base.container_resist_act(user, __extra);
        if (!Dm.truthy(await do_after(user, 4 * SECONDS, target: this, timed_action_flags: Dm.bitor(Dm.bitor(IGNORE_TARGET_LOC_CHANGE, IGNORE_USER_LOC_CHANGE), IGNORE_INCAPACITATED))))
            return FALSE;
        datum_action_consume_fleshblob consume = Dm.locate<datum_action_consume_fleshblob>(actions);
        if (consume == null)
            return dot;
        consume.stop_consuming();
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/blob_of_flesh.dm:57
    public override async DmTask<object> melee_attack(atom target = null, DmList modifiers = null, float? ignore_cooldown = null)
    {
        mob_living living_target = target as mob_living;
        if (target.loc == this || pulling == target)
            return FALSE;
        object dot = await base.melee_attack(target, modifiers, ignore_cooldown ?? FALSE);
        if (!istype(living_target, typeof(mob_living)) || dot == null) // we deal 0 damage
            return dot;
        await start_pulling(living_target, state: GRAB_AGGRESSIVE);
        datum_action_consume_fleshblob consume = Dm.locate<datum_action_consume_fleshblob>(actions);
        if (consume == null)
            return dot;
        await consume.Trigger(); // subtrees wouldve spammed this shit repeatedly anyway
        return dot;
    }
}

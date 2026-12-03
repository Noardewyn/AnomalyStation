// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/alien/maid.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the xenomorph maid, who cleans what she walks over and polishes what she attacks, and the escape shuttle's
// barmaid, with the captain's access and invulnerable while aboard. The var blocks are generated.

// tg: code/modules/mob/living/basic/alien/maid.dm:1
public partial class mob_living_basic_alien_maid : mob_living_basic_alien
{
    // tg: code/modules/mob/living/basic/alien/maid.dm:15
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_cleaning)));
        return dot;
    }

    ///Handles the maid attacking other players, cancelling the attack to clean up instead.
    // tg: code/modules/mob/living/basic/alien/maid.dm:20
    public override async DmTask<object> early_melee_attack(atom target = null, DmList modifiers = null, float? ignore_cooldown = null)
    {
        object dot = await base.early_melee_attack(target, modifiers, ignore_cooldown);
        if (Dm.truthy(dot))
            return dot;

        await target.wash(CLEAN_SCRUB);
        if (target is obj_effect_decal_cleanable)
            visible_message(span_notice(I18n.T("[] cleans up \\the [].", this, target)));
        else
            visible_message(span_notice(I18n.T("[] polishes \\the [].", this, target)));
        return BASIC_MOB_END_ATTACK_CHAIN_COOLDOWN;
    }
}

/**
 * Barmaid special type
 * Spawns on emergency shuttles, has access to them and godmode while inside of them.
 */
// tg: code/modules/mob/living/basic/alien/maid.dm:36
public partial class mob_living_basic_alien_maid_barmaid : mob_living_basic_alien_maid
{
    // tg: code/modules/mob/living/basic/alien/maid.dm:49
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        // Simple bot ID card that can hold all accesses. Someone turn access into a component at some point, please.
        access_card = Dm.@new<obj_item_card_id_advanced_simple_bot>(this);

        // a room with no SSid_access (a toy room's sweep; in tg it always initializes first) has no trims: the card stays empty
        datum_id_trim cap_trim = SSid_access?.trim_singletons_by_path?[typeof(datum_id_trim_job_captain)] as datum_id_trim;
        if (cap_trim != null)
            access_card.add_access(Dm.add(Dm.add(cap_trim.access, cap_trim.wildcard_access), Dm.list(ACCESS_CENT_BAR)) as DmList);

        ADD_TRAIT(access_card, TRAIT_NODROP, ABSTRACT_ITEM_TRAIT);
        Waiting.NoSleep(AddComponentFrom(ROUNDSTART_TRAIT, typeof(datum_component_area_based_godmode), Dm.named("area_type", typeof(area_shuttle_escape)), Dm.named("allow_area_subtypes", TRUE)));
        return dot;
    }

    // tg: code/modules/mob/living/basic/alien/maid.dm:60
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref access_card);
        return base.Destroy(force);
    }
}

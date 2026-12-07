// Translated from tgstation (snapshot 1d99bd7f): code/datums/status_effects/buffs.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_status_effect_blessing_of_insanity : datum_status_effect
{
    // tg: code/datums/status_effects/buffs.dm:568
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        MODIFY_PHYSIOLOGY(owner, BRUTE, 0.5f);
        MODIFY_PHYSIOLOGY(owner, BURN, 0.5f);
        MODIFY_PHYSIOLOGY(owner, TOX, 0.5f);
        MODIFY_PHYSIOLOGY(owner, OXY, 0.5f);
        MODIFY_PHYSIOLOGY(owner, STAMINA, 0.5f);
        owner.add_filter("mad_glow", 2, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", "#eed811c9"), Dm.kv("size", 2)));
        await owner.AddElement(typeof(datum_element_forced_gravity), 0);
        await owner.AddElement(typeof(datum_element_simple_flying));
        await owner.add_stun_absorption(source: id, priority: 4);
        owner.add_movespeed_mod_immunities(id, typeof(datum_movespeed_modifier_damage_slowdown));
        ADD_TRAIT(owner, TRAIT_FREE_HYPERSPACE_MOVEMENT, TRAIT_STATUS_EFFECT(id));
        owner.playsound_local(get_turf(owner), "sound/effects/chemistry/ahaha.ogg", 100, TRUE, use_reverb: TRUE);
        return TRUE;
    }

    // tg: code/datums/status_effects/buffs.dm:583
    public override DmTask<object> on_remove()
    {
        MODIFY_PHYSIOLOGY(owner, BRUTE, 2);
        MODIFY_PHYSIOLOGY(owner, BURN, 2);
        MODIFY_PHYSIOLOGY(owner, TOX, 2);
        MODIFY_PHYSIOLOGY(owner, OXY, 2);
        MODIFY_PHYSIOLOGY(owner, STAMINA, 2);
        owner.remove_filter("mad_glow");
        owner.RemoveElement(typeof(datum_element_forced_gravity), 0);
        owner.RemoveElement(typeof(datum_element_simple_flying));
        owner.remove_stun_absorption(id);
        owner.remove_movespeed_mod_immunities(id, typeof(datum_movespeed_modifier_damage_slowdown));
        REMOVE_TRAIT(owner, TRAIT_FREE_HYPERSPACE_MOVEMENT, TRAIT_STATUS_EFFECT(id));
        return DmTask<object>.FromResult(null);
    }
}

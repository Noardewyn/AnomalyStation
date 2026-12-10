// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/jungle/seedling/seedling_projectiles.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the seedling's solar energy bolt, which the jungle's own creatures shrug off (the solar beam's visual,
// /obj/effect/temp_visual/solarbeam_killsat, is a var block). The var blocks are generated (D111).

// tg: code/modules/mob/living/basic/jungle/seedling/seedling_projectiles.dm:1
public partial class obj_projectile_seedling : obj_projectile
{
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling_projectiles.dm:14
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        if (target is not mob_living living_target)
            return await base.on_hit(target, blocked, pierce_hit);

        if (Dm.truthy(living_target.has_faction(FACTION_JUNGLE)))
            return BULLET_ACT_BLOCK;

        return await base.on_hit(target, blocked, pierce_hit);
    }
}

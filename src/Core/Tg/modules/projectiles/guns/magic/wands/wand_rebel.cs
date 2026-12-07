// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_rebel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_rebel.dm:33
public partial class obj_projectile_magic_rebellion : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_rebel.dm:41
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        valid_zones = GLOB.limb_zones.Copy();
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_rebel.dm:45
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (target is not mob_living_carbon victim)
        {
            if (target is mob_living living)
                await living.apply_damage(35, BRUTE, sharpness: SHARP_EDGED);
            return result;
        }
        obj_item_bodypart limb = null;
        while (limb == null && valid_zones.len > 0)
            limb = victim.get_bodypart(Dm.str(pick_n_take(valid_zones))) as obj_item_bodypart;
        if (limb == null)
        {
            await victim.apply_damage(35, BRUTE, wound_bonus: 20, sharpness: SHARP_EDGED);
            return result;
        }
        var animate_item = Dm.truthy(Dm.bitand(limb.bodypart_flags, BODYPART_PSEUDOPART))
            ? victim.get_item_for_held_index(limb.held_index) as atom : limb;
        await limb.dismember(silent: FALSE, wounding_type: WOUND_SLASH);
        if (!QDELETED(animate_item) && await animate_item.animate_atom_living(firer as mob_living) is mob_living bully && bully.ai_controller is datum_ai_controller controller)
        {
            controller.set_blackboard_key(BB_CURRENT_TARGET, victim);
            await controller.ai_interact(victim, combat_mode: TRUE);
        }
        return result;
    }
}

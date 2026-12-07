// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_plague.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_plague.dm:34
public partial class obj_projectile_magic_plague : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_plague.dm:40
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (!Dm.eq(result, BULLET_ACT_BLOCK) && target is mob_living_carbon_human human && !(blocked >= 100))
        {
            await human.ContactContractDisease(Dm.@new<datum_disease_verminous_plague>());
            if (Dm.locate_type(typeof(datum_disease_verminous_plague), human.diseases) is datum_disease_verminous_plague curse && !QDELETED(curse))
            {
                if (curse.stage < 2)
                    await curse.update_stage(2);
                else
                    await curse.spawn_mob();
            }
        }
        return result;
    }
}

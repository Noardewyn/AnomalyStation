// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_freeze.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_freeze.dm:41
public partial class obj_projectile_magic_freeze : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_freeze.dm:47
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        var tile = get_turf(target);
        if (isfloorturf(tile) && !isspaceturf(tile) && !isindestructiblefloor(tile))
            await tile.ChangeTurf(typeof(turf_open_floor_fakeice_slippery), flags: CHANGETURF_INHERIT_AIR);
        if (target is obj item)
        {
            if (item.reagents is datum_reagents chemicals)
                await chemicals.expose_temperature(temperature);
            return result;
        }
        if (target is mob_living victim)
        {
            await victim.apply_status_effect(typeof(datum_status_effect_ice_block_talisman), 100);
            var delta = (1 - (blocked ?? 0)) * temperature;
            if (victim is mob_living_carbon carbon)
                delta = (1 - Dm.num(carbon.get_insulation_protection(carbon.bodytemperature + temperature))) * temperature + temperature;
            victim.adjust_bodytemperature(delta);
        }
        return result;
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/arcane_barrage.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/arcane_barrage.dm:1
public partial class obj_item_gun_magic_wand_arcane_barrage : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/arcane_barrage.dm:19
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_automatic_fire), 0.2f * SECONDS));
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/arcane_barrage.dm:23
    public override async DmTask<object> process_fire(atom target = null, mob_living user = null, float? message = null,
        object @params = null, string zone_override = null, float? bonus_spread = null)
    {
        var result = await base.process_fire(target, user, message, @params, zone_override, bonus_spread);
        if (Dm.truthy(result) && !Dm.truthy(charges))
            await user.dropItemToGround(this, TRUE);
        return result;
    }
}

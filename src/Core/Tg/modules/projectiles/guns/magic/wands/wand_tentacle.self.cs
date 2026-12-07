// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_tentacle.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:6
public partial class obj_item_gun_magic_wand_tentacles : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:16
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        var tile = get_turf(user);
        if (Dm.locate_type(typeof(obj_effect_wizard_tentacle), tile.contents) == null)
            Dm.@new(Dm.truthy(suicide) ? typeof(obj_effect_wizard_tentacle_suicide) : typeof(obj_effect_wizard_tentacle), tile, user);
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:23
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        return Dm.truthy(user.has_status_effect(typeof(datum_status_effect_incapacitating_immobilized_wizard_tentacle_suicide))) ? MANUAL_SUICIDE : SHAME;
    }
}

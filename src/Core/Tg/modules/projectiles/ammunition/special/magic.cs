// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/ammunition/special/magic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/ammunition/special/magic.dm:9
public partial class obj_item_ammo_casing_magic_change : obj_item_ammo_casing_magic
{
    // tg: code/modules/projectiles/ammunition/special/magic.dm:12
    public override async DmTask ready_proj(atom target = null, mob_living user = null, object quiet = null, string zone_override = null, atom fired_from = null)
    {
        if (loaded_projectile == null)
            return;
        if (fired_from is obj_item_gun_magic_staff_change staff && loaded_projectile is obj_projectile_magic_change bolt)
        {
            bolt.set_wabbajack_effect = staff.preset_wabbajack_type;
            bolt.set_wabbajack_changeflags = staff.preset_wabbajack_changeflag;
        }
        await base.ready_proj(target, user, quiet, zone_override, fired_from);
    }
}

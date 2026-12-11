// Translated from tgstation (snapshot 1d99bd7f): code/modules/awaymissions/mission_code/heretic/naval_cannon.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the heretic mission's naval cannon and its 40 mm shell, which explodes where it hits. The cannon and the casing
// are data (their var blocks are generated).

// tg: code/modules/awaymissions/mission_code/heretic/naval_cannon.dm:24
public partial class obj_projectile_bullet_mm40 : obj_projectile_bullet
{
    // tg: code/modules/awaymissions/mission_code/heretic/naval_cannon.dm:33
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        blocked ??= 0;
        await base.on_hit(target, blocked, pierce_hit);
        await explosion(target, devastation_range: -1, heavy_impact_range: 2, light_impact_range: 3, flame_range: 4, flash_range: 6, adminlog: FALSE);
        return BULLET_ACT_HIT;
    }
}

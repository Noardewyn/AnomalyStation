// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/granters/magic/fireball.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated (D111).

// tg: code/game/objects/items/granters/magic/fireball.dm:1
public partial class obj_item_book_granter_action_spell_fireball : obj_item_book_granter_action_spell
{
    // tg: code/game/objects/items/granters/magic/fireball.dm:16
    public override async DmTask recoil(mob_living user = null)
    {
        await base.recoil(user);
        await explosion(
            user,
            devastation_range: 1,
            light_impact_range: 2,
            flame_range: 2,
            flash_range: 3,
            adminlog: FALSE,
            explosion_cause: this);
        qdel(this);
    }
}

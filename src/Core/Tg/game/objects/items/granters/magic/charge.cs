// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/granters/magic/charge.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated (D111).

// tg: code/game/objects/items/granters/magic/charge.dm:1
public partial class obj_item_book_granter_action_spell_charge : obj_item_book_granter_action_spell
{
    // tg: code/game/objects/items/granters/magic/charge.dm:17
    public override async DmTask recoil(mob_living user = null)
    {
        await base.recoil(user);
        to_chat(user, span_warning(I18n.T("[] suddenly feels very warm!", this)));
        await empulse(this, 1, 1, emp_source: this);
    }
}

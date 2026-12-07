// Translated from tgstation (snapshot 1d99bd7f): code/modules/clothing/outfits/standard.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/clothing/outfits/standard.dm:290
[DmPath("/datum/outfit/wizard")]
public partial class datum_outfit_wizard : datum_outfit
{
    // tg: code/modules/clothing/outfits/standard.dm:306
    public override DmTask post_equip(mob_living_carbon_human user = null, float? visuals_only = null)
    {
        if (!Dm.truthy(visuals_only) && Dm.locate<obj_item_spellbook>(user.back) is { } new_spellbook)
            new_spellbook.owner = user.mind;
        return DmTask.CompletedTask;
    }
}

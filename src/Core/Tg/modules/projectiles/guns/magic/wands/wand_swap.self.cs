// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_swap.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_swap.dm:4
public partial class obj_item_gun_magic_wand_swap : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_swap.dm:14
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        to_chat(user, span_notice(I18n.T("You swap places with yourself! Amazing!")));
        Dm.@new<obj_effect_particle_effect_fluid_smoke>(get_turf(user)).lifetime = 5;
        charges--;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_swap.dm:21
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        user.visible_message(span_suicide(I18n.T("As the smoke clears, [] is lying completely alive on [].", user, get_turf(user))));
        return SHAME;
    }
}

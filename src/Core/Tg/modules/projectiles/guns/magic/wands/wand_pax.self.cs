// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_pax.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_pax.dm:4
public partial class obj_item_gun_magic_wand_pax : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_pax.dm:21
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        if (!Dm.truthy(suicide))
            user.visible_message(span_notice(I18n.T("[] tenderly kisses [] own wand.", user, user.p_their())));
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_pax.dm:14
    public override async DmTask<object> fire_gun(atom target = null, object user = null, object flag = null, object @params = null)
    {
        var result = await base.fire_gun(target, user, flag, @params);
        if (!Dm.truthy(result))
            return result;
        var shooter = (mob_living)user;
        await shooter.apply_status_effect(typeof(datum_status_effect_pacify_visible), 30 * SECONDS); // Don't miss!
        await shooter.adjust_brute_loss(-30);
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_pax.dm:25
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        user.visible_message(span_suicide(I18n.T("...but [] can't bring [] to hurt anyone!", user, user.p_themselves())));
        return SHAME;
    }
}

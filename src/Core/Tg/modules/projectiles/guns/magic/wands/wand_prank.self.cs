// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_prank.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_prank.dm:4
public partial class obj_item_gun_magic_wand_prank : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_prank.dm:14
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        await Dm.@new<obj_item_food_pie_cream_magical>(this).stun_and_blur(user);
        charges--;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_prank.dm:20
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        charges--;
        playsound(user, fire_sound, 50, TRUE);
        user.visible_message(I18n.T("[] covers [] with magical lube!", user, user.p_themselves()));
        var lube = Dm.@new<datum_reagents>(40);
        await lube.add_reagent(typeof(datum_reagent_lube), 40);
        lube.my_atom = get_turf(user);
        await lube.create_foam(typeof(datum_effect_system_fluid_spread_foam), 40);
        await user.slip(5 * SECONDS);
        await user.apply_status_effect(typeof(datum_status_effect_slippery_death));
        return MANUAL_SUICIDE;
    }
}

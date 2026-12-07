// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_prank.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_prank.dm:47
public partial class obj_item_food_pie_cream_magical : obj_item_food_pie_cream
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_prank.dm:49
    public override async DmTask stun_and_blur(mob_living victim = null, object can_splat_on = null)
    {
        await base.stun_and_blur(victim, can_splat_on);
        var lube = Dm.@new<datum_reagents>(40);
        await lube.add_reagent(typeof(datum_reagent_lube), 40);
        lube.my_atom = get_turf(victim);
        await lube.create_foam(typeof(datum_effect_system_fluid_spread_foam), 40);
        qdel(lube);
        playsound(victim, pick(Dm.resource("sound/items/sitcom_laugh/SitcomLaugh1.ogg"), Dm.resource("sound/items/sitcom_laugh/SitcomLaugh2.ogg"),
            Dm.resource("sound/items/sitcom_laugh/SitcomLaugh3.ogg")), 100, FALSE);
    }
}

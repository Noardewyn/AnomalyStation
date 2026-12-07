// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_plague.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_plague.dm:2
public partial class obj_item_gun_magic_wand_plague : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_plague.dm:12
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);

        var bolt = Dm.@new<obj_projectile_magic_plague>(user.drop_location());
        bolt.firer = user;
        await user.projectile_hit(bolt, BODY_ZONE_CHEST);
        qdel(bolt);
        charges--;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_plague.dm:20
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);

        Dm.@new<obj_effect_temp_visual_circle_wave_bioscrambler>(get_turf(this));
        var curse = Dm.@new<datum_disease_verminous_plague>();
        foreach (mob_living_carbon_human infectee in Dm.each<mob_living_carbon_human>(Dm.sub(hearers(2, user), user)))
            await infectee.ContactContractDisease(curse);

        return TOXLOSS;
    }
}

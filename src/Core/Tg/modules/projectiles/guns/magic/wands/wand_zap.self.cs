// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_zap.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_zap.dm:4
public partial class obj_item_gun_magic_wand_zap : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_zap.dm:14
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        do_sparks(1, TRUE, this);
        var bolt = Dm.@new<obj_projectile_magic_zap>(user.drop_location());
        bolt.firer = user;
        await user.projectile_hit(bolt, BODY_ZONE_CHEST);
        qdel(bolt);
        charges--;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_zap.dm:23
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        charges--;
        playsound(user, fire_sound, 50, TRUE);
        do_sparks(2, TRUE, user);
        await user.electrocute_act(0, this, siemens_coeff: 1, flags: Dm.bitor(Dm.bitor(SHOCK_IGNORE_IMMUNITY, SHOCK_DELAY_STUN), SHOCK_NOGLOVES));
        await tesla_zap(source: user, zap_range: 5, power: 2.5e4f, cutoff: 1e3f);
        return FIRELOSS;
    }
}

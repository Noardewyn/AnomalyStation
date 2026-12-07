// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_babel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_babel.dm:4
public partial class obj_item_gun_magic_wand_babel : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_babel.dm:14
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        charges--;
        if (!HAS_TRAIT(user, TRAIT_TOWER_OF_BABEL))
            await curse_of_babel(user as mob_living_carbon);
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_babel.dm:21
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        await user.say(I18n.T("Someone please kill me!"), forced: "failed babel wand suicide");
        return SHAME;
    }
}

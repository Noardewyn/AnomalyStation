// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_levitate.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_levitate.dm:4
public partial class obj_item_gun_magic_wand_levitate : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_levitate.dm:14
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        await user.apply_status_effect(typeof(datum_status_effect_levitate));
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_levitate.dm:18
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        if (!iscarbon(user))
        {
            await base.do_suicide(user);
            return SHAME;
        }

        charges--;
        playsound(user, fire_sound, 50, TRUE);
        user.visible_message(span_suicide(I18n.T("[] inverts gravity inside of [] body!", user, user.p_their())));
        var organ_haver = (mob_living_carbon)user;
        foreach (obj_item_organ organ in Dm.each<obj_item_organ>(organ_haver.organs))
        {
            await organ.Remove(organ_haver);
            await organ.forceMove(user.drop_location() as atom);
            await organ.AddElement(typeof(datum_element_forced_gravity), -1);
        }

        var chest = user.get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart;
        await chest.dismember();

        return MANUAL_SUICIDE; // I think every carbon dies if you remove all the organs from its body
    }
}

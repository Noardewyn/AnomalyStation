// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_freeze.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_freeze.dm:4
public partial class obj_item_gun_magic_wand_freeze : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_freeze.dm:14
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        to_chat(user, span_warning(I18n.T("You freeze yourself in a block of ice!")));
        var bolt = Dm.@new<obj_projectile_magic_freeze>(user.drop_location());
        bolt.firer = user;
        await user.projectile_hit(bolt, BODY_ZONE_CHEST);
        qdel(bolt);
        charges--;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_freeze.dm:23
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        charges--;
        playsound(user, fire_sound, 50, TRUE);
        var snover = Dm.@new<obj_structure_statue_snow_snowman>(user.drop_location());
        snover.name = Dm.str(user.real_name);
        var brain = user.get_organ_slot(ORGAN_SLOT_BRAIN) as obj_item_organ;
        if (brain != null)
        {
            await brain.Remove((mob_living_carbon)user);
            await brain.forceMove(snover);
        }
        await user.unequip_everything();
        user.ghostize();
        qdel(user);
        return MANUAL_SUICIDE;
    }
}

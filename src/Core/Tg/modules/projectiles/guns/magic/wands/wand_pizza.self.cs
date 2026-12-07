// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_pizza.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_pizza.dm:4
public partial class obj_item_gun_magic_wand_pizza : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_pizza.dm:14
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        to_chat(user, span_notice(I18n.T("You can't bring yourself to commit to a permanent transformation into pizza right now.")));
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_pizza.dm:18
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        charges--;
        playsound(user, fire_sound, 50, TRUE);
        var user_loc = get_turf(user);
        await user.unequip_everything();

        Dm.@new<obj_effect_particle_effect_fluid_smoke>(user_loc);

        var slice_types = subtypesof(typeof(obj_item_food_pizzaslice));
        var special_slice = (Type)pick(slice_types);
        var pizza = Dm.@new(special_slice, user_loc) as obj_item;

        pizza.name = I18n.T("[] slice", user.real_name);
        user.ghostize();
        qdel(user);

        return MANUAL_SUICIDE;
    }
}

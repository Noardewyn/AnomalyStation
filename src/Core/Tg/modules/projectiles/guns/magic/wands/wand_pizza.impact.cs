// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_pizza.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_pizza.dm:40
public partial class obj_projectile_magic_pizza : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_pizza.dm:45
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        var tile = get_turf(target);
        var converter = Dm.@new<datum_dimension_theme_pizza>();
        if (Dm.truthy(converter.can_convert(tile)))
            await converter.apply_theme(tile);
        if (target is not mob_living eater)
            return result;
        var slice = (obj_item)Dm.@new((Type)pick(subtypesof(typeof(obj_item_food_pizzaslice))));
        if (eater.held_items.len == 0)
            await slice.forceMove(eater.drop_location() as atom);
        else if (eater is not mob_living_carbon carbon)
        {
            if (Dm.truthy(await eater.put_in_hands(slice)) && eater.get_active_held_item() != slice)
                eater.swap_hand();
        }
        else if (!Dm.truthy(await eater.put_in_active_hand(slice)))
        {
            if (eater.get_active_held_item() is obj_item_food_pizzaslice)
                await slice.forceMove(eater.drop_location() as atom);
            else if (carbon.get_active_hand() is obj_item_bodypart arm && Dm.truthy(await arm.dismember()))
                await slice.forceMove(eater.drop_location() as atom);
            else
            {
                var left = IS_LEFT_INDEX(eater.active_hand_index);
                await carbon.make_item_prosthetic(slice, left ? BODY_ZONE_L_ARM : BODY_ZONE_R_ARM);
                carbon.visible_message(span_warning(I18n.T("[]'s [] is transformed into \\a []!", carbon, left ? I18n.T("left arm") : I18n.T("right arm"), slice)));
            }
        }
        eater.set_combat_mode(FALSE);
        await slice.attack__proc(eater, eater);
        return result;
    }
}

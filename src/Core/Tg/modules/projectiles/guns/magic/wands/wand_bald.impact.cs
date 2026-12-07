// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_bald.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_bald.dm:41
public partial class obj_projectile_magic_bald : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_bald.dm:50
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        if (target is not mob_living living)
            return await base.on_hit(target, blocked, pierce_hit);
        var dome = living.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart_head;
        if (living is mob_living_carbon && dome == null)
            return BULLET_ACT_FORCE_PIERCE;
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (Dm.eq(result, BULLET_ACT_BLOCK) || target is not mob_living_carbon_human human || blocked >= 100)
            return result;
        var hat = human.head;
        if (hat != null)
        {
            hat = Dm.locate_type(typeof(obj_item_clothing_head_wig), hat.contents) as obj_item ?? hat;
            if (hat is obj_item_clothing_head_wig)
            {
                await hat.forceMove(human.drop_location() as atom);
                await hat.deconstruct(FALSE);
                if (QDELETED(hat))
                {
                    visible_message(span_warning(I18n.T("[]'s \\the [] is shredded by []!", human, hat, this)));
                    log_combat(firer, human, "magically destroyed wig", this);
                }
                return result;
            }
            if (Dm.truthy(Dm.bitand(hat.flags_inv, HIDEHAIR)))
            {
                if (hat is not obj_item_clothing clothing || !Dm.truthy(Dm.bitand(clothing.clothing_flags, SNUG_FIT)))
                {
                    visible_message(span_warning(I18n.T("[] is knocked off []'s head!", hat, human)));
                    await human.dropItemToGround(hat);
                }
                return result;
            }
        }
        if (human.get_organ_slot(ORGAN_SLOT_EXTERNAL_POD_HAIR) is obj_item_organ hair)
        {
            await hair.Remove(human, special: FALSE);
            qdel(hair);
        }
        else if (Dm.truthy(Dm.bitand(dome?.head_flags, HEAD_HAIR)) && !Dm.eq(human.hairstyle, "Bald"))
            human.set_hairstyle("Bald");
        else
        {
            await human.apply_status_effect(typeof(datum_status_effect_bald_flare));
            return result;
        }
        await human.Knockdown(10);
        visible_message(span_warning(I18n.T("[]'s hair is instantly shaved away by []!", human, this)));
        log_combat(firer, human, "magically shaved bald", this);
        return result;
    }
}

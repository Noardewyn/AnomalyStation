// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_animate.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_animate.dm:3
public partial class obj_item_gun_magic_wand_animate : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_animate.dm:13
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        to_chat(user, span_warning(I18n.T("You animate one of your own possessions!")));
        charges--;
        var items = user.get_equipped_items() as DmList;
        if (items == null || items.len == 0)
            to_chat(user, span_notice(I18n.T("...but you don't have any.")));
        else
        {
            var item = (obj_item)pick(items);
            await user.dropItemToGround(item);
            await item.animate_atom_living(user);
        }
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_animate.dm:52
    public override async DmTask<object> animate_atom_living(mob_living owner = null)
    {
        await DmTask.CompletedTask;
        var living_wand = Dm.@new<mob_living_basic_mimic_copy_ranged>(drop_location(), this, owner, FALSE, TRUE); // It's already got eyes
        QDEL_NULL(ref living_wand.ai_controller);
        living_wand.ai_controller = Dm.@new<datum_ai_controller_basic_controller_mimic_copy_gun_animator>(living_wand);
        return living_wand;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_animate.dm:26
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        charges--;
        if (!iscarbon(user))
        {
            user.visible_message(span_suicide(I18n.T("... but [] is already animate!", user)));
            return SHAME;
        }
        var suicider = (mob_living_carbon)user;
        var animate_part = (suicider.get_organ_slot(ORGAN_SLOT_BRAIN) ?? suicider.get_bodypart(BODY_ZONE_HEAD)) as obj_item;
        if (animate_part == null)
            return SHAME;

        var destination = user.drop_location() as atom;

        if (isorgan(animate_part))
        {
            var brain = (obj_item_organ)animate_part;
            await brain.Remove(suicider, special: FALSE);
        }
        else
        {
            var head = (obj_item_bodypart)animate_part;
            await head.dismember(BRUTE);
        }

        await animate_part.forceMove(destination);
        await animate_part.animate_atom_living();
        if (user.stat != DEAD)
            return SHAME;
        user.set_suicide(TRUE);
        return MANUAL_SUICIDE;
    }
}

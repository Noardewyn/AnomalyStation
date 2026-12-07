// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/lichdom.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/self/lichdom.dm:1
public partial class datum_action_cooldown_spell_lichdom : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/self/lichdom.dm:18
    public override async DmTask<object> can_cast_spell(float? feedback = null)
    {
        feedback ??= TRUE;
        if (!Dm.truthy(await base.can_cast_spell(feedback)))
            return FALSE;
        if (!Dm.truthy(await is_valid_target(owner)))
        {
            if (Dm.truthy(feedback))
                to_chat(owner, span_warning(I18n.T("You don't have a soul to bind!")));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/spells/spell_types/self/lichdom.dm:31
    public override DmTask<object> is_valid_target(atom cast_on = null) =>
        DmTask<object>.FromResult(isliving(cast_on) && !HAS_TRAIT(owner, TRAIT_NO_SOUL) ? TRUE : FALSE);

    // tg: code/modules/spells/spell_types/self/lichdom.dm:34
    public override async DmTask<object> cast(atom cast_on = null)
    {
        var caster = (mob_living)cast_on;
        if (caster.get_active_held_item() is not obj_item marked_item || Dm.truthy(Dm.bitand(marked_item.item_flags, ABSTRACT)))
            return null;
        if (HAS_TRAIT(marked_item, TRAIT_NODROP))
        {
            to_chat(caster, span_warning(I18n.T("[] is stuck to your hand - it wouldn't be a wise idea to place your soul into it.", marked_item)));
            return null;
        }
        if (Dm.truthy(Dm.bitand(marked_item.SEND_SIGNAL(COMSIG_ITEM_IMBUE_SOUL, Dm.list(marked_item, this, caster)), COMPONENT_BLOCK_IMBUE)))
        {
            to_chat(caster, span_warning(I18n.T("[] is not suitable for emplacement of your fragile soul.", marked_item)));
            return null;
        }

        var result = await base.cast(cast_on);
        playsound(caster, Dm.resource("sound/effects/pope_entry.ogg"), 100);
        to_chat(caster, span_green(I18n.T("You begin to focus your very being into []...", marked_item)));
        if (!Dm.truthy(await do_after(caster, 5 * SECONDS, target: marked_item, timed_action_flags: IGNORE_HELD_ITEM)))
        {
            to_chat(caster, span_warning(I18n.T("Your soul snaps back to your body as you stop ensouling []!", marked_item)));
            return result;
        }

        await marked_item.AddComponent(typeof(datum_component_phylactery), caster.mind);
        caster.set_species(typeof(datum_species_skeleton));
        to_chat(caster, span_userdanger(I18n.T("With a hideous feeling of emptiness you watch in horrified fascination as skin sloughs off bone! Blood boils, nerves disintegrate, eyes boil in their sockets! As your organs crumble to dust in your fleshless chest you come to terms with your choice. You're a lich!")));
        if (caster is mob_living_carbon carbon && carbon.get_organ_slot(ORGAN_SLOT_BRAIN) is obj_item_organ_brain lich_brain)
        {
            lich_brain.organ_flags = Dm.bitand(lich_brain.organ_flags, ~ORGAN_VITAL);
            lich_brain.decoy_override = TRUE;
        }
        if (caster is mob_living_carbon_human human)
        {
            await human.dropItemToGround(human.w_uniform);
            await human.dropItemToGround(human.wear_suit);
            await human.dropItemToGround(human.head);
            await human.equip_to_slot_or_del(Dm.@new<obj_item_clothing_suit_wizrobe_black>(human), ITEM_SLOT_OCLOTHING);
            await human.equip_to_slot_or_del(Dm.@new<obj_item_clothing_head_wizard_black>(human), ITEM_SLOT_HEAD);
            await human.equip_to_slot_or_del(Dm.@new<obj_item_clothing_under_color_black>(human), ITEM_SLOT_ICLOTHING);
        }
        ADD_TRAIT(caster, TRAIT_NO_SOUL, LICH_TRAIT);
        qdel(this);
        return result;
    }
}

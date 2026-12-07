// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/touch/duffelbag_curse.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/touch/duffelbag_curse.dm:1
public partial class datum_action_cooldown_spell_touch_duffelbag : datum_action_cooldown_spell_touch
{
    // tg: code/modules/spells/spell_types/touch/duffelbag_curse.dm:18
    private static ref object[] elaborate_backstory => ref TgState.Current.datum_action_cooldown_spell_touch_duffelbag__elaborate_backstory;

    // tg: code/modules/spells/spell_types/touch/duffelbag_curse.dm:28
    public override async DmTask<object> is_valid_target(atom cast_on = null)
    {
        return iscarbon(cast_on) ? TRUE : FALSE;
    }

    // tg: code/modules/spells/spell_types/touch/duffelbag_curse.dm:31
    public override async DmTask on_antimagic_triggered(obj_item_melee_touch_attack hand = null, atom victim = null, mob_living_carbon caster = null)
    {
        to_chat(caster, span_warning(I18n.T("The spell can't seem to affect []!", victim)));
        to_chat(victim, span_warning(I18n.T("You really don't feel like talking about your [] with complete strangers today.",
            I18n.T(Dm.str(pick(Dm.list(elaborate_backstory)))))));
    }

    // tg: code/modules/spells/spell_types/touch/duffelbag_curse.dm:35
    public override async DmTask<object> cast_on_hand_hit(obj_item_melee_touch_attack hand = null, atom victim = null, mob_living_carbon caster = null)
    {
        var carbon = (mob_living_carbon)victim;
        await carbon.flash_act();
        await carbon.Immobilize(5 * SECONDS);
        await carbon.apply_damage(80, STAMINA);
        await carbon.Knockdown(5 * SECONDS);

        if (carbon.get_item_by_slot(ITEM_SLOT_BACK) is obj_item_storage_backpack_duffelbag_cursed)
        {
            to_chat(caster, span_warning(I18n.T("The burden of []'s duffel bag becomes too much, shoving them to the floor!", carbon)));
            to_chat(carbon, span_warning(I18n.T("The weight of this bag becomes overburdening!")));
            return TRUE;
        }

        var conjured_duffel = await Dm.new_async<obj_item_storage_backpack_duffelbag_cursed>(get_turf(carbon));
        carbon.visible_message(
            span_danger(I18n.T("A growling duffel bag appears on []!", carbon)),
            span_danger(I18n.T("You feel something attaching itself to you, and a strong desire to discuss your [] at length!",
                I18n.T(Dm.str(pick(Dm.list(elaborate_backstory)))))));
        await conjured_duffel.pickup(carbon);
        await conjured_duffel.forceMove(carbon);

        if (Dm.truthy(await carbon.dropItemToGround(carbon.get_item_by_slot(ITEM_SLOT_BACK) as obj_item)))
        {
            await carbon.equip_to_slot_if_possible(conjured_duffel, ITEM_SLOT_BACK, TRUE, TRUE);
            return TRUE;
        }

        if (Dm.truthy(await carbon.put_in_hands(conjured_duffel)))
            return TRUE;

        await carbon.dropItemToGround(carbon.get_inactive_held_item() as obj_item);
        if (Dm.truthy(await carbon.put_in_hands(conjured_duffel)))
            return TRUE;

        await carbon.dropItemToGround(carbon.get_active_held_item() as obj_item);
        await carbon.put_in_hands(conjured_duffel);
        return TRUE;
    }
}

public sealed partial class TgState
{
    // tg: code/modules/spells/spell_types/touch/duffelbag_curse.dm:18
    internal object[] datum_action_cooldown_spell_touch_duffelbag__elaborate_backstory =
    [
        "spacewar origin story",
        "military background",
        "corporate connections",
        "life in the colonies",
        "anti-government activities",
        "upbringing on the space farm",
        "fond memories with your buddy Keith",
    ];
}

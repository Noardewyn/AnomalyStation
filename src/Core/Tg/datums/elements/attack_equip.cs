// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/attack_equip.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/**
 * Attached to an item, when the item is used to attack a human, and the attacker isn't in combat mode, attempts to equip the item to the target after the normal delay.
 *
 * Uses the compare_zone_to_item_slot() proc to see if the attacker is targeting a valid slot.
 */
// tg: code/datums/elements/attack_equip.dm:6
public partial class datum_element_attack_equip : datum_element
{
    // tg: code/datums/elements/attack_equip.dm:8
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);
        if (!isitem(target))
            return ELEMENT_INCOMPATIBLE;
        RegisterSignal(target, COMSIG_ITEM_ATTACK, nameof(on_item_attack));
        return dot;
    }

    // tg: code/datums/elements/attack_equip.dm:14
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);

        UnregisterSignal(source, COMSIG_ITEM_ATTACK);
        return dot;
    }

    // tg: code/datums/elements/attack_equip.dm:19
    [SignalHandler]
    public virtual object on_item_attack(obj_item attire = null, mob_living target = null, mob_living user = null)
    {
        if (Dm.truthy(user.combat_mode) || !ishuman(target) || target == user)
            return null;

        mob_living_carbon_human sharp_dresser = target as mob_living_carbon_human;
        object targeted_zone = user.zone_selected;

        if (!Dm.truthy(attire.compare_zone_to_item_slot(targeted_zone)))
            return null;

        if (Dm.truthy(Waiting.NoSleep(attire.mob_can_equip(target, attire.slot_flags, disable_warning: TRUE, bypass_equip_delay_self: TRUE))))
        {
            Waiting.Detach(equip(attire, sharp_dresser, user)); // INVOKE_ASYNC
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }
        return null;
    }

    // tg: code/datums/elements/attack_equip.dm:35
    public virtual async DmTask equip(obj_item attire = null, mob_living_carbon_human sharp_dresser = null, mob_living user = null)
    {
        if (HAS_TRAIT(attire, TRAIT_NODROP))
        {
            to_chat(user, span_warning(I18n.T("You can't put [] on [], it's stuck to your hand!", attire, sharp_dresser)));
            return;
        }
        object equip_time = attire.equip_delay_other;

        attire.item_start_equip(sharp_dresser, attire, user);

        if (!Dm.truthy(await do_after(user, equip_time, sharp_dresser)))
            return;

        if (!Dm.truthy(await user.Adjacent(sharp_dresser))) // Due to teleporting shenanigans
        {
            await user.put_in_hands(attire);
            return;
        }

        await user.temporarilyRemoveItemFromInventory(attire);
        //we've spent time based on the item's equip_delay_other already, so we don't need to wait more on a self-equip timer
        await sharp_dresser.equip_to_slot_if_possible(attire, attire.slot_flags, bypass_equip_delay_self: TRUE);

        finish_equip_mob(attire, sharp_dresser, user);
    }
}

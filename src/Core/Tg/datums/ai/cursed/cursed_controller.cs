// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/cursed/cursed_controller.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the cursed item's AI controller (its tree is tg's cursed.bt.json). The var block is generated (D111).

/**
 * # cursed item ai!
 *
 * Haunted AI tries to not be interacted with, and will attack people who do.
 * Cursed AI instead tries to be interacted with, and will attempt to equip itself onto people.
 * Added by /datum/element/cursed, and as such will try to remove this element and go dormant when it finds a victim to curse
 */
// tg: code/datums/ai/cursed/cursed_controller.dm:8
public partial class datum_ai_controller_cursed : datum_ai_controller
{
    // tg: code/datums/ai/cursed/cursed_controller.dm:17
    public override async DmTask<object> TryPossessPawn(atom new_pawn = null)
    {
        if (!isitem(new_pawn))
            return AI_CONTROLLER_INCOMPATIBLE;
        RegisterSignal(new_pawn, COMSIG_MOVABLE_IMPACT, nameof(on_throw_hit));
        RegisterSignal(new_pawn, COMSIG_ITEM_EQUIPPED, nameof(on_equip));
        return await base.TryPossessPawn(new_pawn); //Run parent at end
    }

    // tg: code/datums/ai/cursed/cursed_controller.dm:24
    public override async DmTask UnpossessPawn(object destroy = null)
    {
        UnregisterSignal(pawn, Dm.list(COMSIG_MOVABLE_IMPACT, COMSIG_ITEM_EQUIPPED));
        await base.UnpossessPawn(destroy); //Run parent at end
    }

    ///signal called by the pawn hitting something after a throw
    // tg: code/datums/ai/cursed/cursed_controller.dm:29
    [SignalHandler]
    public virtual void on_throw_hit(datum source = null, atom hit_atom = null, datum_thrownthing throwing_datum = null, object caught = null)
    {
        if (Dm.truthy(caught) || !iscarbon(hit_atom))
            return;
        //equipcode has sleeps all over it.
        Waiting.Detach(try_equipping_to_target_slot((mob_living_carbon)hit_atom)); // INVOKE_ASYNC
    }

    ///signal called by picking up the pawn, will try to equip to where it should actually be and start the curse
    // tg: code/datums/ai/cursed/cursed_controller.dm:37
    [SignalHandler]
    public virtual void on_equip(datum source = null, mob equipper = null, object slot = null)
    {
        Waiting.Detach(try_equipping_to_target_slot(equipper as mob_living_carbon, slot)); // INVOKE_ASYNC
    }

    /**
     * curse of hunger component; for very hungry items.
     *
     * called when someone grabs the cursed item or the cursed item impacts with a mob it's throwing itself at
     * arguments:
     * * curse_victim: whomever we're attaching this to
     * * slot_already_in: the slot the item is already in before this was called, possibly null but at least in hands if picked up
     */
    // tg: code/datums/ai/cursed/cursed_controller.dm:50
    public virtual async DmTask try_equipping_to_target_slot(mob_living_carbon curse_victim, object slot_already_in = null)
    {
        obj_item item_pawn = (obj_item)pawn;
        object attempted_slot = blackboard[BB_TARGET_SLOT];
        if (Dm.truthy(slot_already_in) && Dm.truthy(Dm.bitand(attempted_slot, slot_already_in))) //thanks for making it easy
        {
            what_a_horrible_night_to_have_a_curse();
            return;
        }
        if (Dm.truthy(Dm.bitand(attempted_slot, ITEM_SLOT_HANDS))) //hands needs some different checks
        {
            await curse_victim.drop_all_held_items();
            if (Dm.truthy(await curse_victim.put_in_hands(item_pawn, del_on_fail: FALSE)))
            {
                to_chat(curse_victim, span_danger(I18n.T("[] leaps into your hands!", item_pawn)));
                what_a_horrible_night_to_have_a_curse();
            }
            return;
        }
        obj_item blocking = curse_victim.get_item_by_slot(attempted_slot) as obj_item;
        if (!Dm.truthy(await curse_victim.dropItemToGround(blocking, silent: TRUE)))
            return; //cannot equip to this person so whatever just keep whacking them until they die or fugg off
        await curse_victim.equip_to_slot_if_possible(item_pawn, attempted_slot, qdel_on_fail: FALSE, disable_warning: FALSE);
        to_chat(curse_victim, span_danger(I18n.T("[] equips []self onto you!", item_pawn, item_pawn.p_them())));
        what_a_horrible_night_to_have_a_curse();
    }

    ///proc called when the cursed object successfully attaches itself to someone, removing the cursed element and by extension the ai itself
    // tg: code/datums/ai/cursed/cursed_controller.dm:71
    public virtual void what_a_horrible_night_to_have_a_curse()
    {
        obj_item item_pawn = (obj_item)pawn;
        item_pawn.RemoveElement(typeof(datum_element_cursed));
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/bald.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/neutral_quirks/bald.dm:1
public partial class datum_quirk_item_quirk_bald : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/neutral_quirks/bald.dm:15
    public override DmTask add(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        old_hair = human_holder.hairstyle;
        human_holder.set_hairstyle("Bald", update: TRUE);
        RegisterSignal(human_holder, COMSIG_MOB_EQUIPPED_ITEM, nameof(equip_hat));
        RegisterSignal(human_holder, COMSIG_MOB_UNEQUIPPED_ITEM, nameof(unequip_hat));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/neutral_quirks/bald.dm:22
    public override async DmTask add_unique(client client_source = null)
    {
        var baldie_wig = Dm.@new<obj_item_clothing_head_wig_natural>(get_turf(quirk_holder));
        if (Dm.eq(old_hair, "Bald"))
            baldie_wig.hairstyle = Dm.str(pick(Dm.sub(SSaccessories.hairstyles_list, "Bald")));
        else
            baldie_wig.hairstyle = Dm.str(old_hair);

        baldie_wig.update_appearance();

        await give_item_to_holder(baldie_wig, Dm.list(LOCATION_HEAD, LOCATION_BACKPACK, LOCATION_HANDS), notify_player: FALSE);
    }

    // tg: code/datums/quirks/neutral_quirks/bald.dm:33
    public override async DmTask give_item_to_holder(object quirk_item = null, DmList valid_slots = null, object flavour_text = null, string default_location = null, float? notify_player = null)
    {
        default_location ??= I18n.T("at your feet");
        notify_player ??= TRUE;
        bool any_head = false;
        // tg indexes the plain list of LOCATION_ strings by each of its own entries, which reads null, so this never finds the
        // head and the wig is always given the usual way (kept as tg has it)
        foreach (object place_loc in Dm.each(valid_slots))
        {
            if (Dm.truthy(Dm.bitand(valid_slots[place_loc], ITEM_SLOT_HEAD)))
            {
                any_head = true;
                break;
            }
        }

        // guess we don't care
        if (!any_head)
        {
            await base.give_item_to_holder(quirk_item, valid_slots, flavour_text, default_location, notify_player);
            return;
        }

        if (ispath(quirk_item, typeof(obj_item)))
            quirk_item = Dm.@new((Type)quirk_item, get_turf(quirk_holder));

        // check if their job / loadout has a hat
        var existing = quirk_holder.get_item_by_slot(ITEM_SLOT_HEAD) as obj_item_clothing;
        // no hat -> try equipping like normal (via parent)
        if (existing == null || Dm.truthy(Dm.bitand(existing.clothing_flags, STACKABLE_HELMET_EXEMPT)))
        {
            await base.give_item_to_holder(quirk_item, valid_slots, flavour_text, default_location, notify_player);
            return;
        }
        // try removing the existing hat. if fail -> try equipping like normal
        if (!Dm.truthy(await quirk_holder.temporarilyRemoveItemFromInventory(existing)))
        {
            await base.give_item_to_holder(quirk_item, valid_slots, flavour_text, default_location, notify_player);
            return;
        }
        // try to place the wig. if fail -> try equipping like normal
        if (!Dm.truthy(await quirk_holder.equip_to_slot_if_possible((obj_item)quirk_item, ITEM_SLOT_HEAD, qdel_on_fail: FALSE, indirect_action: TRUE)))
        {
            await base.give_item_to_holder(quirk_item, valid_slots, flavour_text, default_location, notify_player);
            return;
        }

        // now that the wig is properly equipped, try attaching the old job / loadout hat via the component
        var comp = ((datum)quirk_item).GetComponent(typeof(datum_component_hat_stabilizer)) as datum_component_hat_stabilizer;
        // nvm i guess someone removed that feature (futureproofed comment)
        if (comp == null)
        {
            await base.give_item_to_holder(quirk_item, valid_slots, flavour_text, default_location, notify_player);
            return;
        }

        await comp.attach_hat(existing);
    }

    // tg: code/datums/quirks/neutral_quirks/bald.dm:67
    public override async DmTask remove(params object[] __extra)
    {
        await base.remove(__extra);
        var human_holder = quirk_holder as mob_living_carbon_human;
        if (Dm.eq(human_holder.hairstyle, "Bald") && !Dm.eq(old_hair, "Bald"))
            human_holder.set_hairstyle(old_hair, update: TRUE);
        UnregisterSignal(human_holder, Dm.list(COMSIG_MOB_EQUIPPED_ITEM, COMSIG_MOB_UNEQUIPPED_ITEM));
        human_holder.clear_mood_event("bad_hair_day");
    }

    ///Checks if the headgear equipped is a wig and sets the mood event accordingly
    // tg: code/datums/quirks/neutral_quirks/bald.dm:76
    [SignalHandler]
    public virtual void equip_hat(mob user = null, obj_item possible_hat = null, object slot = null)
    {
        if (!Dm.truthy(Dm.bitand(slot, ITEM_SLOT_HEAD)))
            return;

        if (istype(possible_hat, typeof(obj_item_clothing_head_wig)))
            Waiting.NoSleep(quirk_holder.add_mood_event("bad_hair_day", typeof(datum_mood_event_confident_mane))); //Our head is covered, but also by a wig so we're happy.
        else
            quirk_holder.clear_mood_event("bad_hair_day"); //Our head is covered
    }

    ///Applies a bad moodlet for having an uncovered head
    // tg: code/datums/quirks/neutral_quirks/bald.dm:88
    [SignalHandler]
    public virtual void unequip_hat(mob user = null, obj_item possible_hat = null, object old_slot = null, object force = null, object newloc = null, object no_move = null, object invdrop = null, object silent = null)
    {
        if (Dm.truthy(Dm.bitand(old_slot, ITEM_SLOT_HEAD)))
            Waiting.NoSleep(quirk_holder.add_mood_event("bad_hair_day", typeof(datum_mood_event_bald)));
    }
}

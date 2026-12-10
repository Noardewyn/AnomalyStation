// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/bad_back.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The class is hand-written: the generated var block types backpack as a type path.

// tg: code/datums/quirks/negative_quirks/bad_back.dm:1
public partial class datum_quirk_badback : datum_quirk
{
    public datum_weakref backpack; // tg: code/datums/quirks/negative_quirks/bad_back.dm:12

    // tg: code/datums/quirks/negative_quirks/bad_back.dm:2
    public datum_quirk_badback()
    {
        name = "Bad Back";
        desc = "Thanks to your poor posture, backpacks and other bags never sit right on your back. More evenly weighted objects are fine, though.";
        icon = "fa-hiking";
        value = -8;
        gain_text = "<span class='danger'>Your back REALLY hurts!</span>";
        lose_text = "<span class='notice'>Your back feels better.</span>";
        medical_record_text = "Patient scans indicate severe and chronic back pain.";
        hardcore_value = 4;
    }

    // tg: code/datums/quirks/negative_quirks/bad_back.dm:11
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        mail_goodies = Dm.list(typeof(obj_item_cane)); // tg: code/datums/quirks/negative_quirks/bad_back.dm:11
    }

    // tg: code/datums/quirks/negative_quirks/bad_back.dm:14
    public override async DmTask add(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        var equipped_backpack = human_holder.back as obj_item_storage_backpack;
        if (equipped_backpack != null)
        {
            await quirk_holder.add_mood_event("back_pain", typeof(datum_mood_event_back_pain));
            RegisterSignal(human_holder.back, COMSIG_ITEM_POST_UNEQUIP, nameof(on_unequipped_backpack));
        }
        else
            RegisterSignal(quirk_holder, COMSIG_MOB_EQUIPPED_ITEM, nameof(on_equipped_item));
    }

    // tg: code/datums/quirks/negative_quirks/bad_back.dm:23
    public override DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, COMSIG_MOB_EQUIPPED_ITEM);

        // tg bug kept: add() never sets the weakref for a backpack worn at the start, so its pain stays after the quirk goes
        var equipped_backpack = backpack?.resolve() as obj_item_storage;
        if (equipped_backpack != null)
        {
            UnregisterSignal(equipped_backpack, COMSIG_ITEM_POST_UNEQUIP);
            quirk_holder.clear_mood_event("back_pain");
        }
        return DmTask.CompletedTask;
    }

    /// Signal handler for when the quirk_holder equips an item. If it's a backpack, adds the back_pain mood event.
    // tg: code/datums/quirks/negative_quirks/bad_back.dm:32
    [SignalHandler]
    public virtual void on_equipped_item(mob_living source = null, obj_item equipped_item = null, object slot = null)
    {
        if (!Dm.truthy(Dm.bitand(slot, ITEM_SLOT_BACK)) || equipped_item is not obj_item_storage_backpack)
            return;

        Waiting.NoSleep(quirk_holder.add_mood_event("back_pain", typeof(datum_mood_event_back_pain)));
        RegisterSignal(equipped_item, COMSIG_ITEM_POST_UNEQUIP, nameof(on_unequipped_backpack));
        UnregisterSignal(quirk_holder, COMSIG_MOB_EQUIPPED_ITEM);
        backpack = WEAKREF(equipped_item) as datum_weakref;
    }

    /// Signal handler for when the quirk_holder unequips an equipped backpack. Removes the back_pain mood event.
    // tg: code/datums/quirks/negative_quirks/bad_back.dm:44
    [SignalHandler]
    public virtual void on_unequipped_backpack(obj_item source = null, object force = null, atom newloc = null, object no_move = null, object invdrop = null, object silent = null)
    {
        UnregisterSignal(source, COMSIG_ITEM_POST_UNEQUIP);
        quirk_holder.clear_mood_event("back_pain");
        backpack = null;
        RegisterSignal(quirk_holder, COMSIG_MOB_EQUIPPED_ITEM, nameof(on_equipped_item));
    }
}

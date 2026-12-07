// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/connect_inventory.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the hook the shuttle blueprints put on the items in their holder's hands. The var block is generated.

/// Behaves similar to connect_loc_behalf, but hooks into signals on items in the user's inventory
// tg: code/datums/components/connect_inventory.dm:2
public partial class datum_component_connect_inventory : datum_component
{
    // tg: code/datums/components/connect_inventory.dm:11
    [DmParams("tracked", "connections", "allowed_slots")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object tracked = Dm.arg(__extra, 0);
        DmList connections = Dm.arg<DmList>(__extra, 1);
        object allowed_slots = Dm.arg(__extra, 2) ?? ALL;
        object dot = await base.Initialize(Dm.forward(__extra, tracked, connections, allowed_slots));
        if (!(tracked is mob_living))
            return COMPONENT_INCOMPATIBLE;
        this.connections = connections;
        this.tracked = (mob_living)tracked;
        this.allowed_slots = allowed_slots;
        return dot;
    }

    // tg: code/datums/components/connect_inventory.dm:18
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(tracked, COMSIG_MOB_EQUIPPED_ITEM, nameof(on_equipped_item));
        RegisterSignal(tracked, COMSIG_QDELETING, nameof(handle_tracked_qdel));
        update_signals();
    }

    // tg: code/datums/components/connect_inventory.dm:23
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        unregister_signals();
        UnregisterSignal(tracked, Dm.list(COMSIG_MOB_EQUIPPED_ITEM, COMSIG_QDELETING));
    }

    // tg: code/datums/components/connect_inventory.dm:28
    [SignalHandler]
    public virtual void handle_tracked_qdel()
    {
        qdel(this);
    }

    // tg: code/datums/components/connect_inventory.dm:32
    public virtual void update_signals()
    {
        unregister_signals();

        foreach (obj_item item in Dm.each<obj_item>(tracked.get_equipped_items(INCLUDE_POCKETS | INCLUDE_HELD | INCLUDE_PROSTHETICS | INCLUDE_ABSTRACT)))
        {
            if (!Dm.truthy(Dm.bitand(allowed_slots, tracked.get_slot_by_item(item))))
                continue;
            RegisterSignal(item, COMSIG_ITEM_DROPPED, nameof(on_unequipped_item));
            foreach (object signal in Dm.each(connections))
                parent.RegisterSignal(item, signal, connections[signal]);
        }
    }

    // tg: code/datums/components/connect_inventory.dm:41
    public virtual void unregister_signals()
    {
        foreach (obj_item item in Dm.each<obj_item>(tracked.get_equipped_items(INCLUDE_POCKETS | INCLUDE_HELD | INCLUDE_PROSTHETICS | INCLUDE_ABSTRACT)))
        {
            UnregisterSignal(item, COMSIG_ITEM_DROPPED);
            parent.UnregisterSignal(item, connections);
        }
    }

    // tg: code/datums/components/connect_inventory.dm:47
    [SignalHandler]
    public virtual void on_equipped_item(datum source = null, obj_item equipped = null, object slot = null)
    {
        if (!Dm.truthy(Dm.bitand(allowed_slots, slot)))
            return;
        // This handler has to be registered on the component itself because users may have their own COMSIG_ITEM_DROPPED handler for the equipped item
        RegisterSignal(equipped, COMSIG_ITEM_DROPPED, nameof(on_unequipped_item));
        foreach (object signal in Dm.each(connections))
            parent.RegisterSignal(equipped, signal, connections[signal]);
    }

    // tg: code/datums/components/connect_inventory.dm:55
    [SignalHandler]
    public virtual void on_unequipped_item(obj_item unequipped = null)
    {
        UnregisterSignal(unequipped, COMSIG_ITEM_DROPPED);
        parent.UnregisterSignal(unequipped, connections);
    }
}

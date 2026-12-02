// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/soul_stealer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the cult's bastard sword, the soul-stealing fantasy prefix). The var block is generated. Putting a stored
// soul into a construct shell runs the soulstone's transfer_to_construct, which waits for the cult's constructs.

/**
 * ### Soul Stealer component!
 *
 * Component that attaches to items, making lethal swings with them steal the victims soul, storing it inside the item.
 * Used in the cult bastard sword!
 */
// tg: code/datums/components/soul_stealer.dm:7
public partial class datum_component_soul_stealer : datum_component
{
    // tg: code/datums/components/soul_stealer.dm:12
    [DmParams("soulstone_type")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        Type soulstone_type = Dm.arg(__extra, 0) as Type ?? typeof(obj_item_soulstone_anybody_purified);
        if (!isitem(parent))
            return COMPONENT_INCOMPATIBLE;

        this.soulstone_type = soulstone_type;
        return null;
    }

    // tg: code/datums/components/soul_stealer.dm:18
    public override object Destroy(float? force = null)
    {
        QDEL_LIST(soulstones); // We own these, so we'll also just get rid of them. Any souls inside will die, this is fine.
        return base.Destroy(force);
    }

    // tg: code/datums/components/soul_stealer.dm:22
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        RegisterSignal(parent, COMSIG_ITEM_AFTERATTACK, nameof(on_afterattack));
        RegisterSignal(parent, COMSIG_ITEM_INTERACTING_WITH_ATOM, nameof(try_transfer_soul));
    }

    // tg: code/datums/components/soul_stealer.dm:27
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_ATOM_EXAMINE, COMSIG_ITEM_AFTERATTACK, COMSIG_ITEM_INTERACTING_WITH_ATOM));
    }

    ///signal called on parent being examined
    // tg: code/datums/components/soul_stealer.dm:31
    [SignalHandler]
    public virtual void on_examine(datum source = null, mob user = null, DmList examine_list = null)
    {
        examine_list.Add(span_notice(I18n.T("It will steal the soul of anyone it defeats in battle.")));

        float num_souls = Dm.length(soulstones);
        if (num_souls == 0)
            examine_list.Add(span_notice(I18n.T("It has not consumed any souls yet.")));
        else if (num_souls >= 1 && num_souls <= 9)
            examine_list.Add(span_notice(I18n.T("There are <b>[]</b> souls trapped within it.", num_souls)));
        else if (num_souls >= 10)
            examine_list.Add(span_notice(I18n.T("A staggering <b>[]</b> souls have been claimed by it! And it hungers for more!", num_souls)));
    }

    // tg: code/datums/components/soul_stealer.dm:45
    [SignalHandler]
    public virtual void on_afterattack(obj_item source = null, atom target = null, mob_living user = null, DmList modifiers = null)
    {
        if (ishuman(target))
            Waiting.Detach(try_capture(target as mob_living_carbon_human, user)); // INVOKE_ASYNC(src, PROC_REF(try_capture), target, user)
    }

    // tg: code/datums/components/soul_stealer.dm:51
    [SignalHandler]
    public virtual object try_transfer_soul(obj_item source = null, mob user = null, atom target = null, DmList modifiers = null)
    {
        if (istype(target, typeof(obj_structure_constructshell)) && Dm.length(soulstones) > 0)
        {
            obj_item_soulstone soulstone = soulstones[1] as obj_item_soulstone;
            Waiting.Detach(soulstone.transfer_to_construct(target as obj_structure_constructshell, user)); // INVOKE_ASYNC
            if (QDELETED(soulstone)) // successful transfer (transfer deletes us)
                soulstones.Remove(soulstone);
            else if (Dm.length(soulstone.contents) == 0) // something fucky happened
            {
                qdel(soulstone);
                soulstones.Remove(soulstone);
            }
            return ITEM_INTERACT_SUCCESS;
        }
        return null;
    }

    // tg: code/datums/components/soul_stealer.dm:64
    public virtual async DmTask try_capture(mob_living_carbon_human victim = null, mob_living captor = null)
    {
        if (!IS_UNCONSCIOUS_OR_CRIT(victim))
            return;
        obj_item_soulstone soulstone = await Dm.new_async(soulstone_type, parent) as obj_item_soulstone;
        await soulstone.attack__proc(victim, captor);
        if (Dm.length(soulstone.contents) == 0) // failed
        {
            qdel(soulstone);
            return;
        }
        soulstones.Add(soulstone);
    }
}

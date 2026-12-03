// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/multiple_lives.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var block is generated (D111).

/**
 * A simple component that spawns a mob of the same type and transfers itself to it when parent dies.
 * For more complex behaviors, use the COMSIG_ON_MULTIPLE_LIVES_RESPAWN comsig.
 */
// tg: code/datums/components/multiple_lives.dm:5
public partial class datum_component_multiple_lives : datum_component
{
    // tg: code/datums/components/multiple_lives.dm:11
    [DmParams("lives_left")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object lives_left = Dm.arg(__extra, 0);

        if (!isliving(parent))
            return COMPONENT_INCOMPATIBLE;

        this.lives_left = lives_left;
        return null;
    }

    // tg: code/datums/components/multiple_lives.dm:17
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_LIVING_DEATH, nameof(respawn));
        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        RegisterSignal(parent, COMSIG_LIVING_WRITE_MEMORY, nameof(on_write_memory));
    }

    // tg: code/datums/components/multiple_lives.dm:22
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_LIVING_DEATH, COMSIG_ATOM_EXAMINE, COMSIG_LIVING_WRITE_MEMORY));
    }

    /// Stops a dying station pet from overriding persistence data before we respawn it and thus causing issues.
    // tg: code/datums/components/multiple_lives.dm:26
    [SignalHandler]
    public virtual object on_write_memory(mob_living source = null, object dead = null, object gibbed = null)
    {
        if (Dm.truthy(dead) && !HAS_TRAIT(source, TRAIT_SUICIDED))
            return COMPONENT_DONT_WRITE_MEMORY;
        return null;
    }

    // tg: code/datums/components/multiple_lives.dm:30
    [SignalHandler]
    public virtual void respawn(mob_living source = null, object gibbed = null)
    {
        // SIGNAL_HANDLER
        if (HAS_TRAIT(source, TRAIT_SUICIDED)) //Freed from this mortail coil.
        {
            qdel(this);
            return;
        }
        //Gives the old mob this trait in case it gets revived, so we won't end up eventually overriding data
        //that would be read by the current holder when he respawns if the old corpse is ever revived.
        ADD_TRAIT(source, TRAIT_DONT_WRITE_MEMORY, EXPIRED_LIFE_TRAIT);
        var respawned_mob = Waiting.NoSleep(Dm.new_async(source.type, source.drop_location())) as mob_living;
        if (source.mind != null)
            Waiting.NoSleep(source.mind.transfer_to(respawned_mob));
        lives_left = Dm.num(lives_left) - 1;
        if (Dm.num(lives_left) <= 0)
            qdel(this);
        Waiting.NoSleep(source.TransferComponents(respawned_mob));
        source.SEND_SIGNAL(COMSIG_ON_MULTIPLE_LIVES_RESPAWN, Dm.list(source, respawned_mob, gibbed, lives_left));
    }

    // tg: code/datums/components/multiple_lives.dm:46
    [SignalHandler]
    public virtual void on_examine(mob_living source = null, mob user = null, DmList examine_list = null)
    {
        // SIGNAL_HANDLER
        if (isobserver(user) || source == user)
            Dm.append(ref examine_list, I18n.T("[] [] [] extra lives left.", source.p_They(), source.p_have(), lives_left));
    }

    // tg: code/datums/components/multiple_lives.dm:51  InheritComponent(datum/component/multiple_lives/new_comp, lives_left):
    // tg names the second argument lives_left, so it is i_am_original (TRUE) when the component is added again by type.
    [DmParams("new_comp", "lives_left")]
    public override async DmTask InheritComponent(datum_component C = null, object i_am_original = null, params object[] __extra)
    {
        var new_comp = C as datum_component_multiple_lives;
        object lives_left = i_am_original;
        this.lives_left = Dm.num(this.lives_left) + Dm.num(new_comp != null ? new_comp.lives_left : lives_left);
    }

    // tg: code/datums/components/multiple_lives.dm:54
    public override async DmTask<object> PostTransfer(datum new_parent = null)
    {
        if (!isliving(new_parent))
            return COMPONENT_INCOMPATIBLE;
        return null;
    }
}

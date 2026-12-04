// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/structures/factory.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the factory blob as a structure (its report, its overmind's list, its pulse and spore cooldown, the spore and
// blobbernaut bookkeeping signals). The spores it makes and the blobbernaut it sustains come with the blob's minions: the spore's
// creation is deferred in Be_Pulsed, and register_mob and assign_blobbernaut are rows of docs/ai/specs/live-partial.txt.
// The var blocks are generated (D111).

// tg: code/modules/antagonists/blob/structures/factory.dm:1
public partial class obj_structure_blob_special_factory : obj_structure_blob_special
{
    // tg: code/modules/antagonists/blob/structures/factory.dm:25
    public override object scannerreport()
    {
        if (blobbernaut != null)
            return I18n.T("It is currently sustaining a blobbernaut, making it fragile and unable to produce blob spores.");
        return I18n.T("Will produce a blob spore every few seconds.");
    }

    // tg: code/modules/antagonists/blob/structures/factory.dm:30
    public override void creation_action()
    {
        if (overmind != null)
            Dm.append(ref overmind.factory_blobs, this);
    }

    // tg: code/modules/antagonists/blob/structures/factory.dm:34
    public override object Destroy(float? force = null)
    {
        spores_and_zombies = null;
        blobbernaut = null;
        if (overmind != null)
            Dm.remove(ref overmind.factory_blobs, this);
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/blob/structures/factory.dm:41
    public override async DmTask<object> Be_Pulsed()
    {
        object dot = await base.Be_Pulsed();
        if (blobbernaut != null)
            return dot;
        if (length(spores_and_zombies) >= max_spores)
            return dot;
        if (!(spore_delay <= world.time)) // COOLDOWN_FINISHED(src, spore_delay)
            return dot;
        spore_delay = world.time + spore_cooldown; // COOLDOWN_START(src, spore_delay, spore_cooldown)
        // tg: :50-52  var/mob/living/basic/blob_minion/created_spore = (overmind) ? overmind.create_spore(loc) : new(loc);
        // register_mob(created_spore); RegisterSignal(created_spore, COMSIG_BLOB_ZOMBIFIED, PROC_REF(on_zombie_created))
        Dm.Deferred("code/modules/antagonists/blob/structures/factory.dm:50", "Be_Pulsed: the factory's spore (the blob's minions, B5)");
        return dot;
    }

    /// When a spore or zombie dies reset our spawn cooldown so we don't instantly replace it
    // tg: code/modules/antagonists/blob/structures/factory.dm:62
    [SignalHandler]
    public virtual void on_spore_died(mob_living dead_spore = null)
    {
        spore_delay = world.time + spore_cooldown; // COOLDOWN_START(src, spore_delay, spore_cooldown)
    }

    /// When a spore is deleted remove it from our list
    // tg: code/modules/antagonists/blob/structures/factory.dm:67
    [SignalHandler]
    public virtual void on_spore_lost(mob_living dead_spore = null)
    {
        Dm.remove(ref spores_and_zombies, dead_spore);
    }

    /// When a spore makes a zombie add it to our mobs list
    // tg: code/modules/antagonists/blob/structures/factory.dm:72
    [SignalHandler]
    public virtual void on_zombie_created(mob_living spore = null, mob_living zombie = null)
    {
        register_mob(zombie as mob_living_basic_blob_minion);
    }

    /// When our brave soldier dies, reset our max integrity
    // tg: code/modules/antagonists/blob/structures/factory.dm:92
    [SignalHandler]
    public virtual void on_blobbernaut_death(mob_living death_naut = null)
    {
        if (blobbernaut == null || blobbernaut != death_naut)
            return;
        blobbernaut = null;
        max_integrity = Dm.initial(this, (obj_structure_blob_special_factory p) => p.max_integrity);
        update_appearance(UPDATE_ICON);
    }
}

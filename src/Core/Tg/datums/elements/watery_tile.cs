// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/watery_tile.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: what is immersed in a water turf is put out and wetted, a mob more each tick while he stays in it. The var
// blocks are generated.

// tg: code/datums/elements/watery_tile.dm:1
public partial class datum_element_watery_tile : datum_element
{
    // tg: code/datums/elements/watery_tile.dm:6
    public override object Destroy(float? force = null)
    {
        wet_dogs = null;
        return base.Destroy(force);
    }

    // tg: code/datums/elements/watery_tile.dm:10
    [DmParams("target")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);
        if (!isturf(target))
            return ELEMENT_INCOMPATIBLE;

        RegisterSignals(target, Dm.list(COMSIG_ATOM_ENTERED, COMSIG_ATOM_AFTER_SUCCESSFUL_INITIALIZED_ON), nameof(enter_water));
        RegisterSignal(target, COMSIG_ATOM_EXITED, nameof(out_of_water));
        turf target_turf = (turf)target;
        foreach (atom_movable movable in Dm.each<atom_movable>(target_turf.contents))
        {
            if (!Dm.truthy(Dm.bitand(movable.flags_1, INITIALIZED_1)) || movable.invisibility >= INVISIBILITY_OBSERVER) //turfs initialize before movables
                continue;
            enter_water(target_turf, movable);
        }
        return dot;
    }

    // tg: code/datums/elements/watery_tile.dm:23
    [DmParams("source")]
    public override object Detach(datum source = null, params object[] __extra)
    {
        UnregisterSignal(source, Dm.list(COMSIG_ATOM_ENTERED, COMSIG_ATOM_AFTER_SUCCESSFUL_INITIALIZED_ON, COMSIG_ATOM_EXITED));
        turf source_turf = (turf)source;
        foreach (atom_movable movable in Dm.each<atom_movable>(source_turf.contents))
            out_of_water(source_turf, movable);
        return base.Detach(source, __extra);
    }

    // tg: code/datums/elements/watery_tile.dm:29
    [SignalHandler]
    public virtual void enter_water(atom source = null, atom_movable entered = null, params object[] __extra)
    {
        if (QDELETED(entered) || HAS_TRAIT(entered, TRAIT_WALLMOUNTED))
            return;

        if (HAS_TRAIT(entered, TRAIT_IMMERSED))
            dip_in(entered);

        if (Dm.@in(entered, wet_dogs))
            return;

        RegisterSignal(entered, SIGNAL_ADDTRAIT(TRAIT_IMMERSED), nameof(dip_in));
        RegisterSignal(entered, COMSIG_QDELETING, nameof(on_content_del));
        if (isliving(entered))
            RegisterSignal(entered, SIGNAL_REMOVETRAIT(TRAIT_IMMERSED), nameof(dip_out));
        Dm.combine(ref wet_dogs, entered);
    }

    // tg: code/datums/elements/watery_tile.dm:46
    [SignalHandler]
    public virtual void dip_in(atom_movable source = null, params object[] __extra)
    {
        Waiting.NoSleep(source.extinguish());
        if (!isliving(source))
            return;
        mob_living our_mob = (mob_living)source;
        Waiting.NoSleep(our_mob.adjust_wet_stacks(3));
        Waiting.NoSleep(our_mob.apply_status_effect(typeof(datum_status_effect_watery_tile_wetness)));
    }

    // tg: code/datums/elements/watery_tile.dm:55
    [SignalHandler]
    public virtual void out_of_water(atom source = null, atom_movable gone = null, params object[] __extra)
    {
        on_content_del(gone);
        if (isliving(gone))
            dip_out((mob_living)gone);
    }

    // tg: code/datums/elements/watery_tile.dm:61
    [SignalHandler]
    public virtual void on_content_del(atom_movable source = null, params object[] __extra)
    {
        UnregisterSignal(source, Dm.list(SIGNAL_ADDTRAIT(TRAIT_IMMERSED), SIGNAL_REMOVETRAIT(TRAIT_IMMERSED), COMSIG_QDELETING));
        Dm.remove(ref wet_dogs, source);
    }

    // tg: code/datums/elements/watery_tile.dm:66
    [SignalHandler]
    public virtual void dip_out(mob_living source = null, params object[] __extra)
    {
        source.remove_status_effect(typeof(datum_status_effect_watery_tile_wetness));
    }
}

///Added by the watery_tile element. Keep adding wet stacks over time until removed from the watery turf.
// tg: code/datums/elements/watery_tile.dm:71
public partial class datum_status_effect_watery_tile_wetness : datum_status_effect
{
    // tg: code/datums/elements/watery_tile.dm:77
    public override async DmTask<object> tick(object seconds_between_ticks = null)
    {
        object dot = await base.tick(seconds_between_ticks);
        await owner.adjust_wet_stacks(1);
        return dot;
    }
}

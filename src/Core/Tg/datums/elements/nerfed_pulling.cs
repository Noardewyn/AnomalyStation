// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/nerfed_pulling.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a spider (or a space dragon's carp) pulls or pushes the things in its typecache (canisters, crates, machines:
// the general bad things to easily move) slowly. The var block and the two movespeed modifiers are generated (D111).

/// This living will be slower when pulling/moving anything in the given typecache
// tg: code/datums/elements/nerfed_pulling.dm:2
public partial class datum_element_nerfed_pulling : datum_element
{
    // tg: code/datums/elements/nerfed_pulling.dm:9
    [DmParams("typecache")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);

        if (!isliving(target))
            return ELEMENT_INCOMPATIBLE;

        this.typecache = Dm.arg(__extra, 0) as DmList;

        RegisterSignal(target, COMSIG_LIVING_PUSHING_MOVABLE, nameof(on_push_movable));
        RegisterSignal(target, COMSIG_LIVING_UPDATING_PULL_MOVESPEED, nameof(on_updating_pull_movespeed));
        return dot;
    }

    // tg: code/datums/elements/nerfed_pulling.dm:19
    public override object Detach(datum source = null, params object[] __extra)
    {
        mob_living living_source = source as mob_living;
        living_source.remove_movespeed_modifier(typeof(datum_movespeed_modifier_nerfed_bump));
        living_source.remove_movespeed_modifier(typeof(datum_movespeed_modifier_nerfed_pull));

        UnregisterSignal(source, Dm.list(COMSIG_LIVING_PUSHING_MOVABLE, COMSIG_LIVING_UPDATING_PULL_MOVESPEED));

        return base.Detach(source, __extra);
    }

    // tg: code/datums/elements/nerfed_pulling.dm:27
    [SignalHandler]
    public virtual void on_push_movable(mob_living source = null, atom_movable being_pushed = null)
    {
        if (!will_slow_down(being_pushed))
            return;

        Waiting.NoSleep(source.add_movespeed_modifier(typeof(datum_movespeed_modifier_nerfed_bump)));
        _addtimer(Dm.@new<datum_callback>(source, nameof(mob.remove_movespeed_modifier), typeof(datum_movespeed_modifier_nerfed_bump)), 1 * SECONDS, Dm.bitor(TIMER_OVERRIDE, TIMER_UNIQUE), file: "code/datums/elements/nerfed_pulling.dm", line: 34);
    }

    // tg: code/datums/elements/nerfed_pulling.dm:36
    [SignalHandler]
    public virtual void on_updating_pull_movespeed(mob_living source = null)
    {
        if (!will_slow_down(source.pulling))
        {
            source.remove_movespeed_modifier(typeof(datum_movespeed_modifier_nerfed_pull));
            return;
        }

        Waiting.NoSleep(source.add_movespeed_modifier(typeof(datum_movespeed_modifier_nerfed_pull)));
    }

    // tg: code/datums/elements/nerfed_pulling.dm:46
    public virtual bool will_slow_down(datum input = null)
    {
        return input != null && Dm.truthy(typecache[input.type]);
    }
}

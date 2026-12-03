// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/skittish.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/*
 * An element that makes mobs run into lockers when they bump into them.
 */
// tg: code/datums/elements/skittish.dm:5
public partial class datum_element_skittish : datum_element
{
    // tg: code/datums/elements/skittish.dm:7
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);
        if (!isliving(target))
            return ELEMENT_INCOMPATIBLE;

        RegisterSignal(target, COMSIG_MOVABLE_BUMP, nameof(Bump));
        return dot;
    }

    // tg: code/datums/elements/skittish.dm:14
    public override object Detach(datum target = null, params object[] __extra)
    {
        UnregisterSignal(target, COMSIG_MOVABLE_BUMP);
        return base.Detach(target, __extra);
    }

    // tg: code/datums/elements/skittish.dm:18
    [SignalHandler]
    public virtual object Bump(mob_living scooby = null, atom target = null)
    {
        if (Dm.truthy(IS_UNCONSCIOUS_OR_CRIT(scooby)) || scooby.move_intent != MOVE_INTENT_RUN)
            return null;

        if (!(target is obj_structure_closet))
            return null;

        obj_structure_closet closet = (obj_structure_closet)target;

        if (!Dm.truthy(closet.divable))
            // Things like secure crates can blow up under certain circumstances
            return null;

        turf closet_turf = get_turf(closet);

        if (!Dm.truthy(closet.opened))
        {
            if (Dm.truthy(closet.locked))
                Waiting.NoSleep(closet.togglelock(scooby, silent: TRUE));
            if (!Dm.truthy(Waiting.NoSleep(closet.open(scooby))))
                // No message if unable to open, since this is on Bump, spammy potential
                return null;
        }

        // If it's a crate, "dive for cover" and start resting so people can jump into crates without slamming the lid on their head
        if (Dm.truthy(closet.horizontal))
            // need to rest before moving, otherwise "can't get crate to close" message will be printed erroneously
            Waiting.NoSleep(scooby.set_resting(TRUE, silent: TRUE));

        Waiting.NoSleep(scooby.forceMove(closet_turf));

        if (!Dm.truthy(Waiting.NoSleep(closet.close(scooby))))
        {
            to_chat(scooby, span_warning(I18n.T("You can't get [] to close!", closet)));
            if (Dm.truthy(closet.horizontal))
                Waiting.NoSleep(scooby.set_resting(FALSE, silent: TRUE));
            return null;
        }

        Waiting.NoSleep(closet.togglelock(scooby, silent: TRUE));

        if (Dm.truthy(closet.horizontal))
            Waiting.NoSleep(scooby.set_resting(FALSE, silent: TRUE));

        closet_turf.visible_message(span_warning(I18n.T("[] dives into []!", scooby, closet)));
        // If you run into a locker, you don't want to run out immediately
        Waiting.NoSleep(scooby.Immobilize(0.5f * SECONDS));

        return COMPONENT_INTERCEPT_BUMPED;
    }
}

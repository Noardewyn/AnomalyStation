// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/mirage_border.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a turf's mirage, a holder whose vis_contents show a strip of turfs elsewhere (the museum's looping halls). The
// 3D client draws no world vis_contents, so the strip is not drawn (DEVIATION DV1192); the space levels' edges make no mirage at
// all (DV999). The var blocks are generated.

/**
 * Creates a mirage effect allowing you to see around the world border, by adding the opposite side to its vis_contents.
 */
// tg: code/datums/elements/mirage_border.dm:4
public partial class datum_element_mirage_border : datum_element
{
    // tg: code/datums/elements/mirage_border.dm:6
    [DmParams("target", "target_turf", "direction", "range")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        turf target_turf = Dm.arg<turf>(__extra, 0);
        object direction = Dm.arg(__extra, 1);
        object range = Dm.arg(__extra, 2) ?? Dm.div(Dm.sub(maxviewdist(), 1), 2);
        object dot = await base.Attach(target, __extra);
        if (!isturf(target))
            return ELEMENT_INCOMPATIBLE;

        atom_movable_mirage_holder holder = Dm.@new<atom_movable_mirage_holder>(target);

        float x = target_turf.x;
        float y = target_turf.y;
        float z = clamp(target_turf.z, 1, world.maxz);
        float r = Dm.num(range);
        float dir = Dm.num(direction);
        Dm.append(holder.vis_contents, block(
            x - (Dm.truthy(Dm.bitand(dir, WEST)) ? r : 0), y - (Dm.truthy(Dm.bitand(dir, SOUTH)) ? r : 0), z,
            x + (Dm.truthy(Dm.bitand(dir, EAST)) ? r : 0), y + (Dm.truthy(Dm.bitand(dir, NORTH)) ? r : 0), z));
        if (Dm.truthy(Dm.bitand(dir, SOUTH)))
            holder.pixel_y -= ICON_SIZE_Y * r;
        if (Dm.truthy(Dm.bitand(dir, WEST)))
            holder.pixel_x -= ICON_SIZE_X * r;
        return dot;
    }

    // tg: code/datums/elements/mirage_border.dm:31
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        atom target = source as atom; // tg types it /atom/movable, but the mirage sits on a turf
        atom_movable_mirage_holder held = Dm.locate<atom_movable_mirage_holder>(target.contents);
        if (held != null)
            qdel(held);
        return dot;
    }
}

// Using /atom/movable because this is a heavily used path
// tg: code/datums/elements/mirage_border.dm:39
public partial class atom_movable_mirage_holder : atom_movable
{
    // The New() that INITIALIZE_IMMEDIATE(/atom/movable/mirage_holder) defines (__DEFINES/subsystems.dm:96; inline, rules 11.1 (c), (d))
    // tg: code/datums/elements/mirage_border.dm:38
    [DmParams("loc")]
    public override async DmTask New(params object[] __extra)
    {
        object loc = Dm.arg(__extra, 0);
        await base.New(Dm.forward(__extra, loc));
        if (!Dm.truthy(Dm.bitand(flags_1, INITIALIZED_1)))
        {
            float previous_initialized_value = SSatoms.initialized;
            SSatoms.initialized = INITIALIZATION_INNEW_MAPLOAD;
            DmList args = Dm.args(Dm.forward(__extra, loc));
            args[1] = TRUE;
            SSatoms.InitAtom(this, FALSE, args);
            SSatoms.initialized = previous_initialized_value;
        }
    }

    /// If we, hypothetically, spawned on a turf that calls init (so non-space tiles), we would be transported to the other Z, which would be very bad
    // tg: code/datums/elements/mirage_border.dm:45
    public override async DmTask<object> forceMove(atom destination = null, params object[] __extra)
    {
        await DmTask.CompletedTask;
        return FALSE;
    }
}

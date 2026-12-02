// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/view_variables/mass_edit_variables.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only get_all_of_type is translated so far (the mass edit verb comes later).

public static partial class GlobalProcs
{
    //not using global lists as vv is a debug function and debug functions should rely on as less things as possible.
    // tg: code/modules/admin/view_variables/mass_edit_variables.dm:200
    public static DmList get_all_of_type(object T = null, object subtypes = null)
    {
        subtypes ??= TRUE;
        DmList typecache = Dm.list();
        typecache[T] = 1;
        if (Dm.truthy(subtypes))
            typecache = typecacheof(typecache) as DmList;
        DmList dot = Dm.list();
        if (ispath(T, typeof(mob)))
        {
            foreach (mob thing in Dm.each<mob>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(obj_machinery_door)))
        {
            foreach (obj_machinery_door thing in Dm.each<obj_machinery_door>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(obj_machinery)))
        {
            foreach (obj_machinery thing in Dm.each<obj_machinery>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(obj_item)))
        {
            foreach (obj_item thing in Dm.each<obj_item>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(obj)))
        {
            foreach (obj thing in Dm.each<obj>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(atom_movable)))
        {
            foreach (atom_movable thing in Dm.each<atom_movable>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(turf)))
        {
            foreach (turf thing in Dm.each<turf>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(atom)))
        {
            foreach (atom thing in Dm.each<atom>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(client)))
        {
            foreach (client thing in Dm.each<client>(GLOB.clients))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else if (ispath(T, typeof(datum)))
        {
            foreach (datum thing in Dm.each<datum>())
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        else
        {
            foreach (datum thing in Dm.each<datum>(world))
            {
                if (Dm.truthy(typecache[thing.type]))
                    Dm.append(dot, thing);
                CHECK_TICK();
            }
        }
        return dot;
    }
}

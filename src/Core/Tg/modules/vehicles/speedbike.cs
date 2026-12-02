// Translated from tgstation (snapshot 1d99bd7f): code/modules/vehicles/speedbike.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the blue and the red speedbike (its riding component in riding_vehicle.cs), which flies through space, leaves a
// trail behind it while ridden and closes its cover over the rider. The var blocks are generated (D111).

// tg: code/modules/vehicles/speedbike.dm:1
public partial class obj_vehicle_ridden_speedbike : obj_vehicle_ridden
{
    // tg: code/modules/vehicles/speedbike.dm:8
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), typeof(datum_component_riding_vehicle_speedbike)));
        return dot;
    }

    // tg: code/modules/vehicles/speedbike.dm:12
    public override async DmTask post_buckle_mob(mob_living user = null)
    {
        await base.post_buckle_mob(user);
        update_appearance();
    }

    // tg: code/modules/vehicles/speedbike.dm:16
    public override async DmTask post_unbuckle_mob(mob_living M = null)
    {
        await base.post_unbuckle_mob(M);
        update_appearance();
    }

    // tg: code/modules/vehicles/speedbike.dm:20
    public override async DmTask<object> Move(atom newloc = null, object direct = null, float? glide_size_override = null, float? update_dir = null)
    {
        if (Dm.truthy(has_buckled_mobs()))
            Dm.@new<obj_effect_temp_visual_dir_setting_speedbike_trail>(loc, direct);
        return await base.Move(newloc, direct, glide_size_override, update_dir);
    }

    // tg: code/modules/vehicles/speedbike.dm:25
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        DmList dot = await base.update_overlays(__extra) as DmList;
        if (Dm.truthy(has_buckled_mobs()))
        {
            var cover_overlay = mutable_appearance(icon, cover_iconstate, ABOVE_MOB_LAYER, this, appearance_flags: KEEP_APART) as mutable_appearance;
            cover_overlay = color_atom_overlay(cover_overlay) as mutable_appearance;
            Dm.append(ref dot, cover_overlay);
        }
        return dot;
    }
}

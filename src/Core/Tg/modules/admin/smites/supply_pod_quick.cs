// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/supply_pod_quick.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Quickly throws a supply pod at the target, optionally with an item
// tg: code/modules/admin/smites/supply_pod_quick.dm:4
// DEVIATION(DV217): input() becomes the tgui text prompt.
public partial class datum_smite_supply_pod_quick : datum_smite
{
    // tg: code/modules/admin/smites/supply_pod_quick.dm:1  #define SUPPLY_POD_QUICK_DAMAGE 40, SUPPLY_POD_QUICK_FIRE_RANGE 2
    private const float SUPPLY_POD_QUICK_DAMAGE = 40;
    private const float SUPPLY_POD_QUICK_FIRE_RANGE = 2;

    // tg: code/modules/admin/smites/supply_pod_quick.dm:12
    public override async DmTask<object> configure(client user = null)
    {
        object attempted_target_path = await tgui_input_text(
            user,
            "Enter typepath of an atom you'd like to send with the pod (type \"empty\" to send an empty pod):",
            "Typepath",
            "/obj/item/food/grown/flower/harebell",
            encode: FALSE);

        if (attempted_target_path == null) //The user pressed "Cancel"
            return FALSE;

        if (Dm.eq(attempted_target_path, "empty"))
        {
            target_path = null;
            return null;
        }

        // if you didn't type empty, we want to load the pod with a delivery
        object delivery = text2path(attempted_target_path as string);
        if (!ispath(delivery))
        {
            delivery = await pick_closest_path(attempted_target_path);
            if (!Dm.truthy(delivery))
            {
                await tgui_alert(user, "ERROR: Incorrect / improper path given.");
                return FALSE;
            }
        }
        target_path = delivery;
        return null;
    }

    // tg: code/modules/admin/smites/supply_pod_quick.dm:34
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        await podspawn(Dm.list(
            Dm.kv("target", get_turf(target)),
            Dm.kv("path", typeof(obj_structure_closet_supplypod_centcompod)),
            Dm.kv("style", typeof(datum_pod_style_centcom)),
            Dm.kv("spawn", target_path),
            Dm.kv("damage", SUPPLY_POD_QUICK_DAMAGE),
            Dm.kv("explosionSize", Dm.list(0, 0, 0, SUPPLY_POD_QUICK_FIRE_RANGE)),
            Dm.kv("effectStun", TRUE)));
    }
}

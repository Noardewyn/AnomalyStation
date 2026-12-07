// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/become_object.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Turns the target into an object (for instance bread)
// tg: code/modules/admin/smites/become_object.dm:4
// DEVIATION(DV217): input() becomes the tgui text prompt.
public partial class datum_smite_objectify : datum_smite
{
    // tg: code/modules/admin/smites/become_object.dm:1  #define OBJECTIFY_TIME (5 SECONDS)
    private const float OBJECTIFY_TIME = 5 * SECONDS;

    // tg: code/modules/admin/smites/become_object.dm:9
    public override async DmTask<object> configure(client user = null)
    {
        object attempted_target_path = await tgui_input_text(
            user,
            "Enter typepath of an atom you'd like to turn your victim into.",
            "Typepath",
            Dm.text("[]", typeof(obj_item_food_bread_plain)),
            encode: FALSE);

        if (attempted_target_path == null)
            return FALSE; //The user pressed "Cancel"

        object desired_object = text2path(attempted_target_path as string);
        if (!ispath(desired_object))
            desired_object = await pick_closest_path(attempted_target_path, get_fancy_list_of_atom_types() as DmList);
        if (desired_object == null || !ispath(desired_object))
            return FALSE; //The user pressed "Cancel"
        if (!ispath(desired_object, typeof(atom)))
        {
            await tgui_alert(user, "ERROR: Incorrect / improper path given.");
            return FALSE;
        }
        transform_path = desired_object as Type;
        return null;
    }

    // tg: code/modules/admin/smites/become_object.dm:27
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        if (!isliving(target))
            return; // This doesn't work on ghosts
        await base.effect(user, target);
        // The transformation animation (the victim's icon wipes into the object's: alpha-mask filters and a scanline on a vis_contents
        // overlay) is not translated; the victim stands immobile for the same time and then becomes the object.
        Dm.Deferred("code/modules/admin/smites/become_object.dm:30", "effect: target.transformation_animation (filters)");
        await target.Immobilize(OBJECTIFY_TIME, ignore_canstun: TRUE);
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.objectify), target, transform_path), OBJECTIFY_TIME, file: "code/modules/admin/smites/become_object.dm", line: 36);
    }
}

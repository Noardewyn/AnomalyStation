// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/scarred_eye.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the constant data are generated.

// tg: code/datums/quirks/negative_quirks/scarred_eye.dm:1
public partial class datum_quirk_item_quirk_scarred_eye : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/scarred_eye.dm:17
    public override async DmTask add_unique(client client_source = null)
    {
        if (Dm.eq(client_source?.prefs.read_preference(typeof(datum_preference_choiced_scarred_eye)), "Double"))
        {
            await give_item_to_holder(Dm.@new<obj_item_clothing_glasses_blindfold_white>(get_turf(quirk_holder)), Dm.list(
                LOCATION_EYES,
                LOCATION_BACKPACK,
                LOCATION_HANDS));
            return;
        }

        var human_holder = quirk_holder as mob_living_carbon_human;
        var eyepatch = Dm.@new<obj_item_clothing_glasses_eyepatch>(get_turf(quirk_holder));
        if (Dm.truthy(Dm.bitand(human_holder.get_eye_scars(), LEFT_EYE_SCAR)))
            await eyepatch.flip_eyepatch();
        await give_item_to_holder(eyepatch, Dm.list(
            LOCATION_EYES,
            LOCATION_BACKPACK,
            LOCATION_HANDS));
    }

    // tg: code/datums/quirks/negative_quirks/scarred_eye.dm:35
    public override async DmTask add(client client_source = null)
    {
        var human_owner = quirk_holder as mob_living_carbon_human;
        var eyes = human_owner.get_organ_slot(ORGAN_SLOT_EYES) as obj_item_organ_eyes;
        if (eyes == null)
            return;

        object eye_side = client_source?.prefs.read_preference(typeof(datum_preference_choiced_scarred_eye));
        if (!Dm.truthy(eye_side))
            eye_side = "Random";

        if (Dm.eq(eye_side, "Double"))
        {
            await eyes.apply_scar(RIGHT_EYE_SCAR);
            await eyes.apply_scar(LEFT_EYE_SCAR);
            return;
        }

        switch (eye_side)
        {
            case "Random":
                eye_side = pick(RIGHT_EYE_SCAR, LEFT_EYE_SCAR);
                break;
            case "Right Eye":
                eye_side = RIGHT_EYE_SCAR;
                break;
            case "Left Eye":
                eye_side = LEFT_EYE_SCAR;
                break;
        }
        await eyes.apply_scar(eye_side);
    }

    // tg: code/datums/quirks/negative_quirks/scarred_eye.dm:58
    public override async DmTask remove(params object[] __extra)
    {
        var human_owner = quirk_holder as mob_living_carbon_human;
        var eyes = human_owner.get_organ_slot(ORGAN_SLOT_EYES) as obj_item_organ_eyes;
        if (eyes != null)
        {
            await eyes.fix_scar(RIGHT_EYE_SCAR);
            await eyes.fix_scar(LEFT_EYE_SCAR);
        }
    }
}

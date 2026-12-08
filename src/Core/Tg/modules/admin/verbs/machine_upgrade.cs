// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/machine_upgrade.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The blackbox record of the new rating: the blackbox (not translated). DEVIATION(DV1044): the rating is a whole number
// from 1 to MACHINE_RATING_MAX (tg takes any number, and a huge one drives the machine's RefreshParts values out of range).

// tg: code/modules/admin/verbs/machine_upgrade.dm:1  ADMIN_VERB_ONLY_CONTEXT_MENU(machine_upgrade, R_DEBUG, "Tweak Component Ratings", /obj/machinery)
public partial class datum_admin_verb_machine_upgrade : datum_admin_verb
{
    /// The highest rating the verb gives a part (the best stock parts are rated 4).
    public const int MACHINE_RATING_MAX = 10;

    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_machine_upgrade), "/datum/admin_verb/machine_upgrade/proc/__avd_do_verb", "machine", VERB_ARG_TYPE_OBJ, typeof(obj_machinery), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var machine = structured_args["machine"] as obj_machinery;
        if (!ismachinery(machine))
            return;
        object new_rating = await tgui_input_number(user, "", "Enter new rating:", @default: 1, max_value: MACHINE_RATING_MAX, min_value: 1, round_value: TRUE);
        if (!AdminVerbGuard.still_allowed(user, R_DEBUG, machine))
            return;
        float rating = Dm.num(new_rating);
        if (Dm.truthy(new_rating) && !(rating >= 1 && rating <= MACHINE_RATING_MAX))
        {
            to_chat(user, span_warning(Dm.text("A rating is a whole number from 1 to [].", MACHINE_RATING_MAX)), confidential: TRUE);
            return;
        }
        if (Dm.truthy(new_rating) && Dm.truthy(machine.component_parts))
        {
            foreach (obj_item_stock_parts P in Dm.each<obj_item_stock_parts>(machine.component_parts))
                P.rating = MathF.Floor(rating);
            await machine.RefreshParts();
        }
    }
}

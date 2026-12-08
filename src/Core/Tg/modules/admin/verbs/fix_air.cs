// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/fix_air.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1044): the radius is held to 0..FIX_AIR_RANGE_MAX (tg takes any number, so a mistyped radius resets the
// air of a whole level in one tick); one outside it is refused.

// tg: code/modules/admin/verbs/fix_air.dm:2  ADMIN_VERB_AND_CONTEXT_MENU(fix_air, R_ADMIN, "Fix Air", "Fixes air in a specified radius.", ADMIN_CATEGORY_GAME, /turf/open)
public partial class datum_admin_verb_fix_air : datum_admin_verb
{
    /// The widest radius Fix Air takes: 30 makes 3600 tiles.
    public const int FIX_AIR_RANGE_MAX = 30;

    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_fix_air), "/datum/admin_verb/fix_air/proc/__avd_do_verb", "locale", VERB_ARG_TYPE_TURF, typeof(turf_open), VERB_ARG_SOURCE_WORLD);
        ____register_verb_arg(typeof(datum_admin_verb_fix_air), "/datum/admin_verb/fix_air/proc/__avd_do_verb", "range", VERB_ARG_TYPE_NUM, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var locale = structured_args["locale"] as turf_open;
        float range_arg = Dm.num(structured_args["range"]);
        if (locale == null || !AdminVerbGuard.still_allowed(user, R_ADMIN, locale))
            return;
        if (!(range_arg >= 0 && range_arg <= FIX_AIR_RANGE_MAX)) // also refuses a number that is not one
        {
            to_chat(user, span_warning(Dm.text("Fix Air takes a radius from 0 to [].", FIX_AIR_RANGE_MAX)), confidential: TRUE);
            return;
        }
        float range_ = MathF.Floor(range_arg);

        message_admins(Dm.text("[] fixed air with range [] in area []", key_name_admin(user), range_, locale.loc.name));
        user.mob.log_message(Dm.text("fixed air with range [] in area []", range_, locale.loc.name), LOG_ADMIN);

        foreach (turf_open valid_range_turf in Dm.each<turf_open>(range(range_, locale)))
        {
            if (Dm.truthy(valid_range_turf.blocks_air))
                //skip walls
                continue;
            var GM = SSair.parse_gas_string(valid_range_turf.initial_gas_mix, typeof(datum_gas_mixture_turf)) as datum_gas_mixture;
            valid_range_turf.copy_air(GM);
            valid_range_turf.temperature = Dm.num(Dm.initial(valid_range_turf.GetType(), (turf_open t) => t.temperature));
            valid_range_turf.update_visuals();
        }
        await DmTask.CompletedTask;
    }
}

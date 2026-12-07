// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/bsa.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Fires the BSA at the target
// tg: code/modules/admin/smites/bsa.dm:7
public partial class datum_smite_bsa : datum_smite
{
    // tg: code/modules/admin/smites/bsa.dm:1  #define BSA_CHANCE_TO_BREAK_TILE_TO_PLATING 80, BSA_MAX_DAMAGE 99, BSA_PARALYZE_TIME (40 SECONDS), BSA_STUTTER_TIME (40 SECONDS)
    private const float BSA_CHANCE_TO_BREAK_TILE_TO_PLATING = 80;
    private const float BSA_MAX_DAMAGE = 99;
    private const float BSA_PARALYZE_TIME = 40 * SECONDS;
    private const float BSA_STUTTER_TIME = 40 * SECONDS;

    // tg: code/modules/admin/smites/bsa.dm:12
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);

        await explosion(target.loc as atom, explosion_cause: this);
        Dm.@new<obj_effect_temp_visual_bsa_impact>(target.loc);
        turf_open_floor target_turf = get_turf(target) as turf_open_floor;
        if (target_turf != null)
        {
            if (prob(BSA_CHANCE_TO_BREAK_TILE_TO_PLATING))
                await target_turf.break_tile_to_plating();
            else
                target_turf.break_tile();
        }

        if (target.health <= 1)
            await target.gib(DROP_BODYPARTS);
        else
        {
            await target.adjust_brute_loss(min(BSA_MAX_DAMAGE, target.health - 1));
            await target.Paralyze(BSA_PARALYZE_TIME);
            await target.set_stutter(BSA_STUTTER_TIME);
        }
    }
}

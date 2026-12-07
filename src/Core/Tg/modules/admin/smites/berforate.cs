// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/berforate.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Fires an absurd amount of bullets at the target
// tg: code/modules/admin/smites/berforate.dm:2
// DEVIATION(DV217): input() becomes the tgui list prompt.
public partial class datum_smite_berforate : datum_smite
{
    // tg: code/modules/admin/smites/berforate.dm:10
    public override async DmTask<object> configure(client user = null)
    {
        DmList how_fucked_is_this_dude = Dm.list("A little", "A lot", "So fucking much", "FUCK THIS DUDE");
        hatred = await tgui_input_list(user, "How much do you hate this guy?", "Input", how_fucked_is_this_dude);
        // tg's input() in list cannot be cancelled; the tgui prompt can, and a cancelled smite does nothing
        if (hatred == null)
            return FALSE;
        return null;
    }

    // tg: code/modules/admin/smites/berforate.dm:14
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        if (!iscarbon(target))
        {
            to_chat(user, span_warning("This must be used on a carbon mob."), confidential: TRUE);
            return;
        }

        float repetitions = 0;
        float shots_per_limb_per_rep = 2;
        float damage = 0;
        switch (hatred as string)
        {
            case "A little":
                repetitions = 1;
                damage = 5;
                break;
            case "A lot":
                repetitions = 2;
                damage = 8;
                break;
            case "So fucking much":
                repetitions = 3;
                damage = 10;
                break;
            case "FUCK THIS DUDE":
                repetitions = 4;
                damage = 10;
                break;
        }

        mob_living_carbon dude = target as mob_living_carbon;
        DmList open_adj_turfs = get_adjacent_open_turfs(dude) as DmList;
        DmList wound_bonuses = Dm.list(15, 70, 110, 250);

        float delay_per_shot = 1;
        float delay_counter = 1;

        await dude.Immobilize(5 * SECONDS);
        for (float wound_bonus_rep = 1; wound_bonus_rep <= repetitions; wound_bonus_rep++)
        {
            foreach (obj_item_bodypart limb in Dm.each_cast<obj_item_bodypart>(dude.get_bodyparts()))
            {
                float shots_this_limb = 0;
                foreach (turf iter_turf in Dm.each_cast<turf>(shuffle(open_adj_turfs)))
                {
                    _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.firing_squad), dude, iter_turf, limb.body_zone, wound_bonuses[wound_bonus_rep], damage), delay_counter, file: "code/modules/admin/smites/berforate.dm", line: 46);
                    delay_counter += delay_per_shot;
                    shots_this_limb += 1;
                    if (shots_this_limb > shots_per_limb_per_rep)
                        break;
                }
            }
        }
    }
}

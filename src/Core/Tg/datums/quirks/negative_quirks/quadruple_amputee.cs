// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/quadruple_amputee.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/quadruple_amputee.dm:1
public partial class datum_quirk_quadruple_amputee : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/quadruple_amputee.dm:11
    public override async DmTask add_unique(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        await human_holder.del_and_replace_bodypart(Dm.@new<obj_item_bodypart_arm_left_robot_surplus>(), special: TRUE);
        await human_holder.del_and_replace_bodypart(Dm.@new<obj_item_bodypart_arm_right_robot_surplus>(), special: TRUE);
        await human_holder.del_and_replace_bodypart(Dm.@new<obj_item_bodypart_leg_left_robot_surplus>(), special: TRUE);
        await human_holder.del_and_replace_bodypart(Dm.@new<obj_item_bodypart_leg_right_robot_surplus>(), special: TRUE);
    }

    // tg: code/datums/quirks/negative_quirks/quadruple_amputee.dm:18
    public override DmTask post_add()
    {
        to_chat(quirk_holder, span_bolddanger(I18n.T("All your limbs have been replaced with surplus prosthetics. They are fragile and will easily come apart under duress. Additionally, you need to use a welding tool and cables to repair them, instead of sutures and regenerative mesh.")));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/quadruple_amputee.dm:22
    public override async DmTask remove(params object[] __extra)
    {
        if (QDELING(quirk_holder))
            return;

        var human_holder = quirk_holder as mob_living_carbon_human;
        await human_holder.reset_to_original_bodypart(BODY_ZONE_L_ARM);
        await human_holder.reset_to_original_bodypart(BODY_ZONE_R_ARM);
        await human_holder.reset_to_original_bodypart(BODY_ZONE_L_LEG);
        await human_holder.reset_to_original_bodypart(BODY_ZONE_R_LEG);
    }
}

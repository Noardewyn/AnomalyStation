// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the mega arachnid, a near-invisible ambusher that shows itself when it aggroes. Its controller and trees
// (mega_arachnid.bt.json and its combat subtree) are generated; its abilities are in mega_arachnid_abilities.cs. The var block is
// generated (D111).

//Large and powerful, but timid. It won't engage anything above 50 health, or anything without legcuffs.
//It can fire fleshy snares that legcuff anyone that it hits, making them look especially tasty to the arachnid.
// tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid.dm:3
public partial class mob_living_basic_mega_arachnid : mob_living_basic
{
    // tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid.dm:40  var/static/list/innate_actions (rules 10.6)
    private static ref DmList Initialize__innate_actions => ref TgState.Current.mob_living_basic_mega_arachnid__Initialize__innate_actions;

    // tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid.dm:38
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        grant_actions_by_list(Initialize__innate_actions);

        Waiting.NoSleep(AddElement(typeof(datum_element_swabable), CELL_LINE_TABLE_MEGA_ARACHNID, CELL_VIRUS_TABLE_GENERIC_MOB, 1, 5));
        Waiting.NoSleep(AddComponent(typeof(datum_component_seethrough_mob)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_appearance_on_aggro), Dm.named("alpha_on_aggro", 255), Dm.named("alpha_on_deaggro", alpha)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_tree_climber), Dm.named("climbing_distance", 15)));
        return result;
    }

    // tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid.dm:51
    public override async DmTask<object> Login()
    {
        object dot = await base.Login();
        if (!Dm.truthy(dot) || client == null)
            return FALSE;

        Dm.animate(this, Dm.named("alpha", 255), Dm.named("time", 2 * SECONDS)); //make them visible
        return dot;
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/jungle/mega_arachnid/mega_arachnid.dm:40
    internal DmList mob_living_basic_mega_arachnid__Initialize__innate_actions = Dm.list(
        Dm.kv(typeof(datum_action_cooldown_mob_cooldown_secrete_acid), BB_ARACHNID_SLIP),
        Dm.kv(typeof(datum_action_cooldown_spell_pointed_projectile_flesh_restraints), BB_ARACHNID_RESTRAIN));
}

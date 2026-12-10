// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/wiz_robe.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (gaps CL1, D333): the wizard hats' and robes' Initialize, so the station's costume kinds (the theatre's fake wizard hat and
// robe, the witch's and the tape ones) boot live: the casting clothing trait. The robes carry
// their fishing difficulty element. The paper robe conjures its stickmen.
// The var blocks are generated (D111).

// tg: code/modules/antagonists/wizard/equipment/wiz_robe.dm:1
public partial class obj_item_clothing_head_wizard : obj_item_clothing_head
{
    // tg: code/modules/antagonists/wizard/equipment/wiz_robe.dm:17
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_CASTING_CLOTHING, INNATE_TRAIT);
        Waiting.NoSleep(AddElement(typeof(datum_element_adjust_fishing_difficulty), fishing_modifier)); //A wizard always practices his casting (ba dum tsh)
        return dot;
    }
}

// tg: code/modules/antagonists/wizard/equipment/wiz_robe.dm:114
public partial class obj_item_clothing_suit_wizrobe : obj_item_clothing_suit
{
    // tg: code/modules/antagonists/wizard/equipment/wiz_robe.dm:131
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_CASTING_CLOTHING, INNATE_TRAIT);
        Waiting.NoSleep(AddElement(typeof(datum_element_adjust_fishing_difficulty), fishing_modifier)); //A wizard always practices his casting (ba dum tsh)
        return dot;
    }
}

// tg: code/modules/antagonists/wizard/equipment/wiz_robe.dm:279
public partial class obj_item_clothing_suit_wizrobe_paper : obj_item_clothing_suit_wizrobe
{
    // tg: code/modules/antagonists/wizard/equipment/wiz_robe.dm:287
    public override async DmTask<object> ui_action_click(mob user = null, object actiontype = null)
    {
        if (!ishuman(user))
            return null;

        if (!(summoning_cooldown <= world.time)) // !COOLDOWN_FINISHED(src, summoning_cooldown), inline
        {
            user.balloon_alert(user, I18n.T("robe recharging!"));
            return null;
        }

        await conjure_stickmen((mob_living_carbon_human)user);
        return null;
    }

    // tg: code/modules/antagonists/wizard/equipment/wiz_robe.dm:297
    public virtual async DmTask conjure_stickmen(mob_living_carbon_human summoner = null)
    {
        summoner.force_say();
        await summoner.say(I18n.T("Rise, my creation! Off your page into this realm!"), forced: "stickman summoning");
        playsound(this, Dm.resource("sound/effects/magic/summon_magic.ogg"), 50, TRUE, TRUE);

        mob_living stickman = Dm.@new<mob_living_basic_stickman_lesser>(get_turf(summoner));
        stickman.remove_faction(FACTION_NEUTRAL); //These bad boys shouldn't inherit the neutral faction from the crew

        summoning_cooldown = world.time + 3 * SECONDS; // COOLDOWN_START(src, summoning_cooldown, 3 SECONDS), inline
    }
}

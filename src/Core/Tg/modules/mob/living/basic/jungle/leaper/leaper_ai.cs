// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/jungle/leaper/leaper_ai.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The controller and the flop command are var blocks (generated); the tree is tg's compiled .bt.json (BehaviorTrees/).
// tg: code/modules/mob/living/basic/jungle/leaper/leaper_ai.dm:18
public partial class datum_pet_command_use_ability_bubble : datum_pet_command_use_ability
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_ai.dm:26
    public override object retrieve_command_text(atom living_pet = null, atom target = null)
    {
        return target == null ? null : I18n.T("signals [] to shoot a bubble towards []!", living_pet, target);
    }
}

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_ai.dm:29
public partial class datum_pet_command_untargeted_ability_blood_rain : datum_pet_command_untargeted_ability
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_ai.dm:37
    public override object retrieve_command_text(atom living_pet = null, atom target = null)
    {
        return I18n.T("signals [] to unleash a volley of rain!", living_pet);
    }
}

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_ai.dm:40
public partial class datum_pet_command_untargeted_ability_summon_toad : datum_pet_command_untargeted_ability
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_ai.dm:48
    public override object retrieve_command_text(atom living_pet = null, atom target = null)
    {
        return I18n.T("signals [] to summon some explosive frogs!", living_pet);
    }
}

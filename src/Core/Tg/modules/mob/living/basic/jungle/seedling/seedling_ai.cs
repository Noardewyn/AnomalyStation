// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/jungle/seedling/seedling_ai.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the meanie's two ability commands. The controllers (and their trees, seedling.bt.json and seedling_meanie.bt.json)
// are generated. The var blocks are generated (D111).

///pet commands
// tg: code/modules/mob/living/basic/jungle/seedling/seedling_ai.dm:20
public partial class datum_pet_command_use_ability_solarbeam : datum_pet_command_use_ability
{
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling_ai.dm:28
    public override object retrieve_command_text(atom living_pet = null, atom target = null)
    {
        return target == null ? null : I18n.T("signals [] to use a solar beam on []!", living_pet, target);
    }
}

// tg: code/modules/mob/living/basic/jungle/seedling/seedling_ai.dm:32
public partial class datum_pet_command_use_ability_rapidseeds : datum_pet_command_use_ability
{
    // tg: code/modules/mob/living/basic/jungle/seedling/seedling_ai.dm:40
    public override object retrieve_command_text(atom living_pet = null, atom target = null)
    {
        return target == null ? null : I18n.T("signals [] to unleash a volley of seeds on []!", living_pet, target);
    }
}

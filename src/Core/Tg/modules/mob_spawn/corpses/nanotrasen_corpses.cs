// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob_spawn/corpses/nanotrasen_corpses.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the CentCom intern corpse of the comms intern event; the other corpses of the file only change vars. The var block is generated.

// tg: code/modules/mob_spawn/corpses/nanotrasen_corpses.dm:52
public partial class obj_effect_mob_spawn_corpse_human_intern : obj_effect_mob_spawn_corpse_human
{
    // tg: code/modules/mob_spawn/corpses/nanotrasen_corpses.dm:57
    public override void special(mob_living spawned_mob = null, mob mob_possessor = null, object apply_prefs = null)
    {
        base.special(spawned_mob, mob_possessor, apply_prefs);
        var spawned_human = spawned_mob as mob_living_carbon_human;
        spawned_human.gender = MALE; //we're making it canon babies
        Waiting.NoSleep(spawned_human.update_body());
    }
}

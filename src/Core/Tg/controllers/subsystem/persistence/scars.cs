// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/scars.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: at the round's end every joined player who plays their own character with the persistent scars preference
// keeps that character's scars for its next round (human_helpers.dm:222); a dead or swapped character's slot is wiped.
public partial class datum_controller_subsystem_persistence
{
    ///Saves all scars for everyone's original characters
    // tg: code/controllers/subsystem/persistence/scars.dm:2
    public virtual async DmTask save_scars()
    {
        foreach (object i in Dm.each(GLOB.joined_player_list))
        {
            var ending_human = get_mob_by_ckey(i) as mob_living_carbon_human;
            if (ending_human == null || !Dm.truthy(ending_human.mind?.original_character_slot_index) || !Dm.truthy(ending_human.client?.prefs.read_preference(typeof(datum_preference_toggle_persistent_scars))))
                continue;

            var original_human = ending_human.mind.original_character?.resolve() as mob_living_carbon_human;

            if (original_human == null)
                continue;

            if (original_human.stat == DEAD || !Dm.truthy(original_human.all_scars) || original_human != ending_human)
                await original_human.save_persistent_scars(TRUE);
            else
                await original_human.save_persistent_scars();
        }
    }
}

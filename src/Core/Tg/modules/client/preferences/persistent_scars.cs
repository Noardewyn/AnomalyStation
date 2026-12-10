// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/persistent_scars.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the character's Persistent Scars toggle. The scars' save and load (human_helpers.dm:149-240, persistence/scars.dm)
// read it from the client's preferences when they need it.
// tg: code/modules/client/preferences/persistent_scars.dm:2
public partial class datum_preference_toggle_persistent_scars : datum_preference_toggle
{
    // tg: code/modules/client/preferences/persistent_scars.dm:7
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        // This proc doesn't do anything, due to the nature of persistent scars, we ALWAYS need to have a client to be able to use them properly. Or at the very least, a ckey.
        // So we don't need to store this anywhere else, we simply search the preference when we need it.
        return;
    }
}

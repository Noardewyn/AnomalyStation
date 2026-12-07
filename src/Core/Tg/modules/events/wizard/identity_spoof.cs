// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/identity_spoof.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/identity_spoof.dm:10
public partial class datum_round_event_control_wizard_identity_spoof : datum_round_event_control_wizard
{
    // tg: code/modules/events/wizard/identity_spoof.dm:8
    public override object can_spawn_event(object players_amt = null, float? allow_magic = null)
    {
        object eligible = base.can_spawn_event(players_amt, allow_magic);
        if (!Dm.truthy(eligible))
            return eligible;
        return GLOB.current_anonymous_theme == null ? TRUE : FALSE;
    }
}

// tg: code/modules/events/wizard/identity_spoof.dm:19
public partial class datum_round_event_wizard_identity_spoof : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/identity_spoof.dm:17
    public override async DmTask<object> start()
    {
        if (GLOB.current_anonymous_theme != null)
        {
            qdel(GLOB.current_anonymous_theme);
            GLOB.current_anonymous_theme = null;
        }
        GLOB.current_anonymous_theme = (datum_anonymous_theme_wizards)await Dm.new_async(typeof(datum_anonymous_theme_wizards), TRUE, TRUE);
        return null;
    }
}

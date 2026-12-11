// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/accessibility.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

// PARTIAL (M10 slice F): the double-click toggle (examine and the sleep button read it), the stair indicator toggle (D325: the stairs
// read it), the darkened flash (a flash and a heart attack read it) and the recoil multiplier (a gun's recoil reads it); the screen-shake
// preference is read where its callers are.

/// When toggled, being flashed will show a dark screen rather than a light one.
// tg: code/modules/client/preferences/accessibility.dm:3
public partial class datum_preference_toggle_darkened_flash : datum_preference_toggle
{
}

/// When toggled, removes some double-click reliant actions.
// tg: code/modules/client/preferences/accessibility.dm:16
public partial class datum_preference_toggle_remove_double_click : datum_preference_toggle
{
}

// tg: code/modules/client/preferences/accessibility.dm:23
public partial class datum_preference_numeric_min_recoil_multiplier : datum_preference_numeric
{
    // tg: code/modules/client/preferences/accessibility.dm:29
    public override object create_default_value()
    {
        return 100;
    }
}

/// When toggled, enables staircase indicators
// tg: code/modules/client/preferences/accessibility.dm:33 (D325: the stairs read it)
public partial class datum_preference_toggle_stair_indicator : datum_preference_toggle
{
    // tg: code/modules/client/preferences/accessibility.dm:39
    public override void apply_to_client_updated(client client = null, object value = null)
    {
        if (Dm.truthy(value) || !GlobalProcs.isliving(client.mob)) // only hide, showing is more trouble than it's worth
            return;

        object climber_ref = GlobalProcs.WEAKREF(client.mob);
        foreach (obj_structure_stairs stair in Dm.each<obj_structure_stairs>(GLOB.stairs))
            stair.clear_climber_image(climber_ref as datum_weakref);
    }
}

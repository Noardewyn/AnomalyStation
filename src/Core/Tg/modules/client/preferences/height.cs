// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/height.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated (D111).

// tg: code/modules/client/preferences/height.dm:3
public partial class datum_preference_choiced_mob_height : datum_preference_choiced
{
    // tg: code/modules/client/preferences/height.dm:1  #define DEFAULT_HEIGHT "Average" (file-local, #undef at :37)
    private const string DEFAULT_HEIGHT = "Average";

    // tg: code/modules/client/preferences/height.dm:17
    public override DmList init_possible_values()
    {
        return assoc_to_keys(height_to_actual) as DmList;
    }

    // tg: code/modules/client/preferences/height.dm:20
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        // tg falls back to the text DEFAULT_HEIGHT, never reached: a choiced value is always one of height_to_actual's keys
        object actual = height_to_actual[value];
        Waiting.NoSleep(target.set_mob_height(Dm.truthy(actual) ? Dm.num(actual) : Dm.num(height_to_actual[DEFAULT_HEIGHT])));
    }

    // tg: code/modules/client/preferences/height.dm:23
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (Dm.truthy(highest_priority_job_is(preferences, Dm.list(typeof(datum_job_cyborg), typeof(datum_job_ai)))))
            return FALSE;
        if (Dm.@in(Dm.initial(typeof(datum_quirk_settler), (datum_quirk p) => p.name), preferences.all_quirks))
            return FALSE;
        if (Dm.@in(Dm.initial(typeof(datum_quirk_spacer_born), (datum_quirk p) => p.name), preferences.all_quirks))
            return FALSE;
        return base.is_accessible(preferences);
    }

    // tg: code/modules/client/preferences/height.dm:32
    public override object create_default_value()
    {
        return DEFAULT_HEIGHT;
    }
}

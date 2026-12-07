// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/magical_rain.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/magical_rain.dm:15
public partial class datum_round_event_wizard_magical_rain : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/magical_rain.dm:15
    public override async DmTask<object> start()
    {
        foreach (var wizard in Dm.each<mob_living>(GLOB.alive_mob_list))
        {
            if (Dm.truthy(wizard.mind?.has_antag_datum(typeof(datum_antagonist_wizard))) && !HAS_TRAIT_FROM(wizard, TRAIT_RAINSTORM_IMMUNE, MAGIC_TRAIT))
            {
                ADD_TRAIT(wizard, TRAIT_RAINSTORM_IMMUNE, MAGIC_TRAIT);
                to_chat(wizard, span_reallybig(span_hypnophrase(I18n.T("You feel a magical force giving you resistance to rain!"))));
            }
        }
        if (!Dm.truthy(started))
        {
            started = TRUE;
            SSweather.run_weather(typeof(datum_weather_particle_rain_storm_wizard));
        }
        return null;
    }

    // tg: code/modules/events/wizard/magical_rain.dm:26
    public override async DmTask end()
    {
        foreach (var wizard in Dm.each<mob_living>(GLOB.alive_mob_list))
        {
            if (Dm.truthy(wizard.mind?.has_antag_datum(typeof(datum_antagonist_wizard))) && HAS_TRAIT_FROM(wizard, TRAIT_RAINSTORM_IMMUNE, MAGIC_TRAIT))
            {
                REMOVE_TRAIT(wizard, TRAIT_RAINSTORM_IMMUNE, MAGIC_TRAIT);
                to_chat(wizard, span_notice(I18n.T("You feel your magical resistance to rain fade!")));
            }
        }
    }
}

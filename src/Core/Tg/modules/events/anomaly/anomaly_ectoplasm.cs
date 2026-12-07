// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/anomaly/anomaly_ectoplasm.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Gaps E1a (D327): the whole file but its admin option, the admin's override of the outburst's power and orbiters
// (/datum/event_admin_setup/anomaly_ectoplasm: the admins' Trigger Event panel, D275), which alone sets the overrides. The var blocks
// are generated (D111).

// tg: code/modules/events/anomaly/anomaly_ectoplasm.dm:17
public partial class datum_round_event_anomaly_anomaly_ectoplasm : datum_round_event_anomaly
{
    // tg: code/modules/events/anomaly/anomaly_ectoplasm.dm:26
    public override async DmTask<object> start()
    {
        if (!Dm.truthy(effect_override) || !Dm.truthy(orbit_override))
            return await base.start(); //If we provide no override, just run the usual startup.

        var anomaly_turf = await placer.findValidTurf(impact_area) as turf;
        obj_effect_anomaly_ectoplasm newAnomaly = null;
        if (anomaly_turf != null)
        {
            newAnomaly = Dm.@new(anomaly_path, anomaly_turf) as obj_effect_anomaly_ectoplasm;
            newAnomaly.override_ghosts = TRUE;
            newAnomaly.effect_power = Dm.num(effect_override);
            newAnomaly.ghosts_orbiting = Dm.num(orbit_override);
            newAnomaly.intensity_update();
        }
        if (newAnomaly != null)
            announce_to_ghosts(newAnomaly);
        return null;
    }

    // tg: code/modules/events/anomaly/anomaly_ectoplasm.dm:41
    public override async DmTask announce__proc(object fake = null)
    {
        if (impact_area == null)
            impact_area = placer.findValidArea() as area;
        priority_announce(Dm.text("Paranormal ectoplasmic outburst detected on [] [].", ANOMALY_ANNOUNCE_HARMFUL_TEXT, impact_area.name), "Anomaly Alert");
    }
}

// tg: code/modules/events/anomaly/anomaly_ectoplasm.dm:46
public partial class datum_event_admin_setup_anomaly_ectoplasm : datum_event_admin_setup
{
    // PORT: the generated var block types the untyped `chosen_effect` as a typepath, so the text choice and the number made of it live here
    private object chosen_effect_choice, chosen_effect_value;

    // tg: code/modules/events/anomaly/anomaly_ectoplasm.dm:1  #define ANOMALY_INTENSITY_MINOR, ANOMALY_INTENSITY_MODERATE, ANOMALY_INTENSITY_MAJOR
    private const string ANOMALY_INTENSITY_MINOR = "Minor Intensity";
    private const string ANOMALY_INTENSITY_MODERATE = "Moderate Intensity";
    private const string ANOMALY_INTENSITY_MAJOR = "Major Intensity";

    // tg: code/modules/events/anomaly/anomaly_ectoplasm.dm:52
    public override async DmTask<object> prompt_admins()
    {
        if (Dm.eq(await tgui_alert(usr, "Override the anomaly effect and power?", "You'll be ruining the authenticity.", Dm.list("Yes", "No")), "Yes"))
        {
            DmList power_values = Dm.list(ANOMALY_INTENSITY_MINOR, ANOMALY_INTENSITY_MODERATE, ANOMALY_INTENSITY_MAJOR);
            chosen_effect_choice = await tgui_input_list(usr, "Provide effect override", "Criiiiinge.", power_values);
            if (!Dm.truthy(chosen_effect_choice))
                return ADMIN_CANCEL_EVENT;
            ghost_override = await tgui_input_number(usr, "How many ghosts do you want simulate orbiting your anomaly? (determines the effect radius).", "Seriously, CRINGE.", 0, 20, 1);
            if (!Dm.truthy(ghost_override))
                return ADMIN_CANCEL_EVENT;
        }
        switch (Dm.str(chosen_effect_choice)) //Converts the text choice into a number for the anomaly to use
        {
            case ANOMALY_INTENSITY_MINOR:
                chosen_effect_value = 10;
                break;
            case ANOMALY_INTENSITY_MODERATE:
                chosen_effect_value = 35;
                break;
            case ANOMALY_INTENSITY_MAJOR:
                chosen_effect_value = 50;
                break;
        }
        return null;
    }

    // tg: code/modules/events/anomaly/anomaly_ectoplasm.dm:71
    public override object apply_to_event(datum_round_event @event = null)
    {
        var ectoplasm = (datum_round_event_anomaly_anomaly_ectoplasm)@event;
        ectoplasm.effect_override = chosen_effect_value;
        ectoplasm.orbit_override = ghost_override;
        return null;
    }
}

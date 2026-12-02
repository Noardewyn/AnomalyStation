// Translated from tgstation (snapshot 1d99bd7f): code/modules/vehicles/bicycle.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the bicycle (its riding component in riding_vehicle.cs), fried for good by a tesla zap or the supermatter's arc,
// and welded back to health while it is not fried. The var block is generated (D111).

// tg: code/modules/vehicles/bicycle.dm:1
public partial class obj_vehicle_ridden_bicycle : obj_vehicle_ridden
{
    // tg: code/modules/vehicles/bicycle.dm:9
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), typeof(datum_component_riding_vehicle_bicycle)));
        return dot;
    }

    // tg: code/modules/vehicles/bicycle.dm:13
    public override async DmTask<object> zap_act(object power = null, object zap_flags = null) // :::^^^)))
    {
        //This didn't work for 3 years because none ever tested it I hate life
        name = I18n.T("fried bicycle");
        desc = I18n.T("Well spent.");
        color = rgb(63, 23, 4);
        can_buckle = FALSE;
        fried = TRUE;
        object dot = await base.zap_act(power, zap_flags);
        foreach (mob_living m in Dm.each_cast<mob_living>(buckled_mobs))
            await unbuckle_mob(m, 1);
        return dot;
    }

    // tg: code/modules/vehicles/bicycle.dm:24
    public override async DmTask<object> welder_act(mob_living user = null, obj_item W = null)
    {
        if (Dm.truthy(user.combat_mode))
            return null;
        if (Dm.truthy(fried))
            balloon_alert(user, I18n.T("it's fried!"));
        if (Dm.truthy(DOING_INTERACTION(user, this)))
        {
            balloon_alert(user, I18n.T("you're already repairing it!"));
            return TRUE;
        }
        if (Dm.num(atom_integrity) >= max_integrity)
        {
            balloon_alert(user, I18n.T("it's not damaged!"));
            return TRUE;
        }
        if (!Dm.truthy(W.tool_start_check(user, amount: 1, heat_required: HIGH_TEMPERATURE_REQUIRED)))
            return TRUE;
        user.balloon_alert_to_viewers(I18n.T("started welding []", this), I18n.T("started repairing []", this));
        audible_message(span_hear(I18n.T("You hear welding.")));
        bool did_the_thing = false;
        while (Dm.num(atom_integrity) < max_integrity)
        {
            if (Dm.truthy(await W.use_tool(this, user, 2.5f * SECONDS, volume: 50, extra_checks: Dm.@new<datum_callback>(this, nameof(can_still_fix)))))
            {
                did_the_thing = true;
                atom_integrity = Dm.num(atom_integrity) + Dm.min(10, max_integrity - Dm.num(atom_integrity));
                audible_message(span_hear(I18n.T("You hear welding.")));
            }
            else
                break;
        }
        if (did_the_thing)
            user.balloon_alert_to_viewers(I18n.T("[] repaired []", Dm.num(atom_integrity) >= max_integrity ? I18n.T("fully") : I18n.T("partially"), this));
        else
            user.balloon_alert_to_viewers(I18n.T("stopped welding []", this), I18n.T("interrupted the repair!"));
        return TRUE;
    }

    ///can we still fix the bike lol
    // tg: code/modules/vehicles/bicycle.dm:55
    public virtual object can_still_fix()
    {
        return !Dm.truthy(fried) ? TRUE : FALSE;
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/modules/atmospherics/machinery/air_alarm/air_alarm_contextual_tips.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the air alarm's screentips for the tools of its construction states.

// tg: code/modules/atmospherics/machinery/air_alarm/_air_alarm.dm:1
public partial class obj_machinery_airalarm : obj_machinery
{
    // tg: code/modules/atmospherics/machinery/air_alarm/air_alarm_contextual_tips.dm:1
    public override object add_context(atom source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        object dot = base.add_context(source, context, held_item, user);
        if (held_item == null)
            return dot;

        if (Dm.eq(held_item.tool_behaviour, TOOL_CROWBAR))
        {
            if (Dm.eq(buildstage, AIR_ALARM_BUILD_NO_WIRES))
                context[SCREENTIP_CONTEXT_LMB] = "Pry out Electronics";
        }
        else if (Dm.eq(held_item.tool_behaviour, TOOL_SCREWDRIVER) && Dm.eq(buildstage, AIR_ALARM_BUILD_COMPLETE))
            context[SCREENTIP_CONTEXT_LMB] = Dm.truthy(panel_open) ? "Expose wires" : "Unexpose wires";
        else if (Dm.eq(held_item.tool_behaviour, TOOL_WIRECUTTER))
        {
            if (Dm.truthy(panel_open))
                context[SCREENTIP_CONTEXT_LMB] = "Manipulate wires";
        }
        else if (Dm.eq(held_item.tool_behaviour, TOOL_WRENCH))
        {
            if (Dm.eq(buildstage, AIR_ALARM_BUILD_NO_CIRCUIT))
                context[SCREENTIP_CONTEXT_LMB] = "Detatch Alarm";
        }
        return CONTEXTUAL_SCREENTIP_SET;
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/atmosdebug.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. BLACKBOX_LOG_ADMIN_VERB at the start of each verb: the blackbox (not translated).

// tg: code/modules/admin/verbs/atmosdebug.dm:2  ADMIN_VERB(atmos_debug, R_DEBUG, "Check Plumbing", "Verifies the integrity of the plumbing network.", ADMIN_CATEGORY_MAPPING)
public partial class datum_admin_verb_atmos_debug : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        //all plumbing - yes, some things might get stated twice, doesn't matter.
        foreach (obj_machinery_atmospherics_components pipe in Dm.each_cast<obj_machinery_atmospherics_components>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_atmospherics_components))))
        {
            if (Dm.truthy(pipe.z) && (!Dm.truthy(pipe.nodes) || !Dm.truthy(pipe.nodes.len) || Dm.@in(null, pipe.nodes)))
                to_chat(user, Dm.text("Unconnected [] located at []", pipe.name, ADMIN_VERBOSEJMP(pipe)), confidential: TRUE);
        }

        //Pipes
        foreach (obj_machinery_atmospherics_pipe pipe in Dm.each_cast<obj_machinery_atmospherics_pipe>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_atmospherics_pipe))))
        {
            if (pipe is obj_machinery_atmospherics_pipe_smart || pipe is obj_machinery_atmospherics_pipe_layer_manifold || pipe is obj_machinery_atmospherics_pipe_multiz)
                continue;
            if (Dm.truthy(pipe.z) && (!Dm.truthy(pipe.nodes) || !Dm.truthy(pipe.nodes.len) || Dm.@in(null, pipe.nodes)))
                to_chat(user, Dm.text("Unconnected [] located at []", pipe.name, ADMIN_VERBOSEJMP(pipe)), confidential: TRUE);
        }

        //Nodes
        foreach (obj_machinery_atmospherics node1 in Dm.each_cast<obj_machinery_atmospherics>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_atmospherics))))
        {
            foreach (obj_machinery_atmospherics node2 in Dm.each<obj_machinery_atmospherics>(node1.nodes))
            {
                if (!Dm.@in(node1, node2.nodes))
                    to_chat(user, Dm.text("One-way connection in [] located at []", node1.name, ADMIN_VERBOSEJMP(node1)), confidential: TRUE);
            }
        }
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/atmosdebug.dm:24  ADMIN_VERB(power_debug, R_DEBUG, "Check Power", "Verifies the integrity of the power network.", ADMIN_CATEGORY_MAPPING)
public partial class datum_admin_verb_power_debug : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList results = Dm.list();

        foreach (datum_powernet PN in Dm.each<datum_powernet>(SSmachines.powernets))
        {
            if (!Dm.truthy(PN.nodes) || !Dm.truthy(PN.nodes.len))
            {
                if (Dm.truthy(PN.cables) && PN.cables.len > 1)
                {
                    var C = PN.cables[1] as obj_structure_cable;
                    Dm.append(ref results, Dm.text("Powernet with no nodes! Example cable at []", ADMIN_VERBOSEJMP(C)));
                }
            }

            if (!Dm.truthy(PN.cables) || PN.cables.len < 10)
            {
                if (Dm.truthy(PN.cables) && PN.cables.len > 1)
                {
                    var C = PN.cables[1] as obj_structure_cable;
                    Dm.append(ref results, Dm.text("Powernet with fewer than 10 cables! Example cable at []", ADMIN_VERBOSEJMP(C)));
                }
            }
        }

        foreach (turf T in Dm.each<turf>(world))
        {
            float cable_layers = 0; //cache all cable layers (which are bitflags) present
            foreach (obj_structure_cable C in Dm.each<obj_structure_cable>(T.contents))
            {
                if (Dm.truthy(Dm.bitand(cable_layers, C.cable_layer)))
                    Dm.append(ref results, Dm.text("Doubled wire at []", ADMIN_VERBOSEJMP(C)));
                else
                    cable_layers = Dm.num(Dm.bitor(cable_layers, C.cable_layer));
            }
            var term = Dm.locate<obj_machinery_power_terminal>(T.contents);
            if (term != null)
            {
                var C = Dm.locate<obj_structure_cable>(T.contents);
                if (C == null)
                    Dm.append(ref results, Dm.text("Unwired terminal at []", ADMIN_VERBOSEJMP(term)));
            }
        }
        // DEVIATION(DV1043): tg's to_chat of an empty text is a CRASH, which a power network without problems made; the admin is told instead
        if (!Dm.truthy(results.len))
            Dm.append(ref results, "No problems found in the power network.");
        to_chat(user, Dm.text("[]", results.Join("\n")), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

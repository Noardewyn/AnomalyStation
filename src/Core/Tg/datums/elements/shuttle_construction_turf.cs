// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/shuttle_construction_turf.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the element a turf gets (through the trait of a shuttle construction lattice) while it is part of an incomplete
// shuttle frame. The var block is generated.

/// Element used to track the conditions for a turf being part of an incomplete shuttle frame
// tg: code/datums/elements/shuttle_construction_turf.dm:2
public partial class datum_element_shuttle_construction_turf : datum_element
{
    // tg: code/datums/elements/shuttle_construction_turf.dm:5
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);
        if (!(target is turf))
            return ELEMENT_INCOMPATIBLE;
        RegisterSignal(target, COMSIG_TURF_CHANGE, nameof(pre_turf_changed));
        RegisterSignal(target, COMSIG_TURF_ATTEMPT_LATTICE_REPLACEMENT, nameof(pre_lattice_replacement));
        RegisterSignal(target, COMSIG_TURF_ADDED_TO_SHUTTLE, nameof(on_turf_added_to_shuttle));
        ADD_TRAIT(get_area(target), TRAIT_HAS_SHUTTLE_CONSTRUCTION_TURF, REF(target));
        if (!Dm.truthy(GLOB.shuttle_frames_by_turf[target]))
            assign_shuttle_construction_turf_to_frame((turf)target);
        return dot;
    }

    // tg: code/datums/elements/shuttle_construction_turf.dm:16
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        UnregisterSignal(source, Dm.list(COMSIG_TURF_CHANGE, COMSIG_TURF_ATTEMPT_LATTICE_REPLACEMENT, COMSIG_TURF_ADDED_TO_SHUTTLE, SIGNAL_REMOVETRAIT(TRAIT_SHUTTLE_CONSTRUCTION_TURF)));
        REMOVE_TRAIT(get_area(source), TRAIT_HAS_SHUTTLE_CONSTRUCTION_TURF, REF(source));
        datum_shuttle_frame frame = GLOB.shuttle_frames_by_turf[source] as datum_shuttle_frame;
        frame.remove_turf((turf)source);
        return dot;
    }

    ///Changing or destroying the turf detaches the element, also we need to reapply the traits since they don't get passed down.
    // tg: code/datums/elements/shuttle_construction_turf.dm:24
    [SignalHandler]
    public virtual void pre_turf_changed(turf source = null, object path = null, DmList new_baseturfs = null, object flags = null, DmList post_change_callbacks = null)
    {
        DmList old_trait_sources = GET_TRAIT_SOURCES(source, TRAIT_SHUTTLE_CONSTRUCTION_TURF) as DmList;
        old_trait_sources = old_trait_sources.Copy();
        Dm.append(ref post_change_callbacks, Dm.@new<datum_callback>(this, nameof(post_turf_changed), old_trait_sources));
        datum_shuttle_frame frame = GLOB.shuttle_frames_by_turf[source] as datum_shuttle_frame;
        frame.possibly_valid_changing_turfs[source] = TRUE;
    }

    // tg: code/datums/elements/shuttle_construction_turf.dm:32
    [SignalHandler]
    public virtual void pre_lattice_replacement(turf source = null, DmList post_successful_replacement_callbacks = null)
    {
        Dm.append(ref post_successful_replacement_callbacks, Dm.@new<datum_callback>(this, nameof(register_lattice)));
    }

    // tg: code/datums/elements/shuttle_construction_turf.dm:36
    public virtual async DmTask post_turf_changed(DmList trait_sources = null, turf new_turf = null)
    {
        datum_shuttle_frame frame = GLOB.shuttle_frames_by_turf[new_turf] as datum_shuttle_frame;
        Dm.remove(frame.possibly_valid_changing_turfs, new_turf);
        if (isfloorturf(new_turf) || iswallturf(new_turf))
            Dm.combine(ref trait_sources, ELEMENT_TRAIT(type));
        else
            Dm.remove(ref trait_sources, ELEMENT_TRAIT(type));
        if (Dm.truthy(length(trait_sources)))
        {
            foreach (object source in Dm.each(trait_sources))
                await new_turf.AddElementTrait(TRAIT_SHUTTLE_CONSTRUCTION_TURF, source, type);
        }
        else
            frame.remove_turf(new_turf);
    }

    // tg: code/datums/elements/shuttle_construction_turf.dm:49
    public virtual async DmTask register_lattice(obj_structure_lattice new_lattice = null)
    {
        await new_lattice.AddElement(typeof(datum_element_shuttle_construction_lattice));
    }

    // tg: code/datums/elements/shuttle_construction_turf.dm:52
    [SignalHandler]
    public virtual void on_turf_added_to_shuttle(turf source = null)
    {
        REMOVE_TRAIT(source, TRAIT_SHUTTLE_CONSTRUCTION_TURF, ELEMENT_TRAIT(type));
    }
}

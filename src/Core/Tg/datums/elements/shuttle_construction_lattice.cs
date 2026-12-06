// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/shuttle_construction_lattice.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the element on a lattice built from shuttle rods that marks its turf as part of an incomplete shuttle frame
// (shuttle_construction_turf.cs). The var block is generated.

/// Element used to specify that a lattice is part of an incomplete shuttle frame
// tg: code/datums/elements/shuttle_construction_lattice.dm:2
public partial class datum_element_shuttle_construction_lattice : datum_element
{
    // tg: code/datums/elements/shuttle_construction_lattice.dm:6
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);
        if (!(target is obj_structure_lattice))
            return ELEMENT_INCOMPATIBLE;
        obj_structure_lattice target_lattice = (obj_structure_lattice)target;
        turf target_turf = target_lattice.loc as turf;
        if (target_turf == null)
            return ELEMENT_INCOMPATIBLE;
        await target_turf.AddElementTrait(TRAIT_SHUTTLE_CONSTRUCTION_TURF, REF(target), typeof(datum_element_shuttle_construction_turf));
        lattices_by_turf[target_turf] = target;
        RegisterSignal(target, COMSIG_ATOM_EXAMINE, nameof(on_examined));
        RegisterSignal(target, COMSIG_MOVABLE_MOVED, nameof(on_moved));
        RegisterSignal(target, COMSIG_LATTICE_PRE_REPLACE_WITH_CATWALK, nameof(on_replacing_with_catwalk));
        RegisterSignal(target_turf, COMSIG_TURF_ADDED_TO_SHUTTLE, nameof(on_turf_added_to_shuttle));
        return dot;
    }

    // tg: code/datums/elements/shuttle_construction_lattice.dm:20
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        turf source_turf = (source as atom_movable)?.loc as turf;
        if (source_turf != null)
        {
            REMOVE_TRAIT(source_turf, TRAIT_SHUTTLE_CONSTRUCTION_TURF, REF(source));
            Dm.remove(lattices_by_turf, source_turf);
            UnregisterSignal(source_turf, COMSIG_TURF_ADDED_TO_SHUTTLE);
        }
        UnregisterSignal(source, Dm.list(COMSIG_ATOM_EXAMINE, COMSIG_MOVABLE_MOVED, COMSIG_LATTICE_PRE_REPLACE_WITH_CATWALK));
        return dot;
    }

    // tg: code/datums/elements/shuttle_construction_lattice.dm:29
    [SignalHandler]
    public virtual void on_examined(obj source = null, mob user = null, DmList examine_list = null)
    {
        Dm.append(ref examine_list, span_notice(I18n.T("Cutting this [] will <i>ruin the treatment that makes it suitable for shuttle construction</i>.", source.name)));
    }

    // tg: code/datums/elements/shuttle_construction_lattice.dm:33
    [SignalHandler]
    public virtual void on_moved(obj source = null, atom old_loc = null)
    {
        object trait_source = REF(source);
        if (isturf(old_loc))
        {
            REMOVE_TRAIT(old_loc, TRAIT_SHUTTLE_CONSTRUCTION_TURF, trait_source);
            UnregisterSignal(old_loc, COMSIG_TURF_ADDED_TO_SHUTTLE);
            Dm.remove(lattices_by_turf, old_loc);
        }
        turf new_turf = source.loc as turf;
        if (new_turf != null)
        {
            Waiting.NoSleep(new_turf.AddElementTrait(TRAIT_SHUTTLE_CONSTRUCTION_TURF, trait_source, typeof(datum_element_shuttle_construction_turf)));
            RegisterSignal(new_turf, COMSIG_TURF_ADDED_TO_SHUTTLE, nameof(on_turf_added_to_shuttle));
            lattices_by_turf[new_turf] = source;
        }
    }

    // tg: code/datums/elements/shuttle_construction_lattice.dm:46
    [SignalHandler]
    public virtual void on_replacing_with_catwalk(obj source = null, DmList callbacks = null)
    {
        Dm.append(ref callbacks, Dm.@new<datum_callback>(this, nameof(register_catwalk)));
    }

    // tg: code/datums/elements/shuttle_construction_lattice.dm:50
    public virtual async DmTask register_catwalk(obj_structure_lattice_catwalk new_catwalk = null)
    {
        await new_catwalk.AddElement(typeof(datum_element_shuttle_construction_lattice));
    }

    // tg: code/datums/elements/shuttle_construction_lattice.dm:53
    public virtual void on_turf_added_to_shuttle(turf source = null)
    {
        obj_structure_lattice turf_lattice = lattices_by_turf[source] as obj_structure_lattice;
        turf_lattice?.RemoveElement(typeof(datum_element_shuttle_construction_lattice));
    }
}

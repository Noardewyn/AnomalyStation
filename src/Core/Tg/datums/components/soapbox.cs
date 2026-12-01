// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/soapbox.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: whoever stands on a crate's tile speaks in the soapbox span (the chat's big bold line). The var block is
// generated; the static loc_connections is a TgState field (rules 10.6).

// tg: code/datums/components/soapbox.dm:1
public partial class datum_component_soapbox : datum_component
{
    /// Gives atoms moving over us the soapbox speech and takes it away when they leave
    // tg: code/datums/components/soapbox.dm:5  var/static/list/loc_connections
    private static ref DmList loc_connections => ref TgState.Current.datum_component_soapbox__loc_connections;

    // tg: code/datums/components/soapbox.dm:10
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        if (!ismovable(parent))
            return COMPONENT_INCOMPATIBLE;
        await add_connect_loc_behalf_to_parent();
        RegisterSignal(parent, COMSIG_MOVABLE_MOVED, nameof(parent_moved));
        return null;
    }

    ///Applies loud speech to our movable when entering the turf our parent is on
    // tg: code/datums/components/soapbox.dm:17
    [SignalHandler]
    public virtual void on_loc_entered(datum source = null, atom_movable soapbox_arrive = null, params object[] __extra)
    {
        if (!isliving(soapbox_arrive))
            return;
        if (QDELETED(soapbox_arrive))
            return;
        RegisterSignal(soapbox_arrive, COMSIG_MOB_SAY, nameof(soapbox_speech));
        LAZYADD(ref soapboxers, soapbox_arrive);
    }

    ///Takes away loud speech from our movable when it leaves the turf our parent is on
    // tg: code/datums/components/soapbox.dm:27
    [SignalHandler]
    public virtual void on_loc_exited(datum source = null, atom_movable soapbox_leave = null, params object[] __extra)
    {
        if (Dm.@in(soapbox_leave, soapboxers))
        {
            UnregisterSignal(soapbox_leave, COMSIG_MOB_SAY);
            LAZYREMOVE(ref soapboxers, soapbox_leave);
        }
    }

    ///We don't want our soapboxxer to keep their loud say if the parent is moved out from under them
    // tg: code/datums/components/soapbox.dm:34
    [SignalHandler]
    public virtual void parent_moved(datum source = null, params object[] __extra)
    {
        foreach (atom_movable loud in Dm.each<atom_movable>(soapboxers))
            UnregisterSignal(loud, COMSIG_MOB_SAY);
        soapboxers = null; // LAZYNULL(soapboxers)
    }

    ///Gives a mob a unique say span
    // tg: code/datums/components/soapbox.dm:41
    [SignalHandler]
    public virtual void soapbox_speech(datum source = null, DmList speech_args = null)
    {
        Dm.combine_at(speech_args, SPEECH_SPANS, SPAN_SOAPBOX);
    }

    // tg: code/datums/components/soapbox.dm:45
    public virtual async DmTask add_connect_loc_behalf_to_parent()
    {
        await AddComponent(typeof(datum_component_connect_loc_behalf), parent, loc_connections);
    }
}

public sealed partial class TgState
{
    // tg: code/datums/components/soapbox.dm:5  /datum/component/soapbox's var/static/list/loc_connections
    internal DmList datum_component_soapbox__loc_connections = Dm.list(
        Dm.kv(COMSIG_ATOM_ENTERED, nameof(datum_component_soapbox.on_loc_entered)),
        Dm.kv(COMSIG_ATOM_EXITED, nameof(datum_component_soapbox.on_loc_exited)));
}

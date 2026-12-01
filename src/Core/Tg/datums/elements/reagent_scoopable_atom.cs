// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/reagent_scoopable_atom.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: an open container used on the atom scoops five to ten units of its reagent (the water turfs' water, the
// beach's salt water, the hot spring's mineral water). The var block is generated.

// tg: code/datums/elements/reagent_scoopable_atom.dm:1
public partial class datum_element_reagent_scoopable_atom : datum_element
{
    // tg: code/datums/elements/reagent_scoopable_atom.dm:6
    [DmParams("target", "reagent_to_extract")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object reagent_to_extract = Dm.arg(__extra, 0);
        object dot = await base.Attach(target, __extra);
        if (!isatom(target))
            return ELEMENT_INCOMPATIBLE;
        if (!Dm.truthy(reagent_to_extract))
            throw Dm.CRASH(Dm.text("[] added to [] without any reagent specified.", type, target), "code/datums/elements/reagent_scoopable_atom.dm", 11);
        this.reagent_to_extract = (Type)reagent_to_extract;
        RegisterSignal(target, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        RegisterSignal(target, COMSIG_ATOM_ITEM_INTERACTION, nameof(on_item_interaction));
        return dot;
    }

    // tg: code/datums/elements/reagent_scoopable_atom.dm:16
    [DmParams("source")]
    public override object Detach(datum source = null, params object[] __extra)
    {
        UnregisterSignal(source, Dm.list(COMSIG_ATOM_EXAMINE, COMSIG_ATOM_ITEM_INTERACTION));
        return base.Detach(source, __extra);
    }

    // tg: code/datums/elements/reagent_scoopable_atom.dm:20
    [SignalHandler]
    public virtual void on_examine(atom source = null, mob user = null, DmList examine_list = null)
    {
        Dm.append(ref examine_list, span_info(I18n.T("Some <b>[]</b> could probably be scooped up with a <b>container</b>.", Dm.initial(reagent_to_extract, (datum_reagent r) => r.name))));
    }

    // tg: code/datums/elements/reagent_scoopable_atom.dm:25
    [SignalHandler]
    public virtual object on_item_interaction(atom source = null, mob_living user = null, obj_item tool = null, DmList modifiers = null)
    {
        if (Dm.truthy(tool.is_open_container()))
            return Waiting.NoSleep(extract_reagents(source, tool, user));
        return null;
    }

    // tg: code/datums/elements/reagent_scoopable_atom.dm:31
    public virtual async DmTask<object> extract_reagents(atom source = null, obj_item container = null, mob_living user = null)
    {
        if (reagent_to_extract == null)
            return ITEM_INTERACT_BLOCKING;
        if (!Dm.truthy(await ((datum_reagents)container.reagents).add_reagent(reagent_to_extract, rand(5, 10))))
            to_chat(user, span_warning(I18n.T("[] is full.", container)));
        string reagent_name = LOWER_TEXT(Dm.initial(reagent_to_extract, (datum_reagent r) => r.name));
        user.visible_message(span_notice(I18n.T("[] scoops [] from [] with [].", user, reagent_name, source, container)), span_notice(I18n.T("You scoop out [] from [] using [].", reagent_name, source, container)));
        return ITEM_INTERACT_SUCCESS;
    }
}

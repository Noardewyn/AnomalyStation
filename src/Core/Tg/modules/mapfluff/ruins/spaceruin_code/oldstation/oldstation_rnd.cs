// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_rnd.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the old station's R&D server, which keeps its own techweb (made once and shared by every such server) and turns
// research notes into its points; the ancient operating computer is data (its var block is generated).

// tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_rnd.dm:1
public partial class obj_machinery_rnd_server_oldstation : obj_machinery_rnd_server
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_rnd.dm:6
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        datum_techweb_oldstation oldstation_web = Dm.locate<datum_techweb_oldstation>(SSresearch.techwebs);
        oldstation_web ??= Dm.@new<datum_techweb_oldstation>();
        stored_research = oldstation_web;
        return base.Initialize(mapload, __extra);
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_rnd.dm:12
    public override object add_context(atom source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        object dot = base.add_context(source, context, held_item, user);

        if (istype(held_item, typeof(obj_item_research_notes)))
        {
            context[SCREENTIP_CONTEXT_LMB] = "Generate research points";
            return CONTEXTUAL_SCREENTIP_SET;
        }
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_rnd.dm:20
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);

        if (!in_range(user, this) && !isobserver(user))
            return dot;

        Dm.append(ref dot, span_notice(I18n.T("Insert [] to generate points.", EXAMINE_HINT(I18n.T("Research Notes")))));
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_rnd.dm:28
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (istype(tool, typeof(obj_item_research_notes)) && stored_research != null)
        {
            var research_notes = (obj_item_research_notes)tool;
            stored_research.adjust_points(TECHWEB_POINT_TYPE_GENERIC, research_notes.value);
            playsound(this, Dm.resource("sound/machines/copier.ogg"), vol: 50, vary: TRUE);
            qdel(research_notes);
            return ITEM_INTERACT_SUCCESS;
        }

        return await base.item_interaction(user, tool, modifiers, __extra);
    }
}

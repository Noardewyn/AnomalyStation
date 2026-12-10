// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/insanity.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the constant data are generated.

// tg: code/datums/quirks/negative_quirks/insanity.dm:1
public partial class datum_quirk_insanity : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/insanity.dm:16
    public override async DmTask add(client client_source = null)
    {
        if (!iscarbon(quirk_holder))
            return;
        var carbon_quirk_holder = quirk_holder as mob_living_carbon;

        // Setup our special RDS mild hallucination.
        // Not a unique subtype so not to plague subtypesof,
        // also as we inherit the names and values from our quirk.
        var added_trauma = Dm.@new<datum_brain_trauma_mild_hallucinations>();
        added_trauma.resilience = TRAUMA_RESILIENCE_ABSOLUTE;
        added_trauma.name = name;
        added_trauma.desc = Dm.str(medical_record_text);
        added_trauma.scan_desc = LOWER_TEXT(name);
        added_trauma.gain_text = null;
        added_trauma.lose_text = null;
        added_trauma.uncapped = Dm.num(client_source?.prefs?.read_preference(typeof(datum_preference_toggle_rds_limit)));

        await carbon_quirk_holder.gain_trauma(added_trauma);
        added_trama_ref = WEAKREF(added_trauma) as datum_weakref;
    }

    // tg: code/datums/quirks/negative_quirks/insanity.dm:36
    public override DmTask post_add()
    {
        object rds_policy = get_policy(Dm.str(type));
        if (!Dm.truthy(rds_policy))
            rds_policy = I18n.T("Please note that your [] does NOT give you any additional right to attack people or cause chaos.", LOWER_TEXT(name));
        // I don't /think/ we'll need this, but for newbies who think "roleplay as insane" = "license to kill", it's probably a good thing to have.
        to_chat(quirk_holder, span_big(span_info(Dm.str(rds_policy))));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/insanity.dm:41
    public override DmTask remove(params object[] __extra)
    {
        // tg bug kept: this deletes the weakref, not the trauma, so the hallucinations stay after the quirk is removed
        QDEL_NULL(ref added_trama_ref);
        return DmTask.CompletedTask;
    }
}

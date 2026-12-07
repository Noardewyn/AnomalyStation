// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/artefact.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/artefact.dm:165
public partial class obj_item_scrying : obj_item
{
    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:179
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        START_PROCESSING(SSobj, this);
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:183
    public override object Destroy(float? force = null)
    {
        STOP_PROCESSING(SSobj, this);
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:187
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        var holder = get(loc, typeof(mob)) as mob;
        if (current_owner != null && current_owner != holder)
        {
            to_chat(current_owner, span_notice(I18n.T("Your otherworldly vision fades...")));
            current_owner.remove_traits(Dm.list(TRAIT_SIXTHSENSE, TRAIT_XRAY_VISION), SCRYING_ORB);
            current_owner = null;
        }
        if (current_owner == null && holder != null)
        {
            current_owner = holder;
            to_chat(current_owner, span_notice(I18n.T("You can see...everything!")));
            current_owner.add_traits(Dm.list(TRAIT_SIXTHSENSE, TRAIT_XRAY_VISION), SCRYING_ORB);
        }
        return null;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:204
    public override DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        visible_message(span_danger(I18n.T("[] stares into [], their eyes glazing over.", user, this)));
        user.ghostize(1);
        return DmTask<object>.FromResult(null);
    }
}

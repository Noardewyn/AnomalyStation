// Translated from tgstation (snapshot 1d99bd7f): code/modules/awaymissions/pamphlet.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the pamphlets are data (their var blocks are generated) but the cybernetics one, which holds a heart implant sample
// that falls out when it is read.

// tg: code/modules/awaymissions/pamphlet.dm:51
public partial class obj_item_paper_pamphlet_cybernetics : obj_item_paper_pamphlet
{
    // tg: code/modules/awaymissions/pamphlet.dm:60
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        sample = Dm.@new<obj_item_organ_heart_cybernetic>(this);
        update_desc();
        return dot;
    }

    // tg: code/modules/awaymissions/pamphlet.dm:65
    public override object update_desc(float? updates = null)
    {
        object dot = base.update_desc(updates);
        desc = Dm.text("A pamphlet encouraging the reader to implant themselves.[]", sample != null ? " Has an attached \"sample\"..." : "");
        return dot;
    }

    // tg: code/modules/awaymissions/pamphlet.dm:69
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref sample);
        return base.Destroy(force);
    }

    // tg: code/modules/awaymissions/pamphlet.dm:73
    public override async DmTask<object> Exited(atom_movable gone = null, object direction = null)
    {
        object dot = await base.Exited(gone, direction);
        if (gone == sample)
        {
            sample = null;
            update_desc();
        }
        return dot;
    }

    // tg: code/modules/awaymissions/pamphlet.dm:79
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        object dot = await base.attack_self(user, modifiers, __extra);
        to_chat(user, span_notice(I18n.T("As you read the pamphlet, a free sample falls out!")));
        await sample.forceMove(drop_location() as atom);
        playsound(sample, Dm.resource("sound/misc/splort.ogg"), vol: 50, vary: TRUE);
        return dot;
    }
}

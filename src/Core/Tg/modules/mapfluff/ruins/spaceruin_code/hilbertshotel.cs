// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/hilbertshotel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the broken television (the meta central domain's), which shows its cracked screen, and the institute's note that tells the
// number of the hotel's mystery room. Hilbert's hotel itself, its sphere, rooms and their keepers are not ported. The var blocks are generated.

// tg: code/modules/mapfluff/ruins/spaceruin_code/hilbertshotel.dm:752
public partial class obj_structure_showcase_machinery_tv_broken : obj_structure_showcase_machinery_tv
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/hilbertshotel.dm:756
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        add_overlay("television_broken");
        return dot;
    }
}

// tg: code/modules/mapfluff/ruins/spaceruin_code/hilbertshotel.dm:2  GLOBAL_VAR_INIT(hhMysteryRoomNumber, rand(1, 999999))
public partial class datum_controller_global_vars
{
    public object hhMysteryRoomNumber;

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hilbertshotel.dm:2
    public virtual void InitGlobalhhMysteryRoomNumber()
    {
        hhMysteryRoomNumber = rand(1, 999999);
        Dm.append(ref gvars_datum_init_order, nameof(hhMysteryRoomNumber));
    }
}

// tg: code/modules/mapfluff/ruins/spaceruin_code/hilbertshotel.dm:651
public partial class obj_item_paper_crumpled_ruins_note_institute : obj_item_paper_crumpled_ruins
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/hilbertshotel.dm:654
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        default_raw_text = Dm.text("Note to the Institute<br>\n\tIf you're reading this, I hope you're from the Institute. First things first, I should apologise. I won't be coming back to teach in the new semester.<br>\n\tWe've made some powerful enemies. Very powerful. More powerful than any of you can imagine, and so we can't come back.<br>\n\tSo, we've made the decision to vanish. Perhaps more literally than you might think. Do not try to find us- for your own safety.<br>\n\tI've left some of our effects in the Hotel. Room number <u>[]</u>. To anyone who should know, that should make sense.<br>\n\tBest of luck with the research. From all of us in the Hilbert Group, it's been a pleasure working with you.<br>\n\t- David, Phil, Fiona and Jen", uppertext(num2hex(GLOB.hhMysteryRoomNumber, 0)));
        return base.Initialize(mapload, __extra);
    }
}

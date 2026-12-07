// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/cult/cult_armor.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only the alternate cultist robes and their hood (the cult altar ruin's), which wear the cult's mesh bodypart texture; the
// rest of the cult's armour is the antagonist's (inert with it). The var blocks are generated.

// tg: code/modules/antagonists/cult/cult_armor.dm:55
public partial class obj_item_clothing_suit_hooded_cultrobes_alt : obj_item_clothing_suit_hooded_cultrobes
{
    // tg: code/modules/antagonists/cult/cult_armor.dm:62
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_equipment_bodypart_texture), BODY_ZONE_CHEST, typeof(datum_bodypart_texture_mesh_cult)));
        return dot;
    }
}

// tg: code/modules/antagonists/cult/cult_armor.dm:65
public partial class obj_item_clothing_head_hooded_cult_hoodie_alt : obj_item_clothing_head_hooded_cult_hoodie
{
    // tg: code/modules/antagonists/cult/cult_armor.dm:71
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_equipment_bodypart_texture), BODY_ZONE_HEAD, typeof(datum_bodypart_texture_mesh_cult)));
        return dot;
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/skateboards.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the skateboard items (the plain, improvised, pro, hover, admin and holy boards), which are put on their wheels
// as the ridden boards of scooter.cs. The var blocks are generated (D111).

// tg: code/game/objects/items/skateboards.dm:2
public partial class obj_item_melee_skateboard : obj_item_melee
{
    // tg: code/game/objects/items/skateboards.dm:17
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        var board = Dm.@new(board_item_type, get_turf(user), this) as obj_vehicle_ridden_scooter_skateboard; //this probably has fucky interactions with telekinesis but for the record it wasn't my fault
        await board.buckle_mob(user as mob_living);
        await forceMove(board);
        return null;
    }
}

// tg: code/game/objects/items/skateboards.dm:50
public partial class obj_item_melee_skateboard_holyboard : obj_item_melee_skateboard
{
    // tg: code/game/objects/items/skateboards.dm:63
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_nullrod_core)));
        return dot;
    }
}

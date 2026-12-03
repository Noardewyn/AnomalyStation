// Translated from tgstation (snapshot 1d99bd7f): code/game/turfs/open/planet.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the dirt and jungle grass of the planets (var-only), the wasteland's cracked dirt and the jungle's rock (the
// pirates' domain). The var blocks are generated.

// tg: code/game/turfs/open/planet.dm:50
public partial class turf_open_misc_dirt_jungle_wasteland : turf_open_misc_dirt_jungle
{
    // tg: code/game/turfs/open/planet.dm:59
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (prob(floor_variance))
            icon_state = Dm.text("[][]", Dm.initial(this, nameof(icon_state)), rand(0, 12));
        return dot;
    }

    // tg: code/game/turfs/open/planet.dm:64
    public override object break_tile()
    {
        object dot = base.break_tile();
        icon_state = Dm.text("[]0", Dm.initial(this, nameof(icon_state)));
        return dot;
    }
}

// tg: code/game/turfs/open/planet.dm:84
public partial class turf_closed_mineral_random_jungle : turf_closed_mineral_random
{
    // tg: code/game/turfs/open/planet.dm:87
    public override DmList mineral_chances()
    {
        return Dm.list(
            Dm.kv(typeof(obj_item_stack_ore_bluespace_crystal), 1),
            Dm.kv(typeof(obj_item_stack_ore_diamond), 1),
            Dm.kv(typeof(obj_item_stack_ore_gold), 10),
            Dm.kv(typeof(obj_item_stack_ore_iron), 40),
            Dm.kv(typeof(obj_item_stack_ore_plasma), 20),
            Dm.kv(typeof(obj_item_stack_ore_silver), 12),
            Dm.kv(typeof(obj_item_stack_ore_titanium), 11),
            Dm.kv(typeof(obj_item_stack_ore_uranium), 5));
    }
}

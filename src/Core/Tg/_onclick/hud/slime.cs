// Translated from tgstation (snapshot 1d99bd7f): code/_onclick/hud/slime.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a player slime's HUD, its hunger display and its power level display (the slime core style). The var block
// is generated.

// tg: code/_onclick/hud/slime.dm:1
public partial class datum_hud_living_slime : datum_hud_living
{
    // tg: code/_onclick/hud/slime.dm:4
    public override async DmTask initialize_screen_objects()
    {
        await base.initialize_screen_objects();
        mob_living_basic_slime slime_mob = mymob as mob_living_basic_slime;
        if (!Dm.truthy(slime_mob.hunger_disabled))
            await add_screen_object(typeof(atom_movable_screen_hunger), HUD_MOB_HUNGER, HUD_GROUP_INFO, ui_loc: ui_slime_hunger);
        await add_screen_object(typeof(atom_movable_screen_slime_power), HUD_MOB_SLIME_POWER, HUD_GROUP_INFO);
    }
}

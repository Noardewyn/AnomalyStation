// Translated from tgstation (snapshot 1d99bd7f): code/_onclick/hud/soulscythe.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the soulscythe spirit's HUD, its blood level (in place of a health doll) and its combat toggle at the zone
// selector's place. The var block is generated.

// tg: code/_onclick/hud/soulscythe.dm:1
public partial class datum_hud_soulscythe : datum_hud
{
    // tg: code/_onclick/hud/soulscythe.dm:4
    public override async DmTask initialize_screen_objects()
    {
        await base.initialize_screen_objects();
        await add_screen_object(typeof(atom_movable_screen_blood_level), HUD_MOB_BLOOD_LEVEL, HUD_GROUP_INFO);
        await add_screen_object(typeof(atom_movable_screen_combattoggle_flashy), HUD_MOB_INTENTS, HUD_GROUP_STATIC, ui_style, ui_loc: ui_zonesel);
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/_onclick/hud/ooze.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the oozes' HUD, the targeting doll and the nutrition display. The screen object's vars are generated.

///Hud type with targeting dol and a nutrition bar
// tg: code/_onclick/hud/ooze.dm:2
public partial class datum_hud_living_ooze : datum_hud_living
{
    // tg: code/_onclick/hud/ooze.dm:2
    public override async DmTask initialize_screen_objects()
    {
        await base.initialize_screen_objects();
        await add_screen_object(typeof(atom_movable_screen_zone_sel), HUD_MOB_ZONE_SELECTOR, HUD_GROUP_STATIC, ui_style);
        await add_screen_object(typeof(atom_movable_screen_ooze_nutrition_display), HUD_OOZE_NUTRITION_DISPLAY);
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/_onclick/hud/screen_objects/perks.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/_onclick/hud/screen_objects/perks.dm:6
public partial class atom_movable_screen_perk_more : atom_movable_screen_perk
{
    // tg: code/_onclick/hud/screen_objects/perks.dm:12
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        var result = await base.Click(location, control, @params);
        if (usr is not mob_living user || user.mind?.has_antag_datum(typeof(datum_antagonist_wizard)) is not datum_antagonist_wizard role)
            return result;
        compact = Dm.truthy(compact) ? FALSE : TRUE;
        for (var index = 1; index <= role.perks.len; index++)
        {
            if (user.hud_used.screen_objects[Dm.text("wizard_perk:[]", index)] is not atom_movable_screen_perk perk)
                continue;
            if (Dm.truthy(compact))
                perk.SetInvisibility(INVISIBILITY_ABSTRACT, GetType());
            else
                perk.RemoveInvisibility(GetType());
        }
        return result;
    }
}

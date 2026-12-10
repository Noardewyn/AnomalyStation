// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/basic_heal.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// This spell exists mainly for debugging purposes, and also to show how casting works
// tg: code/modules/spells/spell_types/self/basic_heal.dm:2
public partial class datum_action_cooldown_spell_basic_heal : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/self/basic_heal.dm:20
    public override async DmTask<object> is_valid_target(atom cast_on = null)
    {
        return isliving(cast_on) ? TRUE : FALSE;
    }

    // tg: code/modules/spells/spell_types/self/basic_heal.dm:23
    public override async DmTask<object> cast(atom cast_on = null)
    {
        object dot = await base.cast(cast_on);
        var living = (mob_living)cast_on;
        living.visible_message(
            span_warning(I18n.T("A wreath of gentle light passes over []!", living)),
            span_notice(I18n.T("You wreath yourself in healing light!")));
        float need_mob_update = FALSE;
        need_mob_update += Dm.num(await living.adjust_brute_loss(-brute_to_heal, updating_health: FALSE));
        need_mob_update += Dm.num(await living.adjust_fire_loss(-burn_to_heal, updating_health: FALSE));
        if (Dm.truthy(need_mob_update))
            await living.updatehealth();
        return dot;
    }
}

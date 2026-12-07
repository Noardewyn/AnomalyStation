// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/tower_of_babel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/tower_of_babel.dm:46
public static partial class GlobalProcs
{
    public static async DmTask<object> curse_of_babel(mob_living_carbon to_curse)
    {
        if (to_curse?.mind == null)
            return null;
        if (Dm.truthy(to_curse.can_block_magic(MAGIC_RESISTANCE | MAGIC_RESISTANCE_MIND)) || HAS_MIND_TRAIT(to_curse, TRAIT_TOWER_OF_BABEL))
        {
            to_chat(to_curse, span_notice(I18n.T("You have a strange feeling for a moment, but then it passes.")));
            return null;
        }
        await to_curse.apply_status_effect(typeof(datum_status_effect_tower_of_babel_magical), INFINITY);
        return TRUE;
    }
}

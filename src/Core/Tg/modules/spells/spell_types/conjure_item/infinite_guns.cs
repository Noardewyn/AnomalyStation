// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/conjure_item/infinite_guns.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/conjure_item/infinite_guns.dm:2
public partial class datum_action_cooldown_spell_conjure_item_infinite_guns : datum_action_cooldown_spell_conjure_item
{
    // tg: code/modules/spells/spell_types/conjure_item/infinite_guns.dm:13
    public override async DmTask Remove(mob remove_from = null)
    {
        if (remove_from?.is_holding_item_of_type(item_type) is obj_item existing)
            qdel(existing);
        await base.Remove(remove_from);
    }

    // tg: code/modules/spells/spell_types/conjure_item/infinite_guns.dm:22
    public override object make_item(atom caster = null) => Dm.@new(item_type, caster.loc);
}

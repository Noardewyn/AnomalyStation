// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/stop_time.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/self/stop_time.dm:1
public partial class datum_action_cooldown_spell_timestop : datum_action_cooldown_spell
{
    // tg: code/modules/spells/spell_types/self/stop_time.dm:24
    public override async DmTask<object> Grant(mob granted_to = null, params object[] __extra)
    {
        object dot = await base.Grant(granted_to, __extra);
        if (owner != null && Dm.truthy(owner_is_immune_to_all_timestop))
            ADD_TRAIT(owner, TRAIT_TIME_STOP_IMMUNE, REF(this));
        return dot;
    }

    // tg: code/modules/spells/spell_types/self/stop_time.dm:29
    public override async DmTask Remove(mob removed_from = null)
    {
        REMOVE_TRAIT(removed_from, TRAIT_TIME_STOP_IMMUNE, REF(this));
        await base.Remove(removed_from);
    }

    // tg: code/modules/spells/spell_types/self/stop_time.dm:33
    public override async DmTask<object> cast(atom cast_on = null)
    {
        object dot = await base.cast(cast_on);
        DmList default_immune_atoms = Dm.list();
        if (Dm.truthy(owner_is_immune_to_self_timestop))
            Dm.append(ref default_immune_atoms, cast_on);
        if (Dm.truthy(cast_on._listen_lookup?[COMSIG_ATOM_STOPPING_TIME]))
            cast_on._SendSignal(COMSIG_ATOM_STOPPING_TIME, Dm.list(cast_on, this, default_immune_atoms));
        await Dm.new_async<obj_effect_timestop_magic>(get_turf(cast_on), timestop_range, timestop_duration, default_immune_atoms);
        return dot;
    }

    // tg: code/modules/spells/spell_types/self/stop_time.dm:42
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        object dot = await base.vv_edit_var(var_name, var_value);
        if (!Dm.eq(var_name, nameof(owner_is_immune_to_all_timestop)) || owner == null)
            return dot;
        if (Dm.truthy(var_value))
            ADD_TRAIT(owner, TRAIT_TIME_STOP_IMMUNE, REF(this));
        else
            REMOVE_TRAIT(owner, TRAIT_TIME_STOP_IMMUNE, REF(this));
        return dot;
    }
}

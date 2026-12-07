// Translated from tgstation (snapshot 1d99bd7f): code/datums/actions/mobs/defensive_mode.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the viper spider's ability). The var block is generated.

/// An ability that allows the viper spider to get in an defensive mode at the cost of speed.
// tg: code/datums/actions/mobs/defensive_mode.dm:3
public partial class datum_action_cooldown_mob_cooldown_defensive_mode : datum_action_cooldown_mob_cooldown
{
    // tg: code/datums/actions/mobs/defensive_mode.dm:14
    public override async DmTask Remove(mob remove_from = null)
    {
        var owner_mob = owner as mob_living_basic;
        if (Dm.truthy(defense_active) && owner_mob != null)
            offence(owner_mob);

        await base.Remove(remove_from);
    }

    // tg: code/datums/actions/mobs/defensive_mode.dm:21
    public override async DmTask<object> Activate(atom target_atom = null)
    {
        disable_cooldown_actions();
        activate_defence(owner as mob_living_basic);
        StartCooldown();
        enable_cooldown_actions();
        await DmTask.CompletedTask;
        return TRUE;
    }

    // tg: code/datums/actions/mobs/defensive_mode.dm:28
    public virtual void activate_defence(mob_living_basic owner_mob = null)
    {
        if (owner_mob == null)
            return;
        if (Dm.truthy(defense_active))
        {
            offence(owner_mob);
            return;
        }
        defence(owner_mob);
    }

    // tg: code/datums/actions/mobs/defensive_mode.dm:36
    public virtual void offence(mob_living_basic owner_mob = null)
    {
        MODIFY_PHYSIOLOGY(owner_mob, BRUTE, 2.5f);
        MODIFY_PHYSIOLOGY(owner_mob, BURN, 2.5f);
        owner_mob.icon_state = Dm.initial(owner_mob, (mob_living_basic m) => m.icon_state);
        owner_mob.icon_living = Dm.initial(owner_mob, (mob_living_basic m) => m.icon_living);
        owner_mob.icon_dead = Dm.initial(owner_mob, (mob_living_basic m) => m.icon_dead);
        owner_mob.remove_movespeed_modifier(modifier_type);
        defense_active = FALSE;
    }

    // tg: code/datums/actions/mobs/defensive_mode.dm:45
    public virtual void defence(mob_living_basic owner_mob = null)
    {
        MODIFY_PHYSIOLOGY(owner_mob, BRUTE, 0.4f);
        MODIFY_PHYSIOLOGY(owner_mob, BURN, 0.4f);
        owner_mob.icon_dead = Dm.text("[]_d_dead", owner_mob.icon_state);
        owner_mob.icon_state = Dm.text("[]_d", owner_mob.icon_state);
        owner_mob.icon_living = Dm.text("[]_d", owner_mob.icon_living);
        Waiting.NoSleep(owner_mob.add_movespeed_modifier(modifier_type));
        defense_active = TRUE;
    }
}

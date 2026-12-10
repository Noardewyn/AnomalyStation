// Translated from tgstation (snapshot 1d99bd7f): code/datums/status_effects/debuffs/spacer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the spacer quirk's status effects and the low gravity planet mood event's procs. The var blocks are generated
// (D111).

// tg: code/datums/status_effects/debuffs/spacer.dm:3
public partial class datum_status_effect_spacer : datum_status_effect
{
    // tg: code/datums/status_effects/debuffs/spacer.dm:11
    public override DmTask<object> on_apply(params object[] __extra)
    {
        return DmTask<object>.FromResult(iscarbon(owner) ? TRUE : FALSE);
    }

    // tg: code/datums/status_effects/debuffs/spacer.dm:14
    [DmParams("new_owner")]
    public override async DmTask<object> on_creation(mob_living new_owner = null, params object[] __extra)
    {
        object dot = await base.on_creation(new_owner, __extra);
        nerfed_effects_because_planetary = Dm.truthy(SSmapping?.is_planetary()) ? TRUE : FALSE;
        return dot;
    }
}

// The good side (being in space)
// tg: code/datums/status_effects/debuffs/spacer.dm:19
public partial class datum_status_effect_spacer_gravity_wellness : datum_status_effect_spacer
{
    // tg: code/datums/status_effects/debuffs/spacer.dm:35
    public override async DmTask<object> tick(object seconds_between_ticks = null)
    {
        float seconds = Dm.num(seconds_between_ticks);
        bool in_nograv = !Dm.truthy(owner.has_gravity());
        float nograv_mod = in_nograv ? 2 : 0.5f;
        owner.adjust_disgust(-1 * nograv_mod * disgust_healing_per_second * seconds);

        if (!in_nograv)
        {
            seconds_in_nograv = 0;
            if (Dm.truthy(knockdown_mod_applied))
                remove_knockdown_mod();
            return null;
        }

        seconds_in_nograv += seconds * 0.1f;
        if (seconds_in_nograv >= 1 * MINUTES)
        {
            // With 4 stamina healing per second you'd get out of stamcrit in 6 seconds instead of the usual 10
            await owner.adjust_stamina_loss(-1 * stamina_heal_per_second * seconds);
        }
        if (seconds_in_nograv >= 10 * SECONDS)
        {
            await owner.AdjustAllImmobility(-1 * stun_heal_per_second * seconds);
            if (!Dm.truthy(knockdown_mod_applied))
                apply_knockdown_mod();
        }
        return null;
    }

    // tg: code/datums/status_effects/debuffs/spacer.dm:56
    public override async DmTask<object> on_remove()
    {
        object dot = await base.on_remove();
        remove_knockdown_mod();
        return dot;
    }

    // tg: code/datums/status_effects/debuffs/spacer.dm:60
    public virtual void apply_knockdown_mod()
    {
        if (Dm.truthy(knockdown_mod_applied))
            return;
        MODIFY_PHYSIOLOGY(owner, PHYS_COEFF_KNOCKDOWN, knockdown_multiplier);
        knockdown_mod_applied = TRUE;
    }

    // tg: code/datums/status_effects/debuffs/spacer.dm:66
    public virtual void remove_knockdown_mod()
    {
        if (!Dm.truthy(knockdown_mod_applied))
            return;
        MODIFY_PHYSIOLOGY(owner, PHYS_COEFF_KNOCKDOWN, 1 / knockdown_multiplier);
        knockdown_mod_applied = FALSE;
    }
}

// The bad side (being on a planet)
// tg: code/datums/status_effects/debuffs/spacer.dm:73
public partial class datum_status_effect_spacer_gravity_sickness : datum_status_effect_spacer
{
    // tg: code/datums/status_effects/debuffs/spacer.dm:83
    public override async DmTask<object> tick(object seconds_between_ticks = null)
    {
        if (Dm.truthy(owner.mob_negates_gravity()))
        {
            // Might seem redundant but we can totally be on a planet but have an anti-gravity effect like gravitum
            return null;
        }

        seconds_active += Dm.num(seconds_between_ticks) * 0.1f;

        var the_spacer = owner as mob_living_carbon;
        the_spacer.adjust_disgust(disgust_per_tick, max_disgust + 5);
        if (Dm.truthy(nerfed_effects_because_planetary))
            return null;
        if (seconds_active < 2 * MINUTES)
            return null;

        float minutes_active = round(seconds_active / (1 * MINUTES));
        // Sit at a passive amount of stamina damage depending on how long it's been
        if (!Dm.truthy(the_spacer.get_stamina_loss()))
            await the_spacer.adjust_stamina_loss(min(25, 5 * minutes_active));
        // Max disgust increases over time as well
        max_disgust = min(DISGUST_LEVEL_VERYGROSS + 5, Dm.num(Dm.initial(this, (datum_status_effect_spacer_gravity_sickness p) => p.max_disgust)) + 5 * minutes_active);
        // And your lungs can't really handle it good
        if (the_spacer.@internal == null && Dm.mod(seconds_active, 10) == 0)
        {
            // tg writes min(losebreath++, ...): the increment is lost to the assignment, so it is the old value's min
            float old_losebreath = the_spacer.losebreath;
            the_spacer.losebreath = min(old_losebreath, minutes_active, 8);
        }
        return null;
    }
}

// tg: code/datums/status_effects/debuffs/spacer.dm:131
public partial class datum_mood_event_spacer_on_planet_low_grav : datum_mood_event_spacer_on_planet
{
    // tg: code/datums/status_effects/debuffs/spacer.dm:135
    public override async DmTask add_effects(params object[] __extra)
    {
        await base.add_effects(__extra);
        _addtimer(Dm.@new<datum_callback>(this, nameof(lower_mood_bonus)), 5 * MINUTES, TIMER_DELETE_ME, file: "code/datums/status_effects/debuffs/spacer.dm", line: 137);
    }

    // tg: code/datums/status_effects/debuffs/spacer.dm:139
    public virtual void lower_mood_bonus()
    {
        mood_change -= 1;
        owner.mob_mood.update_mood();
        if (mood_change > 1)
            _addtimer(Dm.@new<datum_callback>(this, nameof(lower_mood_bonus)), 5 * MINUTES, TIMER_DELETE_ME, file: "code/datums/status_effects/debuffs/spacer.dm", line: 143);
    }
}

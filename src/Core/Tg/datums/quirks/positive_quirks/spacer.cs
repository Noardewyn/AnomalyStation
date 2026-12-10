// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/spacer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/positive_quirks/spacer.dm:5
public partial class datum_quirk_spacer_born : datum_quirk
{
    // tg: code/datums/quirks/positive_quirks/spacer.dm:1-3
    private const string LAST_STATE_PLANET = "on_planet";
    private const string LAST_STATE_SPACE = "in_space";
    private const string LAST_STATE_NOGRAV = "in_nograv";

    // tg: code/datums/quirks/positive_quirks/spacer.dm:36
    public override async DmTask add(client client_source = null)
    {
        object modded_height = GLOB.spacer_height_choices[client_source?.prefs?.read_preference(typeof(datum_preference_choiced_spacer_height))];
        if (modded_height == null)
            modded_height = GLOB.spacer_height_choices[pick(GLOB.spacer_height_choices)];
        if (isdummy(quirk_holder))
        {
            var dummy_quirker = (mob_living_carbon_human)quirk_holder;
            await dummy_quirker.set_mob_height(Dm.num(modded_height));
            return;
        }

        // Using Z moved because we don't urgently need to check on every single turf movement for planetary status.
        // If you've arrived at a "planet", the entire Z is gonna be a "planet".
        // It won't really make sense to walk 3 feet and then suddenly gain / lose gravity sickness.
        // If I'm proven wrong, swap this to use Moved.
        RegisterSignal(quirk_holder, COMSIG_MOVABLE_Z_CHANGED, nameof(spacer_moved));
        RegisterSignal(quirk_holder, COMSIG_LIVING_GRAVITY_CHANGED, nameof(spacer_grav));
        // Yes, it's assumed for planetary maps that you start at gravity sickness.
        update_effects(quirk_holder, skip_timers: TRUE);

        // drift slightly faster through zero G
        quirk_holder.inertia_move_multiplier_passive *= drift_mod;
        //more impervious to the empty space
        MODIFY_PHYSIOLOGY(quirk_holder, PHYS_COEFF_PRESSURE, damage_mod);
        MODIFY_PHYSIOLOGY(quirk_holder, PHYS_COEFF_COLD, damage_mod);

        //taller from lack of gravity
        var human_quirker = (mob_living_carbon_human)quirk_holder;
        await human_quirker.set_mob_height(Dm.num(modded_height));
    }

    // tg: code/datums/quirks/positive_quirks/spacer.dm:67
    public override DmTask post_add()
    {
        bool on_a_planet = Dm.truthy(SSmapping?.is_planetary());
        bool planet_job = istype(quirk_holder.mind?.assigned_role, typeof(datum_job_shaft_miner));
        if (!on_a_planet && !planet_job)
            return DmTask.CompletedTask;

        var spacer_account = quirk_holder.get_bank_account() as datum_bank_account;
        if (spacer_account != null)
        {
            spacer_account.payday_modifier = Dm.num(spacer_account.payday_modifier) * 1.25f;
            to_chat(quirk_holder, span_info(I18n.T("Given your background as a Spacer, you are awarded with a 25% hazard pay bonus due to your [] assignment.", on_a_planet ? I18n.T("station") : I18n.T("occupational"))));
        }

        // Supply them with some patches to help out on their new assignment
        var disgust_killers = Dm.@new<obj_item_storage_pill_bottle_ondansetron>();
        disgust_killers.desc += I18n.T(" Best to take one when travelling to a planet's surface.");
        if (Dm.truthy(quirk_holder.equip_to_storage(disgust_killers, ITEM_SLOT_BACK, indirect_action: TRUE, del_on_fail: TRUE)))
            to_chat(quirk_holder, span_info(I18n.T("You have[]been given some anti-emetic patches to assist in adjusting to planetary gravity.", spacer_account == null ? " " : I18n.T(" also "))));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/positive_quirks/spacer.dm:84
    public override DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, COMSIG_MOVABLE_Z_CHANGED);
        UnregisterSignal(quirk_holder, COMSIG_LIVING_GRAVITY_CHANGED);
        if (QDELING(quirk_holder))
            return DmTask.CompletedTask;

        quirk_holder.inertia_move_multiplier_passive /= drift_mod;
        quirk_holder.clear_mood_event("spacer");
        quirk_holder.remove_movespeed_modifier(typeof(datum_movespeed_modifier_spacer));
        quirk_holder.remove_status_effect(typeof(datum_status_effect_spacer));
        MODIFY_PHYSIOLOGY(quirk_holder, PHYS_COEFF_PRESSURE, 1 / damage_mod);
        MODIFY_PHYSIOLOGY(quirk_holder, PHYS_COEFF_COLD, 1 / damage_mod);

        var human_quirker = (mob_living_carbon_human)quirk_holder;
        Waiting.NoSleep(human_quirker.set_mob_height(HUMAN_HEIGHT_MEDIUM));
        return DmTask.CompletedTask;
    }

    /// Check on Z change whether we should start or stop timers
    // tg: code/datums/quirks/positive_quirks/spacer.dm:102
    [SignalHandler]
    public virtual void spacer_moved(mob_living source = null, turf old_turf = null, turf new_turf = null, object same_z_layer = null)
    {
        update_effects(source);
    }

    /// Check on gravity change whether we should start or stop timers
    // tg: code/datums/quirks/positive_quirks/spacer.dm:108
    [SignalHandler]
    public virtual void spacer_grav(mob_living source = null, object new_gravity = null, object old_gravity = null)
    {
        update_effects(source);
    }

    /**
     * Used to check if we should start or stop timers based on the quirk holder's location.
     *
     * * afflicted - the mob arriving / same as quirk holder
     * * skip_timers - if TRUE, this is being done instantly / should not have feedback (such as in init)
     */
    // tg: code/datums/quirks/positive_quirks/spacer.dm:119
    public virtual void update_effects(mob_living spacer = null, float? skip_timers = null)
    {
        skip_timers ??= FALSE;
        if (Dm.truthy(is_on_a_planet(spacer)))
        {
            if (Dm.truthy(spacer.has_gravity()))
                on_planet(spacer, skip_timers);
            else
                has_nograv(spacer, skip_timers);
        }
        else
        {
            in_space(spacer, skip_timers);
        }
    }

    /**
     * Ran when we arrive on a planet.
     *
     * * afflicted - the mob arriving / same as quirk holder
     * * skip_timers - if TRUE, this is being done instantly / should not have feedback (such as in init)
     */
    // tg: code/datums/quirks/positive_quirks/spacer.dm:136
    public virtual void on_planet(mob_living afflicted = null, float? skip_timers = null)
    {
        skip_timers ??= FALSE;
        if (Dm.truthy(planetside_timer) || Dm.eq(last_state, LAST_STATE_PLANET))
            return;

        if (Dm.truthy(recovering_timer))
        {
            deltimer(recovering_timer);
            recovering_timer = null;
        }

        last_state = LAST_STATE_PLANET;

        if (Dm.truthy(skip_timers))
        {
            on_planet_for_too_long(afflicted, TRUE);
            return;
        }

        // Recently exercising lets us last longer under heavy strain
        float exercise_bonus = Dm.truthy(afflicted.has_status_effect(typeof(datum_status_effect_exercised))) ? 2 : 1;
        planetside_timer = _addtimer(Dm.@new<datum_callback>(this, nameof(on_planet_for_too_long), afflicted), planet_period * exercise_bonus, TIMER_STOPPABLE, file: "code/datums/quirks/positive_quirks/spacer.dm", line: 151);

        Waiting.NoSleep(afflicted.add_mood_event("spacer", typeof(datum_mood_event_spacer_on_planet)));
        Waiting.NoSleep(afflicted.add_movespeed_modifier(typeof(datum_movespeed_modifier_spacer_on_planet)));
        afflicted.remove_status_effect(typeof(datum_status_effect_spacer)); // removes the wellness effect.
        to_chat(afflicted, span_danger(I18n.T("You feel a bit sick under the gravity here.")));
    }

    /**
     * Ran after remaining on a planet for too long.
     *
     * * afflicted - the mob arriving / same as quirk holder
     * * skip_timers - if TRUE, this is being done instantly / should not have feedback (such as in init)
     */
    // tg: code/datums/quirks/positive_quirks/spacer.dm:163
    public virtual void on_planet_for_too_long(mob_living afflicted = null, float? skip_timers = null)
    {
        skip_timers ??= FALSE;
        if (QDELETED(this) || QDELETED(afflicted))
            return;

        // Slightly reduced effects if we're on a planetary map to make it a bit more bearable
        bool nerfed_effects_because_planetary = Dm.truthy(SSmapping?.is_planetary());
        Type moodlet_picked = nerfed_effects_because_planetary ? typeof(datum_mood_event_spacer_on_planet_nerfed) : typeof(datum_mood_event_spacer_on_planet_too_long);
        Type movespeed_mod_picked = nerfed_effects_because_planetary ? typeof(datum_movespeed_modifier_spacer_on_planet_nerfed) : typeof(datum_movespeed_modifier_spacer_on_planet_too_long);

        planetside_timer = null;
        Waiting.NoSleep(afflicted.apply_status_effect(typeof(datum_status_effect_spacer_gravity_sickness)));
        Waiting.NoSleep(afflicted.add_mood_event("spacer", moodlet_picked));
        Waiting.NoSleep(afflicted.add_movespeed_modifier(movespeed_mod_picked));
        if (!Dm.truthy(skip_timers))
            to_chat(afflicted, span_danger(I18n.T("You've been here for too long. The gravity really starts getting to you.")));
    }

    /**
     * Ran when returning to space / somewhere with low gravity.
     *
     * * afflicted - the mob arriving / same as quirk holder
     * * skip_timers - if TRUE, this is being done instantly / should not have feedback (such as in init)
     */
    // tg: code/datums/quirks/positive_quirks/spacer.dm:188
    public virtual void in_space(mob_living afflicted = null, float? skip_timers = null)
    {
        skip_timers ??= FALSE;
        if (Dm.truthy(recovering_timer) || Dm.eq(last_state, LAST_STATE_SPACE))
            return;

        if (Dm.truthy(planetside_timer))
        {
            deltimer(planetside_timer);
            planetside_timer = null;
        }

        bool was_nograv = Dm.eq(last_state, LAST_STATE_NOGRAV);
        last_state = LAST_STATE_SPACE;

        if (Dm.truthy(skip_timers) || was_nograv)
        {
            comfortably_in_space(afflicted, TRUE);
            return;
        }

        recovering_timer = _addtimer(Dm.@new<datum_callback>(this, nameof(comfortably_in_space), afflicted), recover_period, TIMER_STOPPABLE, file: "code/datums/quirks/positive_quirks/spacer.dm", line: 202);
        afflicted.remove_status_effect(typeof(datum_status_effect_spacer));
        afflicted.clear_mood_event("spacer");
        // Does not remove the movement modifier yet, it lingers until you fully recover
        to_chat(afflicted, span_green(I18n.T("You start feeling better now that you're back in space.")));
    }

    /**
     * Ran when living back in space, or just no-grav in general, for a long enough period.
     *
     * * afflicted - the mob arriving / same as quirk holder
     * * skip_timers - if TRUE, this is being done instantly / should not have feedback (such as in init)
     */
    // tg: code/datums/quirks/positive_quirks/spacer.dm:214
    public virtual void comfortably_in_space(mob_living afflicted = null, float? skip_timers = null)
    {
        skip_timers ??= FALSE;
        if (QDELETED(this) || QDELETED(afflicted))
            return;

        recovering_timer = null;
        Waiting.NoSleep(afflicted.apply_status_effect(typeof(datum_status_effect_spacer_gravity_wellness)));
        Waiting.NoSleep(afflicted.add_mood_event("spacer", typeof(datum_mood_event_spacer_in_space)));
        Waiting.NoSleep(afflicted.add_movespeed_modifier(typeof(datum_movespeed_modifier_spacer_in_space)));
        if (!Dm.truthy(skip_timers))
            to_chat(afflicted, span_green(I18n.T("You feel better.")));
    }

    /**
     * Ran when we are on a planet while having no gravity.
     *
     * * afflicted - the mob arriving / same as quirk holder
     * * skip_timers - if TRUE, this is being done instantly / should not have feedback (such as in init)
     */
    // tg: code/datums/quirks/positive_quirks/spacer.dm:233
    public virtual void has_nograv(mob_living afflicted = null, float? skip_timers = null)
    {
        skip_timers ??= FALSE;
        if (Dm.eq(last_state, LAST_STATE_NOGRAV))
            return;

        if (Dm.truthy(planetside_timer))
        {
            deltimer(planetside_timer);
            planetside_timer = null;
        }
        if (Dm.truthy(recovering_timer))
        {
            deltimer(recovering_timer);
            recovering_timer = null;
        }

        bool was_in_space = Dm.eq(last_state, LAST_STATE_SPACE);
        last_state = LAST_STATE_NOGRAV;
        Waiting.NoSleep(afflicted.apply_status_effect(typeof(datum_status_effect_spacer_gravity_wellness)));
        Waiting.NoSleep(afflicted.add_mood_event("spacer", typeof(datum_mood_event_spacer_on_planet_low_grav)));
        Waiting.NoSleep(afflicted.add_movespeed_modifier(typeof(datum_movespeed_modifier_spacer_in_space)));
        if (!Dm.truthy(skip_timers) && !was_in_space)
            to_chat(afflicted, span_green(I18n.T("You feel like you're back in space!")));
    }
}

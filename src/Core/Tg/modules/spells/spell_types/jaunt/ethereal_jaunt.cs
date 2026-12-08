// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:2
public partial class datum_action_cooldown_spell_jaunt_ethereal_jaunt : datum_action_cooldown_spell_jaunt
{
    // tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:24
    public override async DmTask<object> enter_jaunt(mob_living jaunter = null, turf loc_override = null)
    {
        var result = await base.enter_jaunt(jaunter, loc_override);
        if (result is not atom holder)
            return result;
        var cast_turf = get_turf(holder);
        Dm.@new(jaunt_out_type, cast_turf, jaunter.dir);
        jaunter.extinguish_mob();
        await do_steam_effects(cast_turf);
        return result;
    }

    // tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:34
    public override async DmTask<object> cast(atom cast_on = null)
    {
        var result = await base.cast(cast_on);
        await do_jaunt((mob_living)cast_on);
        return result;
    }

    // tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:44
    public virtual async DmTask do_jaunt(mob_living cast_on = null)
    {
        ADD_TRAIT(cast_on, TRAIT_NO_TRANSFORM, REF(this));
        var holder = await enter_jaunt(cast_on) as obj_effect_dummy_phased_mob_spell_jaunt;
        REMOVE_TRAIT(cast_on, TRAIT_NO_TRANSFORM, REF(this));
        if (holder == null)
            throw Dm.CRASH(Dm.text("[] failed to create its jaunt holder.", type));

        exit_point_list ??= Dm.list();
        RegisterSignal(holder, COMSIG_MOVABLE_MOVED, nameof(update_exit_point));
        RegisterSignal(holder, COMSIG_QDELETING, nameof(on_holder_deleted));
        _addtimer(Dm.@new<datum_callback>(this, nameof(stop_jaunt), cast_on, holder, get_turf(holder)), jaunt_duration);
    }

    // tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:67
    public virtual async DmTask stop_jaunt(mob_living cast_on = null, obj_effect_dummy_phased_mob_spell_jaunt holder = null, turf start_point = null)
    {
        if (QDELETED(cast_on) || QDELETED(holder) || QDELETED(this))
            return;
        UnregisterSignal(holder, COMSIG_MOVABLE_MOVED);
        if (cast_on.loc != holder)
        {
            qdel(holder);
            return;
        }

        turf found_exit = null;
        foreach (var possible_exit in Dm.each<turf>(exit_point_list))
        {
            if (Dm.truthy(possible_exit.is_blocked_turf_ignore_climbable()))
                continue;
            found_exit = possible_exit;
            break;
        }
        if (found_exit == null)
        {
            if (get_turf(cast_on) != start_point)
                to_chat(cast_on, span_danger(I18n.T("Unable to find an unobstructed space, you find yourself ripped back to where you started.")));
            found_exit = start_point;
        }

        exit_point_list = null;
        await holder.forceMove(found_exit);
        await do_steam_effects(found_exit);
        holder.reappearing = TRUE;
        if (Dm.truthy(exit_jaunt_sound))
            playsound(found_exit, exit_jaunt_sound, 50, TRUE);
        ADD_TRAIT(cast_on, TRAIT_IMMOBILIZED, REF(this));

        var windup = 2.5f * SECONDS - jaunt_in_time;
        if (windup <= 0)
            await do_jaunt_in(cast_on, holder, found_exit);
        else
            _addtimer(Dm.@new<datum_callback>(this, nameof(do_jaunt_in), cast_on, holder, found_exit), windup);
    }

    // tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:113
    public virtual async DmTask do_jaunt_in(mob_living cast_on = null, obj_effect_dummy_phased_mob_spell_jaunt holder = null, turf final_point = null)
    {
        if (QDELETED(cast_on) || QDELETED(holder) || QDELETED(this))
            return;
        Dm.@new(jaunt_in_type, final_point, holder.dir);
        await cast_on.setDir(holder.dir);
        if (jaunt_in_time > 0)
        {
            await cast_on.Immobilize(jaunt_in_time, ignore_canstun: TRUE);
            _addtimer(Dm.@new<datum_callback>(this, nameof(end_jaunt), cast_on, holder, final_point), jaunt_in_time);
        }
        else
            await end_jaunt(cast_on, holder, final_point);
    }

    // tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:133
    public virtual async DmTask end_jaunt(mob_living cast_on = null, obj_effect_dummy_phased_mob_spell_jaunt holder = null, turf final_point = null)
    {
        if (QDELETED(cast_on) || QDELETED(holder) || QDELETED(this))
            return;
        ADD_TRAIT(cast_on, TRAIT_NO_TRANSFORM, REF(this));
        await exit_jaunt(cast_on);
        REMOVE_TRAIT(cast_on, TRAIT_NO_TRANSFORM, REF(this));

        if (Dm.truthy(final_point.density))
        {
            var aside_turfs = get_adjacent_open_turfs(final_point);
            if (Dm.truthy(length(aside_turfs)))
                await cast_on.forceMove(pick(aside_turfs) as atom);
        }
    }

    // tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:156
    [SignalHandler]
    public virtual void update_exit_point(obj_effect_dummy_phased_mob_spell_jaunt source = null)
    {
        var location = get_turf(source);
        if (location == null || Dm.truthy(location.is_blocked_turf_ignore_climbable()))
            return;
        exit_point_list.Insert(1, location);
        if (exit_point_list.len >= 5)
            exit_point_list.Cut(5);
    }

    // tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:167
    public virtual async DmTask do_steam_effects(turf loc = null)
    {
        var steam = Dm.@new<datum_effect_system_basic_steam_spread>(loc, 10, FALSE);
        await steam.start();
    }

    // DEVIATION(DV1004): Clear only this spell's movement lock when its holder ejects or is deleted.
    [SignalHandler]
    public override void on_jaunt_exited(obj_effect_dummy_phased_mob jaunt = null, mob_living unjaunter = null)
    {
        UnregisterSignal(jaunt, COMSIG_QDELETING);
        REMOVE_TRAIT(unjaunter, TRAIT_IMMOBILIZED, REF(this));
        base.on_jaunt_exited(jaunt, unjaunter);
    }

    // DEVIATION(DV1004): port-only; the holder's deletion clears this spell's movement lock.
    [SignalHandler]
    [DmCallable]
    public virtual void on_holder_deleted(obj_effect_dummy_phased_mob_spell_jaunt holder = null)
    {
        if (holder?.jaunter is mob_living jaunter)
            REMOVE_TRAIT(jaunter, TRAIT_IMMOBILIZED, REF(this));
    }
}

// tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:213
public partial class obj_effect_dummy_phased_mob_spell_jaunt : obj_effect_dummy_phased_mob
{
    // tg: code/modules/spells/spell_types/jaunt/ethereal_jaunt.dm:217
    public override async DmTask<object> phased_check(mob_living user = null, object direction = null)
    {
        if (Dm.truthy(reappearing))
            return null;
        var next = await base.phased_check(user, direction) as atom;
        if (next != null && HAS_TRAIT(next, TRAIT_TURF_BLESSED))
        {
            to_chat(user, span_warning(I18n.T("Holy energies block your path!")));
            return null;
        }
        return next;
    }
}

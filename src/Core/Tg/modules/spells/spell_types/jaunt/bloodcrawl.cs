// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/jaunt/bloodcrawl.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:6
public partial class datum_action_cooldown_spell_jaunt_bloodcrawl : datum_action_cooldown_spell_jaunt
{
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:28
    public override async DmTask<object> Grant(mob granted_to = null, params object[] __extra)
    {
        var result = await base.Grant(granted_to, __extra);
        RegisterSignal(granted_to, COMSIG_MOVABLE_MOVED, nameof(update_status_on_signal));
        return result;
    }

    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:32
    public override async DmTask Remove(mob removed_from = null)
    {
        await base.Remove(removed_from);
        UnregisterSignal(removed_from, COMSIG_MOVABLE_MOVED);
    }

    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:36
    public override async DmTask<object> can_cast_spell(float? feedback = null)
    {
        if (!Dm.truthy(await base.can_cast_spell(feedback)))
            return FALSE;
        if (find_nearby_blood(get_turf(owner)) != null)
            return TRUE;
        if (Dm.truthy(feedback ?? TRUE))
            to_chat(owner, span_warning(I18n.T("There must be a nearby source of blood!")));
        return FALSE;
    }

    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:46
    public override async DmTask<object> cast(atom cast_on = null)
    {
        var result = await base.cast(cast_on);
        // Should always return something because we checked that in can_cast_spell before arriving here
        var blood_nearby = find_nearby_blood(get_turf(cast_on));
        await do_bloodcrawl(blood_nearby, cast_on as mob_living);
        return result;
    }

    /// Returns a nearby blood decal, or null if there aren't any
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:53
    public virtual obj_effect_decal_cleanable find_nearby_blood(turf origin)
    {
        foreach (var blood in Dm.each<obj_effect_decal_cleanable>(range(blood_radius, origin)))
            if (Dm.truthy(blood.can_bloodcrawl_in()))
                return blood;
        return null;
    }

    /**
     * Attempts to enter or exit the passed blood pool.
     * Returns TRUE if we successfully entered or exited said pool, FALSE otherwise
     */
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:63
    public virtual async DmTask<object> do_bloodcrawl(obj_effect_decal_cleanable blood, mob_living jaunter)
    {
        object dot;
        if (is_jaunting(jaunter))
            dot = await try_exit_jaunt(blood, jaunter);
        else
            dot = await try_enter_jaunt(blood, jaunter);
        if (!Dm.truthy(dot))
        {
            await reset_spell_cooldown();
            to_chat(jaunter, span_warning(I18n.T("You are unable to blood crawl!")));
        }
        return dot;
    }

    /**
     * Attempts to enter the passed blood pool.
     * If forced is TRUE, it will override enter_blood_time.
     */
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:77
    public virtual async DmTask<object> try_enter_jaunt(obj_effect_decal_cleanable blood, mob_living jaunter, float forced = FALSE)
    {
        if (!Dm.truthy(forced) && enter_blood_time > 0)
        {
            blood.visible_message(span_warning(I18n.T("[] starts to sink into []!", jaunter, blood)));
            if (!Dm.truthy(await do_after(jaunter, enter_blood_time, target: blood)))
                return FALSE;
        }
        var tile = get_turf(blood);
        ADD_TRAIT(jaunter, TRAIT_NO_TRANSFORM, REF(this));
        var holder = await enter_jaunt(jaunter, tile) as obj_effect_dummy_phased_mob;
        if (holder != null)
        {
            RegisterSignal(holder, COMSIG_MOVABLE_MOVED, nameof(update_status_on_signal));
            if (Dm.truthy(equip_blood_hands) && jaunter is mob_living_carbon)
            {
                await jaunter.drop_all_held_items();
                var left = Dm.@new<obj_item_bloodcrawl>(jaunter);
                var right = Dm.@new<obj_item_bloodcrawl>(jaunter);
                left.icon_state = "bloodhand_right";
                right.icon_state = "bloodhand_left";
                await jaunter.put_in_hands(left);
                await jaunter.put_in_hands(right);
            }
            blood.visible_message(span_warning(I18n.T("[] sinks into []!", jaunter, blood)));
            playsound(tile, Dm.resource("sound/effects/magic/enter_blood.ogg"), 50, TRUE, -1);
            jaunter.extinguish_mob();
        }
        REMOVE_TRAIT(jaunter, TRAIT_NO_TRANSFORM, REF(this));
        return holder != null ? TRUE : FALSE;
    }

    /**
     * Attempts to Exit the passed blood pool.
     * If forced is TRUE, it will override exit_blood_time, and if we're currently consuming someone.
     */
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:116
    public virtual async DmTask<object> try_exit_jaunt(obj_effect_decal_cleanable blood, mob_living jaunter, float forced = FALSE)
    {
        if (!Dm.truthy(forced))
        {
            if (HAS_TRAIT(jaunter, TRAIT_NO_TRANSFORM))
            {
                to_chat(jaunter, span_warning(I18n.T("You cannot exit yet!!")));
                return FALSE;
            }
            if (exit_blood_time > 0)
            {
                blood.visible_message(span_warning(I18n.T("[] starts to bubble...", blood)));
                if (!Dm.truthy(await do_after(jaunter, exit_blood_time, target: blood)))
                    return FALSE;
            }
        }
        if (!Dm.truthy(await exit_jaunt(jaunter, get_turf(blood))))
            return FALSE;
        blood.visible_message(span_boldwarning(I18n.T("[] rises out of []!", jaunter, blood)));
        return TRUE;
    }

    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:133
    public override void on_jaunt_exited(obj_effect_dummy_phased_mob jaunt = null, mob_living unjaunter = null)
    {
        UnregisterSignal(jaunt, COMSIG_MOVABLE_MOVED);
        exit_blood_effect(unjaunter);
        if (Dm.truthy(equip_blood_hands) && unjaunter is mob_living_carbon)
            foreach (var hand in Dm.each<obj_item_bloodcrawl>(unjaunter.held_items.Copy()))
            {
                Waiting.NoSleep(unjaunter.temporarilyRemoveItemFromInventory(hand, force: TRUE));
                qdel(hand);
            }
        base.on_jaunt_exited(jaunt, unjaunter);
    }

    /// Adds an coloring effect to mobs which exit blood crawl.
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:143
    public virtual void exit_blood_effect(mob_living exited)
    {
        var tile = get_turf(exited);
        playsound(tile, Dm.resource("sound/effects/magic/exit_blood.ogg"), 50, TRUE, -1);
        var blood = Dm.locate_type(typeof(obj_effect_decal_cleanable_blood), tile.contents) as obj_effect_decal_cleanable_blood;
        if (Dm.truthy(blood?.color))
        {
            Waiting.NoSleep(exited.add_atom_colour(blood.color, TEMPORARY_COLOUR_PRIORITY));
            _addtimer(Dm.@new<datum_callback>(exited, nameof(atom.remove_atom_colour), TEMPORARY_COLOUR_PRIORITY, blood.color), 60);
        }
    }
}

// tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:371
public partial class obj_item_bloodcrawl : obj_item
{
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:377
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_NODROP, ABSTRACT_ITEM_TRAIT);
        return result;
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/swimming_tile.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: deep water costs stamina to enter and to stay in (less with athletics, the strength trait or a spinal
// implant, more with heavy clothes and high gravity), trains athletics, slows a swimmer down, and drowns one who lies in it or
// is smaller than a human. tg declares element_flags twice, so the element is not bespoke and the last water to attach it
// sets its costs; kept. The var blocks are generated.

/// A tile which drains stamina of people crossing it and deals oxygen damage to people who are prone inside of it
// tg: code/datums/elements/swimming_tile.dm:2
public partial class datum_element_swimming_tile : datum_element
{
    // tg: code/datums/elements/swimming_tile.dm:17
    public override object Destroy(float? force = null)
    {
        swimmers = null;
        return base.Destroy(force);
    }

    // tg: code/datums/elements/swimming_tile.dm:21
    [DmParams("target", "stamina_entry_cost", "ticking_stamina_cost", "ticking_oxy_damage", "exhaust_swimmer_prob")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object stamina_entry_cost = Dm.arg(__extra, 0) ?? 7;
        object ticking_stamina_cost = Dm.arg(__extra, 1) ?? 5;
        object ticking_oxy_damage = Dm.arg(__extra, 2) ?? 2;
        object exhaust_swimmer_prob = Dm.arg(__extra, 3) ?? 30;
        object dot = await base.Attach(target, Dm.forward(__extra, stamina_entry_cost, ticking_stamina_cost, ticking_oxy_damage, exhaust_swimmer_prob));
        if (!isturf(target))
            return ELEMENT_INCOMPATIBLE;

        this.stamina_entry_cost = stamina_entry_cost;
        this.ticking_stamina_cost = ticking_stamina_cost;
        this.ticking_oxy_damage = ticking_oxy_damage;
        this.exhaust_swimmer_prob = exhaust_swimmer_prob;

        RegisterSignals(target, Dm.list(COMSIG_ATOM_ENTERED, COMSIG_ATOM_AFTER_SUCCESSFUL_INITIALIZED_ON), nameof(enter_water));
        RegisterSignal(target, COMSIG_ATOM_EXITED, nameof(out_of_water));

        turf target_turf = (turf)target;
        foreach (mob_living drownee in Dm.each<mob_living>(target_turf.contents))
        {
            if (!Dm.truthy(Dm.bitand(drownee.flags_1, INITIALIZED_1))) //turfs initialize before movables
                continue;
            enter_water(target_turf, drownee);
        }
        return dot;
    }

    // tg: code/datums/elements/swimming_tile.dm:39
    [DmParams("source")]
    public override object Detach(datum source = null, params object[] __extra)
    {
        UnregisterSignal(source, Dm.list(COMSIG_ATOM_ENTERED, COMSIG_ATOM_AFTER_SUCCESSFUL_INITIALIZED_ON, COMSIG_ATOM_EXITED));
        turf source_turf = (turf)source;
        foreach (mob_living dry_guy in Dm.each<mob_living>(source_turf.contents))
            out_of_water(source_turf, dry_guy);
        return base.Detach(source, __extra);
    }

    /// When something enters the water set up to start drowning it
    // tg: code/datums/elements/swimming_tile.dm:46
    [SignalHandler]
    public virtual void enter_water(atom source = null, atom_movable swimmer = null, params object[] __extra)
    {
        if (swimmer is not mob_living living)
            return;

        if (QDELETED(living))
            return;

        if (HAS_TRAIT(living, TRAIT_IMMERSED))
            dip_in(living);

        if (Dm.@in(living, swimmers))
            return;

        RegisterSignal(living, SIGNAL_ADDTRAIT(TRAIT_IMMERSED), nameof(dip_in));
        RegisterSignal(living, COMSIG_QDELETING, nameof(on_swimmer_del));
        Dm.combine(ref swimmers, living);
    }

    /// When something exits the water it probably shouldn't drowning
    // tg: code/datums/elements/swimming_tile.dm:65
    [SignalHandler]
    public virtual void out_of_water(atom source = null, atom_movable landlubber = null, params object[] __extra)
    {
        UnregisterSignal(landlubber, Dm.list(SIGNAL_ADDTRAIT(TRAIT_IMMERSED), COMSIG_QDELETING));
        Dm.remove(ref swimmers, landlubber);
    }

    // tg: code/datums/elements/swimming_tile.dm:70
    [SignalHandler]
    public virtual void on_swimmer_del(atom source = null, params object[] __extra)
    {
        out_of_water(null, (atom_movable)source);
    }

    /// When we've validated that someone is actually in the water start drowning the-I mean, start swimming!
    // tg: code/datums/elements/swimming_tile.dm:75
    [SignalHandler]
    public virtual void dip_in(mob_living floater = null, params object[] __extra)
    {
        if (HAS_TRAIT(floater, TRAIT_SWIMMER) || (isvehicle(floater.buckled) || ismob(floater.buckled)) || !prob(Dm.num(exhaust_swimmer_prob)))
        {
            // Apply the status anyway for when they stop riding
            Waiting.NoSleep(floater.apply_status_effect(typeof(datum_status_effect_swimming), ticking_stamina_cost, ticking_oxy_damage));
            return;
        }

        //First, we determine our effective stamina entry cost baseline. This includes the value from the water, as well as any heavy clothing being worn. The strength trait halves this value.
        float effective_stamina_entry_cost = HAS_TRAIT(floater, TRAIT_STRENGTH) ? (Dm.num(stamina_entry_cost) + clothing_weight(floater)) : ((Dm.num(stamina_entry_cost) + clothing_weight(floater)) / 2);

        //Being in high gravity doubles our effective stamina cost
        float gravity_modifier = Dm.num(floater.has_gravity()) > STANDARD_GRAVITY ? 2 : 1;

        //If our floater has a specialized spine, include that as a factor.
        if (floater.get_organ_slot(ORGAN_SLOT_SPINE) is obj_item_organ_cyberimp_chest_spine potential_spine)
            effective_stamina_entry_cost *= potential_spine.athletics_boost_multiplier;

        //Finally, we get our athletics skill as a reduction to the stamina cost. This is a direct reduction.
        object skill_level = floater.mind?.get_skill_level(typeof(datum_skill_athletics));
        float athletics_skill = (Dm.truthy(skill_level) ? Dm.num(skill_level) : 1) - 1;

        Waiting.NoSleep(floater.apply_damage(clamp((effective_stamina_entry_cost - athletics_skill) * gravity_modifier, 1, 100), STAMINA));
        floater.mind?.adjust_experience(typeof(datum_skill_athletics), (Dm.num(stamina_entry_cost) * gravity_modifier) * 0.1f);
        Waiting.NoSleep(floater.apply_status_effect(typeof(datum_status_effect_exercised), 15 * SECONDS));
        Waiting.NoSleep(floater.apply_status_effect(typeof(datum_status_effect_swimming), ticking_stamina_cost, ticking_oxy_damage)); // Apply the status anyway for when they stop riding
    }

    /// The weight of our swimmers clothing, including slowdown, impacts the amount of stamina damage dealt on dipping in.
    // tg: code/datums/elements/swimming_tile.dm:103
    public virtual float clothing_weight(mob_living floater = null)
    {
        float extra_stamina_weight = 0;
        foreach (obj_item equipped_item in Dm.each<obj_item>(floater.get_equipped_items()))
        {
            // tg's ispath of an instance is never true: the shorts weigh like any other item
            if (ispath(equipped_item, typeof(obj_item_clothing_under_shorts)))
                continue;
            extra_stamina_weight += clamp(Dm.num(equipped_item.w_class) - 2, 0, 100) + Dm.num(equipped_item.slowdown); //Clothing that speeds us up reduces the stamina drain!
        }
        return extra_stamina_weight;
    }
}

///Added by the swimming_tile element. Drains stamina over time until the owner stops being immersed. Starts drowning them if they are prone or small.
// tg: code/datums/elements/swimming_tile.dm:113
public partial class datum_status_effect_swimming : datum_status_effect
{
    // tg: code/datums/elements/swimming_tile.dm:126
    [DmParams("new_owner", "ticking_stamina_cost", "ticking_oxy_damage")]
    public override async DmTask<object> on_creation(mob_living new_owner = null, params object[] __extra)
    {
        object ticking_stamina_cost = Dm.arg(__extra, 0) ?? 7;
        object ticking_oxy_damage = Dm.arg(__extra, 1) ?? 2;
        object dot = await base.on_creation(new_owner, Dm.forward(__extra, ticking_stamina_cost, ticking_oxy_damage));
        stamina_per_interval = ticking_stamina_cost;
        oxygen_per_interval = ticking_oxy_damage;
        if (!HAS_TRAIT(owner, TRAIT_SWIMMER))
            await owner.add_movespeed_modifier(typeof(datum_movespeed_modifier_swimming_deep));
        RegisterSignal(owner, SIGNAL_REMOVETRAIT(TRAIT_IMMERSED), nameof(stop_swimming));
        return dot;
    }

    // tg: code/datums/elements/swimming_tile.dm:134
    public override async DmTask<object> on_remove()
    {
        owner.remove_movespeed_modifier(typeof(datum_movespeed_modifier_swimming_deep));
        UnregisterSignal(owner, SIGNAL_REMOVETRAIT(TRAIT_IMMERSED));
        await DmTask.CompletedTask;
        return null;
    }

    // tg: code/datums/elements/swimming_tile.dm:138
    public override async DmTask<object> tick(object seconds_between_ticks = null)
    {
        if (HAS_TRAIT(owner, TRAIT_MOB_ELEVATED))
            return null;
        if (owner.buckled != null) // We're going to generously assume that being buckled to any mob or vehicle leaves you above water
        {
            if (isvehicle(owner.buckled) || ismob(owner.buckled))
                return null;
        }

        float effective_stamina_per_interval = HAS_TRAIT(owner, TRAIT_STRENGTH) ? Dm.num(stamina_per_interval) : (Dm.num(stamina_per_interval) / 2);

        float gravity_modifier = Dm.num(owner.has_gravity()) > STANDARD_GRAVITY ? 2 : 1;

        bool under_pressure = prob(drowning_process_probability * gravity_modifier);

        if (!HAS_TRAIT(owner, TRAIT_SWIMMER))
        {
            object skill_level = owner.mind?.get_skill_level(typeof(datum_skill_athletics));
            float athletics_skill = (Dm.truthy(skill_level) ? Dm.num(skill_level) : 1) - 1;
            await owner.apply_damage(clamp((effective_stamina_per_interval - (athletics_skill / 2)) * gravity_modifier, 1, 100), STAMINA);
        }

        // You might not be swimming but you can breathe
        if (HAS_TRAIT(owner, TRAIT_NODROWN) || HAS_TRAIT(owner, TRAIT_NOBREATH) || (Dm.num(owner.mob_size) >= MOB_SIZE_HUMAN && Dm.eq(owner.body_position, STANDING_UP)))
            return null;
        if (owner is mob_living_carbon carbon_owner)
        {
            if (carbon_owner.@internal != null || carbon_owner.external != null)
                return null;
        }
        if (owner is mob_living_basic basic_owner)
        {
            if (basic_owner.unsuitable_atmos_damage == 0)
                return null; // This mob doesn't "breathe"
        }
        await owner.apply_damage(Dm.num(oxygen_per_interval) * Dm.num(seconds_between_ticks), OXY);
        if (under_pressure)
            owner.losebreath += Dm.num(oxygen_per_interval);
        return null;
    }

    /// When we're not in the water any more this don't matter
    // tg: code/datums/elements/swimming_tile.dm:166
    [SignalHandler]
    public virtual void stop_swimming(params object[] __extra)
    {
        qdel(this);
    }
}

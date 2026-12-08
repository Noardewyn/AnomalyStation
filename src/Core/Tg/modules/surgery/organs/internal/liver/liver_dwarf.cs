// The port's own code (DV931; docs/ai/specs/dwarf.md): the dwarven liver, the dwarf's mutantliver, and its Liquid Courage (2.2). Not a
// translation; it stands on tg's liver (code/modules/surgery/organs/internal/liver/_liver.dm), tg's drunkenness
// (/datum/status_effect/inebriated, whose drunk value it reads in the bands of tg's Drunken Resilience quirk), tg's physiology keys, tg's
// mood events, tg's damage slowdown immunities and tg's sleep.
using System.Collections.Immutable;
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.DwarfDefines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.obj_item_organ_liver_dwarf))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.datum_mood_event_dwarf_dry_throat))]

namespace Anomaly.Core.Tg;

/// <summary>
/// DEVIATION(DV931): the dwarven liver, tg's liver with twice its health (200, as tg's cybernetic livers raise theirs) and
/// <see cref="DwarfDefines.TRAIT_STOUT_LIVER"/>, which tg's drunk code reads (a slower decay, slurring as its only side effect, a flat Tier 3
/// gun spread, no blackout). Its <see cref="on_life"/> puts the owner in a tier by tg's drunk value (<see cref="TierOf"/>) and keeps that
/// tier's effects on him: the physiology of <see cref="TierPhysiology"/>, the sober moodlet, the stamina recovery, the damage slowdown
/// immunity, the heal of <see cref="TierHeal"/> and the Ancestral Coma. The effects follow the liver: a transplanted dwarven liver gives them
/// to its new owner, and removing it takes them all back.
/// </summary>
[DmPath("/obj/item/organ/liver/dwarf")]
public partial class obj_item_organ_liver_dwarf : obj_item_organ_liver
{
    /// <summary>The mood event id of the sober moodlet.</summary>
    public const string SoberMood = "dwarf_sober";

    /// <summary>The source of the Tier 3 damage slowdown immunity.</summary>
    public const string FurySource = "stout_liver";

    /// <summary>Tier 2 and up: stamina damage wears off after 0.8 of tg's <c>stamina_regen_time</c> (tg has no gradual stamina regen).</summary>
    public const float StaminaRegenFactor = 0.8f;

    /// <summary>The Belly Slosh: a brute or burn hit of at least this much (after armour) pauses the brute and burn heal ...</summary>
    public const float SloshDamage = 5;

    /// <summary>... for this long (deciseconds).</summary>
    public const float SloshTime = 6 * SECONDS;

    /// <summary>The Ancestral Coma: this long asleep (deciseconds) ...</summary>
    public const float ComaTime = 20 * SECONDS;

    /// <summary>... healing this much brute, burn and stamina damage a second ...</summary>
    public const float ComaBrute = 1.25f, ComaBurn = 0.30f, ComaStamina = 2.50f;

    /// <summary>... and waking no drunker than this (Tier 2): it sobers him to this, never raises him to it.</summary>
    public const float ComaWake = 60;

    /// <summary>
    /// The physiology multipliers of each tier (0 to 3), on top of the species' (<see cref="datum_species_dwarf.Physiology"/>), taken back
    /// (the inverse) when the tier changes or the liver leaves. Tier 0's stamina 1.12 is the sober stamina; from Tier 1 the stamina is 1.00.
    /// Tier 3 keeps Tier 2's tool speed. The tool speed is the port's own key, a multiplier of a tool's delay.
    /// </summary>
    public static readonly ImmutableArray<ImmutableArray<(string Key, float Multiplier)>> TierPhysiology =
    [
        [(STAMINA, 1.12f), (PHYS_COEFF_TOOL_SPEED, 1 / 0.9f)],
        [],
        [(PHYS_COEFF_TOOL_SPEED, 1 / 1.15f)],
        [(PHYS_COEFF_TOOL_SPEED, 1 / 1.15f), (PHYS_COEFF_HUNGER_MOD, 2f)],
    ];

    /// <summary>The brute, burn and stamina damage each tier (0 to 3) heals a second; the brute and burn heal stops for the Belly Slosh.</summary>
    public static readonly ImmutableArray<(float Brute, float Burn, float Stamina)> TierHeal =
    [
        (0, 0, 0),
        (0.10f, 0, 0.25f),
        (0.20f, 0.10f, 0.40f),
        (0.35f, 0.15f, 0.60f),
    ];

    /// <summary>The tier whose effects are on the owner, or -1 when none are (not in a body).</summary>
    public int tier = -1;

    /// <summary>Whether the owner is in the Ancestral Coma (asleep since this liver put him to sleep).</summary>
    public bool in_coma;

    /// <summary>The world time until which the Belly Slosh stops the brute and burn heal.</summary>
    public float slosh_until;

    /// <summary>The world time until which no new coma comes: <see cref="DwarfDefines.STOUT_COMA_COOLDOWN"/> after any coma ends.</summary>
    public float coma_cooldown_until;

    /// <summary>Whether the Bacchus' Blessing now in the blood has had its coma (one a dose; cleared when it has left the blood).</summary>
    public bool bacchus_spent;

    /// <summary>The boozepwr of the strongest drink stronger than ale he has had since his last afterglow ended, or 0.</summary>
    public float afterglow_strength;

    /// <summary>The most of the drinks stronger than ale seen in his blood and stomach at once since his last afterglow ended.</summary>
    public float afterglow_volume;

    /// <summary>The world time the afterglow ends, once no drink is left in his blood and stomach; 0 while it has not started.</summary>
    public float afterglow_until;

    /// <summary>What was left of a running afterglow when a drink paused it (deciseconds), or -1 when none is paused.</summary>
    public float afterglow_paused = -1;

    /// <summary>The strongest drink stronger than ale had during a pause, and the most of such drinks seen at once then: a resumed
    /// afterglow can be lengthened only to what they alone give.</summary>
    public float pause_strength, pause_volume;

    /// <summary>Whether the owner is in a strong drink's afterglow, sobering at 1/<see cref="DwarfDefines.STOUT_AFTERGLOW_SLOWING"/> the rate.</summary>
    public bool in_afterglow => afterglow_until > 0 && world.time < afterglow_until;

    public obj_item_organ_liver_dwarf()
    {
        name = "dwarven liver";
        desc = "A heavy, dark liver, tough as old leather. It has seen a great deal of ale.";
        maxHealth = 2 * STANDARD_ORGAN_THRESHOLD;
    }

    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_STOUT_LIVER, INNATE_TRAIT);
        return dot;
    }

    /// <summary>The tier of a drunk value: tg's Drunken Resilience bands (below 6, 6 to 40, 41 to 60, 61 and up).</summary>
    public static int TierOf(float drunk_value)
        => drunk_value >= STOUT_TIER_3 ? 3 : drunk_value >= STOUT_TIER_2 ? 2 : drunk_value >= STOUT_TIER_1 ? 1 : 0;

    public override async DmTask<object> on_mob_insert(mob_living_carbon organ_owner = null, float? special = null, object movement_flags = null)
    {
        object dot = await base.on_mob_insert(organ_owner, special, movement_flags);
        RegisterSignal(organ_owner, COMSIG_MOB_APPLY_DAMAGE, nameof(on_owner_damaged));
        // into a sleeper (a coma whose liver was taken out, or any other sleep): no coma of this liver until the cooldown after he wakes
        if (organ_owner.IsSleeping() is datum_status_effect sleep)
            coma_cooldown_until = Math.Max(coma_cooldown_until, world.time + Math.Max(0, sleep.duration ?? 0) + STOUT_COMA_COOLDOWN);
        await update_tier(organ_owner);
        return dot;
    }

    public override async DmTask on_mob_remove(object organ_owner = null, float? special = null, object movement_flags = null)
    {
        await base.on_mob_remove(organ_owner, special, movement_flags);
        var who = organ_owner as mob_living_carbon;
        UnregisterSignal(who, COMSIG_MOB_APPLY_DAMAGE);
        await set_tier(who, -1);
        if (in_coma) // a coma ended by taking the liver out still has its cooldown
            coma_cooldown_until = world.time + STOUT_COMA_COOLDOWN;
        in_coma = false;
        slosh_until = 0;
        reset_afterglow();
        bacchus_spent = false; // a new body's own dose brings its coma
    }

    /// <summary>
    /// A strong drink's afterglow: while he drinks, the strongest boozepwr above ale's he has had counts (a stronger one raises it), and the
    /// most of those strong drinks seen in his blood and stomach at once; once no drink at all is left there (a weaker one keeps it from
    /// starting), he sobers slower for <see cref="DwarfDefines.STOUT_AFTERGLOW_PER_POINT"/> per point of that boozepwr above ale's, in full
    /// from <see cref="DwarfDefines.STOUT_AFTERGLOW_FULL_VOLUME"/> and proportionally shorter below; then it ends. It starts only after the
    /// drinking has finished, so it never raises a peak. A drink during it pauses it and it resumes with what was left; only a drink
    /// stronger than ale in the pause can lengthen it, and only to the larger of the remainder and what that drink alone would give.
    /// </summary>
    public virtual void update_afterglow(mob_living_carbon who)
    {
        (float strongest, float strongVolume, bool any) = STOUT_DRINKS(who);
        if (any && afterglow_until > 0) // a drink pauses a running afterglow, keeping what is left of it
        {
            afterglow_paused = Math.Max(0, afterglow_until - world.time);
            afterglow_until = 0;
        }
        if (strongest > 0)
        {
            afterglow_strength = Math.Max(afterglow_strength, strongest);
            afterglow_volume = Math.Max(afterglow_volume, strongVolume);
            if (afterglow_paused >= 0) // a strong drink in a pause counts on its own
            {
                pause_strength = Math.Max(pause_strength, strongest);
                pause_volume = Math.Max(pause_volume, strongVolume);
            }
        }
        if (any)
            return;
        if (afterglow_strength > 0 && afterglow_until == 0)
        {
            // a fresh one by the strongest drink and the most strong drink since the last reset; a resumed one keeps its remainder, and a
            // drink stronger than ale had in the pause can lengthen it only to what that drink alone would give
            float length = afterglow_paused < 0
                ? AfterglowLength(afterglow_strength, afterglow_volume)
                : Math.Max(afterglow_paused, pause_strength > 0 ? AfterglowLength(pause_strength, pause_volume) : 0);
            afterglow_until = world.time + Math.Max(length, 1);
            afterglow_paused = -1;
            pause_strength = pause_volume = 0;
        }
        else if (afterglow_until > 0 && world.time >= afterglow_until)
            reset_afterglow();
    }

    /// <summary>How long the afterglow of a drink this strong is, for this much of it (deciseconds).</summary>
    public static float AfterglowLength(float strength, float volume)
        => (strength - STOUT_STRONG_FROM) * STOUT_AFTERGLOW_PER_POINT * Math.Min(1, volume / STOUT_AFTERGLOW_FULL_VOLUME);

    private void reset_afterglow()
    {
        afterglow_strength = afterglow_volume = afterglow_until = 0;
        afterglow_paused = -1;
        pause_strength = pause_volume = 0;
    }

    /// <summary>Puts the owner in the tier of his drunk value now (also right after a drink at spawn, before the next life tick).</summary>
    public virtual async DmTask update_tier(mob_living_carbon who)
        => await set_tier(who, TierOf(Dm.num(who.get_drunk_amount())));

    /// <summary>Takes the old tier's effects off <paramref name="who"/> and puts the new tier's on (-1: none).</summary>
    public virtual async DmTask set_tier(mob_living_carbon who, int new_tier)
    {
        if (new_tier == tier || who == null)
            return;
        int old_tier = tier;
        tier = new_tier;
        if (old_tier >= 0)
        {
            foreach ((string key, float multiplier) in TierPhysiology[old_tier])
                MODIFY_PHYSIOLOGY(who, key, 1 / multiplier);
            if (old_tier == 0)
                who.clear_mood_event(SoberMood);
            if (old_tier >= 2)
                who.stamina_regen_time /= StaminaRegenFactor;
            if (old_tier >= 3)
                who.remove_movespeed_mod_immunities(FurySource, typeof(datum_movespeed_modifier_damage_slowdown));
        }
        if (new_tier >= 0)
        {
            foreach ((string key, float multiplier) in TierPhysiology[new_tier])
                MODIFY_PHYSIOLOGY(who, key, multiplier);
            if (new_tier == 0)
                await who.add_mood_event(SoberMood, typeof(datum_mood_event_dwarf_dry_throat));
            if (new_tier >= 2)
                who.stamina_regen_time *= StaminaRegenFactor;
            if (new_tier >= 3)
                who.add_movespeed_mod_immunities(FurySource, typeof(datum_movespeed_modifier_damage_slowdown));
        }
    }

    /// <summary>The Belly Slosh: a brute or burn hit of 5 or more pauses the brute and burn heal for 6 seconds.</summary>
    [SignalHandler]
    [DmCallable]
    public virtual void on_owner_damaged(datum source = null, object damage = null, object damagetype = null, params object[] __extra)
    {
        if ((Dm.eq(damagetype, BRUTE) || Dm.eq(damagetype, BURN)) && Dm.num(damage) >= SloshDamage)
            slosh_until = world.time + SloshTime;
    }

    public override async DmTask on_life(object seconds_per_tick = null)
    {
        await base.on_life(seconds_per_tick);
        mob_living_carbon who = owner;
        if (who == null || QDELETED(who))
            return;
        float spt = Dm.num(seconds_per_tick);
        update_afterglow(who);

        if (in_coma)
        {
            if (Dm.truthy(who.IsSleeping()))
            {
                await heal(who, ComaBrute * spt, ComaBurn * spt, ComaStamina * spt);
                return;
            }
            in_coma = false;
            coma_cooldown_until = world.time + STOUT_COMA_COOLDOWN;
            // the coma sobers him to 60; however the sleep ended (a full heal, a revival, another sleep outlasting the decay) it never
            // makes him drunker
            if (Dm.num(who.get_drunk_amount()) > ComaWake)
                await who.set_drunk_effect(ComaWake);
        }

        // the Ancestral Coma in place of tg's blackout (drunk.dm:213-217), and on the same terms: awake and not in crit; at 91 or with
        // Bacchus' Blessing in the blood. None for 3 minutes after the last one ended (91+ is then only Tier 3). The Bacchus trigger is once a
        // dose: any coma while it is in the blood (also one at 91+) spends it; the 91+ trigger is not limited by it.
        bool blessed = who.reagents is datum_reagents blood && Dm.truthy(blood.has_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing)));
        if (!blessed)
            bacchus_spent = false;
        if ((Dm.num(who.get_drunk_amount()) >= STOUT_COMA || (blessed && !bacchus_spent)) && world.time >= coma_cooldown_until
            && !IS_UNCONSCIOUS_OR_CRIT(who))
        {
            // only a sleep that took is a coma: one who cannot sleep (sleep immunity, godmode, stun immunity) stays drunk and decays
            await who.Sleeping(ComaTime);
            if (Dm.truthy(who.IsSleeping()))
            {
                in_coma = true;
                bacchus_spent |= blessed;
                to_chat(who, span_warning(I18n.T("The ale takes you down to sleep with your ancestors...")));
            }
        }

        await update_tier(who);
        if (in_coma || tier < 1)
            return;
        (float brute, float burn, float stamina) = TierHeal[tier];
        if (world.time < slosh_until)
            brute = burn = 0;
        await heal(who, brute * spt, burn * spt, stamina * spt);
    }

    private static async DmTask heal(mob_living_carbon who, float brute, float burn, float stamina)
    {
        bool update = false;
        if (brute > 0 && Dm.num(who.get_brute_loss()) > 0)
            update |= Dm.truthy(await who.adjust_brute_loss(-brute, updating_health: FALSE));
        if (burn > 0 && Dm.num(who.get_fire_loss()) > 0)
            update |= Dm.truthy(await who.adjust_fire_loss(-burn, updating_health: FALSE));
        if (stamina > 0 && Dm.num(who.get_stamina_loss()) > 0)
            await who.adjust_stamina_loss(-stamina);
        if (update)
            await who.updatehealth();
    }

    /// <summary>Drink It Off: from Tier 1, the biological poisons of <see cref="PurgedToxins"/> leave the blood at twice their rate.</summary>
    public override object handle_chemical(mob_living_carbon organ_owner = null, datum_reagent chem = null, object seconds_per_tick = null, object metabolization_rate = null)
    {
        object dot = base.handle_chemical(organ_owner, chem, seconds_per_tick, metabolization_rate);
        if (Dm.truthy(Dm.bitand(dot, COMSIG_MOB_STOP_REAGENT_TICK)) || Dm.truthy(Dm.bitand(organ_flags, ORGAN_FAILING)))
            return dot;
        if (tier < 1 || !PurgedToxins.Any(t => istype(chem, t)))
            return dot;
        // tg's metabolism removes the metabolized volume after this tick (metabolization_rate is REM times that volume): as much again, but
        // never so much that the reagent is gone before its own on_mob_life runs (an emptied reagent loses its holder); tg's removal empties it
        float metabolized = Dm.num(metabolization_rate) / REM();
        float extra = min(metabolized, Dm.num(chem.volume) - metabolized);
        if (extra > 0)
            Waiting.NoSleep(((datum_reagents)organ_owner.reagents).remove_reagent(chem.type, extra));
        return dot;
    }

    /// <summary>The poisons a dwarven liver from Tier 1 purges at twice the rate: venom, hunter spider venom, carpotoxin, histamine,
    /// mindbreaker and amanitin.</summary>
    public static readonly ImmutableArray<Type> PurgedToxins =
    [
        typeof(datum_reagent_toxin_venom),
        typeof(datum_reagent_toxin_hunterspider),
        typeof(datum_reagent_toxin_carpotoxin),
        typeof(datum_reagent_toxin_histamine),
        typeof(datum_reagent_toxin_mindbreaker),
        typeof(datum_reagent_toxin_amanitin),
    ];
}

/// <summary>DEVIATION(DV931): a dwarven liver's owner below Tier 1 (Stone-Sober).</summary>
[DmPath("/datum/mood_event/dwarf_dry_throat")]
public partial class datum_mood_event_dwarf_dry_throat : datum_mood_event
{
    public datum_mood_event_dwarf_dry_throat()
    {
        mood_change = -3;
        description = "My throat is drier than asteroid dust!";
    }
}

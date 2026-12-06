// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the Cybersun AI core that guards the haunted trading post (it casts a delayed lightning strike and a plasma beam
// barrage, and when it dies it takes the ruin's self-destruct queue with it), its death effect, and the two spells with their
// telegraphs. The var blocks, the AI controller and its behaviour tree are generated.

/// Boss for the hauntedtradingpost space ruin
/// It's a stationary AI core that casts spells
// tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:7
public partial class mob_living_basic_cybersun_ai_core : mob_living_basic
{
    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:7  #define LIGHTNING_ABILITY_TYPEPATH (file-local)
    private static readonly Type LIGHTNING_ABILITY_TYPEPATH = typeof(datum_action_cooldown_spell_pointed_lightning_strike);
    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:8  #define BARRAGE_ABILITY_TYPEPATH (file-local)
    private static readonly Type BARRAGE_ABILITY_TYPEPATH = typeof(datum_action_cooldown_spell_pointed_projectile_cybersun_barrage);

    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:38
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_IMMOBILIZED, INNATE_TRAIT);
        Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), typeof(obj_effect_temp_visual_cybersun_ai_core_death)));
        Waiting.NoSleep(AddElement(typeof(datum_element_relay_attackers)));
        DmList innate_actions = TgState.Current.mob_living_basic_cybersun_ai_core__Initialize__innate_actions ??= Dm.list(
            Dm.kv(LIGHTNING_ABILITY_TYPEPATH, BB_CYBERSUN_CORE_LIGHTNING),
            Dm.kv(BARRAGE_ABILITY_TYPEPATH, BB_CYBERSUN_CORE_BARRAGE));
        grant_actions_by_list(innate_actions);

        update_appearance();

        if (Dm.truthy(mapload) && Dm.truthy(donk_ai_master))
            return INITIALIZE_HINT_LATELOAD;
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:55
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        DmList dot = await base.update_overlays(__extra) as DmList;

        // Lights
        string lights_state = "lights_active";
        mutable_appearance lights_overlay = mutable_appearance(icon, lights_state) as mutable_appearance;
        lights_overlay.layer = FLOAT_LAYER;
        lights_overlay.appearance_flags = Dm.bitor(RESET_COLOR, KEEP_APART);
        Dm.append(ref dot, lights_overlay);
        Dm.Deferred("code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:63", "update_overlays: emissive_appearance(icon, lights_state, src), the lights' glow in the dark (DEVIATION DV12)");

        // Display
        string screen_state = "ai-red";
        if (stat == DEAD)
            screen_state = "ai-red_dead";

        mutable_appearance screen_overlay = mutable_appearance(icon, screen_state) as mutable_appearance;
        screen_overlay.layer = FLOAT_LAYER + 0.1f;
        screen_overlay.appearance_flags = Dm.bitor(RESET_COLOR, KEEP_APART);
        Dm.append(ref dot, screen_overlay);
        Dm.Deferred("code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:73", "update_overlays: emissive_appearance(icon, screen_state, src), the screen's glow in the dark (DEVIATION DV12)");
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:75
    public override void LateInitialize(params object[] __extra)
    {
        SSqueuelinks.add_to_queue(this, selfdestruct_queue_id);
        SSqueuelinks.pop_link(selfdestruct_queue_id);
    }

    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:79
    public override void MatchedLinks(object id = null, DmList partners = null) // id == queue id (for multiple queue objects)
    {
        if (!Dm.eq(id, selfdestruct_queue_id))
            return;
        foreach (datum partner in Dm.each<datum>(partners)) // all our partners in the selfdestruct queue are now registered to qdel if I die
            partner.RegisterSignal(this, COMSIG_QDELETING, nameof(datum.selfdelete));
    }

    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:85
    public override async DmTask<object> death(object gibbed = null, params object[] __extra)
    {
        do_sparks(number: 5, source: this);
        return await base.death(gibbed, __extra);
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:44  var/static/list/innate_actions (a proc-level static, rules 10.6)
    internal DmList mob_living_basic_cybersun_ai_core__Initialize__innate_actions;
}

// tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:89
public partial class obj_effect_temp_visual_cybersun_ai_core_death : obj_effect_temp_visual
{
    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:94
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        add_overlay("ai-red_dead");

        playsound(this, Dm.resource("sound/misc/metal_creak.ogg"), vol: 100, vary: TRUE, pressure_affected: FALSE);
        Shake(1, 0, 2 * SECONDS);
        _addtimer(Dm.@new<datum_callback>(this, nameof(gib)), Dm.num(duration) - 1, TIMER_DELETE_ME, file: "code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm", line: 99);
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:101
    public virtual void gib()
    {
        ///dramatic death animations
        turf my_turf = get_turf(this) as turf;
        Dm.@new<obj_effect_gibspawner_robot>(my_turf);
        playsound(loc as atom, Dm.resource("sound/effects/explosion/explosion2.ogg"), vol: 75, vary: TRUE, pressure_affected: FALSE);
        foreach (mob witness in Dm.each<mob>(range(10, this)))
        {
            if (!Dm.truthy(witness.client) || !isliving(witness))
                continue;
            shake_camera(witness, duration: 1.5f * SECONDS - (0.7f * get_dist(this, witness)), strength: 1);
        }
    }
}

/// Casts a lightning strike on a target after a delay
// tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:122
public partial class datum_action_cooldown_spell_pointed_lightning_strike : datum_action_cooldown_spell_pointed
{
    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:134
    public override async DmTask<object> cast(atom cast_on = null)
    {
        object dot = await base.cast(cast_on);
        //this is where the spell will hit. it will not move even if the target does, allowing the spell to be dodged.
        Dm.@new<obj_effect_temp_visual_lightning_strike>(get_turf(cast_on));
        playsound(owner, Dm.resource("sound/effects/sparks/sparks1.ogg"), vol: 120, vary: TRUE);
        return dot;
    }
}

// tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:140
public partial class obj_effect_temp_visual_lightning_strike : obj_effect_temp_visual
{
    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:153
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        damage_blacklist_typecache = typecacheof(damage_blacklist_typecache) as DmList;
        _addtimer(Dm.@new<datum_callback>(this, nameof(zap)), duration, TIMER_DELETE_ME, file: "code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm", line: 156);
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:158
    public virtual void zap()
    {
        Dm.@new<obj_effect_temp_visual_lightning_strike_zap>(loc);
        playsound(this, Dm.resource("sound/effects/magic/lightningbolt.ogg"), vol: 70, vary: TRUE);
        if (!isturf(loc))
            return;
        foreach (mob_living victim in Dm.each<mob_living>(loc.contents))
        {
            if (Dm.truthy(is_type_in_typecache(victim, damage_blacklist_typecache)))
                continue;
            to_chat(victim, span_warning(I18n.T("You are struck by a large bolt of electricity!")));
            Waiting.NoSleep(victim.electrocute_act(zap_damage, this, flags: Dm.bitor(SHOCK_NOGLOVES, SHOCK_NOSTUN)));
        }
    }
}

// tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:171
public partial class obj_effect_temp_visual_lightning_strike_zap : obj_effect_temp_visual
{
    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:177
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        do_sparks(number: rand(1, 3), source: this);
        return dot;
    }
}

// tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:181
public partial class datum_action_cooldown_spell_pointed_projectile_cybersun_barrage : datum_action_cooldown_spell_pointed_projectile
{
    // tg's override also names a second parameter, cast_on, that no caller ever passes
    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:195
    public override async DmTask<object> cast(atom cast_on = null)
    {
        turf my_turf = get_turf(owner) as turf;
        lockon_zone = get_turf(cast_on) as turf;
        if (lockon_zone == my_turf)
            return null;
        my_turf.Beam(lockon_zone, icon_state: "1-full", beam_color: COLOR_MEDIUM_DARK_RED, time: barrage_delay);
        playsound(lockon_zone, Dm.resource("sound/machines/terminal/terminal_prompt_deny.ogg"), vol: 60, vary: TRUE);
        StartCooldown(cooldown_time);
        return await base.cast(cast_on);
    }

    // tg: code/modules/mob/living/basic/ruin_defender/cybersun_aicore.dm:205
    public override async DmTask<object> fire_projectile(atom target = null)
    {
        target = lockon_zone;
        if (Dm.truthy(await do_after(owner, barrage_delay)))
            return await base.fire_projectile(target);
        return null;
    }
}

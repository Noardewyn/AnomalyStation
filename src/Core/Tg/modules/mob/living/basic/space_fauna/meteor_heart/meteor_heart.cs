// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the meteor heart, an immobile mob that grows out of a meteor's ground and fights with spikes and spine traps once
// it is attacked or its body is destroyed (its AI is off until then), and its death animation. The var blocks are generated.

// tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:7
public partial class mob_living_basic_meteor_heart : mob_living_basic
{
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:1-3 (file-local #defines)
    private const float HEARTBEAT_NORMAL = 1.2f * SECONDS;
    private const float HEARTBEAT_FAST = 0.6f * SECONDS;

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:5 (file-local #define SPIKES_ABILITY_TYPEPATH)
    private static readonly Type SPIKES_ABILITY_TYPEPATH = typeof(datum_action_cooldown_mob_cooldown_chasing_spikes);

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:41  var/static/list/innate_actions (a proc-level static, rules 10.6)
    private static ref DmList Initialize__innate_actions => ref TgState.Current.mob_living_basic_meteor_heart__Initialize__innate_actions;

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:35
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_IMMOBILIZED, INNATE_TRAIT);
        Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), typeof(obj_effect_temp_visual_meteor_heart_death)));
        Waiting.NoSleep(AddElement(typeof(datum_element_relay_attackers)));

        grant_actions_by_list(Initialize__innate_actions);
        Waiting.NoSleep((ai_controller as datum_ai_controller).force_ai_off());

        RegisterSignal(this, COMSIG_MOB_ABILITY_FINISHED, nameof(used_ability));
        RegisterSignal(this, COMSIG_ATOM_WAS_ATTACKED, nameof(aggro));

        foreach (obj_structure_meateor_fluff body_part in Dm.each<obj_structure_meateor_fluff>(view(5, this)))
            RegisterSignal(body_part, COMSIG_ATOM_DESTRUCTION, nameof(aggro));

        soundloop = Dm.@new<datum_looping_sound_heartbeat>(this, FALSE);
        soundloop.mid_length = HEARTBEAT_NORMAL;
        soundloop.pressure_affected = FALSE;
        soundloop.start();

        Waiting.NoSleep(AddComponent(typeof(datum_component_bloody_spreader)));
        return dot;
    }

    /// Called when we get mad at something, either for attacking us or attacking the nearby area
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:62
    public virtual async DmTask aggro()
    {
        datum_ai_controller controller = ai_controller as datum_ai_controller;
        if (Dm.eq(controller.ai_status, AI_STATUS_ON))
            return;
        await controller.clear_forced_off();
        if (Dm.eq(Dm.num(!Dm.truthy(controller.ai_status)), AI_STATUS_ON)) // sic: tg negates the status before comparing it, so this never returns
            return;
        icon_state = "heart_aggro";
        soundloop.set_mid_length(HEARTBEAT_FAST);
    }

    /// Called when we stop being mad
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:72
    public virtual async DmTask deaggro()
    {
        await (ai_controller as datum_ai_controller).force_ai_off();
        icon_state = "heart";
        soundloop.set_mid_length(HEARTBEAT_NORMAL);
    }

    /// Animate when using certain abilities
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:78
    [SignalHandler]
    public virtual void used_ability(mob_living owner = null, datum_action_cooldown_mob_cooldown ability = null)
    {
        if (!(ability != null && SPIKES_ABILITY_TYPEPATH.IsInstanceOfType(ability)))
            return;
        Shake(1, 0, 1.5f * SECONDS);
    }

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:84
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref soundloop);
        return base.Destroy(force);
    }
}

/// Dramatic death animation for the meteor heart mob
// tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:89
public partial class obj_effect_temp_visual_meteor_heart_death : obj_effect_temp_visual
{
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:3 (file-local #define)
    private const float HEARTBEAT_FRANTIC = 0.4f * SECONDS;

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:98
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        playsound(this, Dm.resource("sound/effects/magic/demon_dies.ogg"), vol: 100, vary: TRUE, pressure_affected: FALSE);
        Shake(2, 0, 3 * SECONDS);
        _addtimer(Dm.@new<datum_callback>(this, nameof(gib)), Dm.num(duration) - 1, TIMER_DELETE_ME, file: "code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm", line: 101);
        soundloop = Dm.@new<datum_looping_sound_heartbeat>(this, FALSE);
        soundloop.mid_length = HEARTBEAT_FRANTIC;
        soundloop.pressure_affected = FALSE;
        soundloop.start();
        return dot;
    }

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:108
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref soundloop);
        return base.Destroy(force);
    }

    /// Make this place a mess
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:113
    public virtual void gib()
    {
        playsound(loc as atom, Dm.resource("sound/effects/blob/attackblob.ogg"), vol: 100, vary: TRUE, pressure_affected: FALSE);
        turf my_turf = get_turf(this);
        Dm.@new<obj_effect_gibspawner_human>(my_turf);
        foreach (obj_structure eyeball in Dm.each_cast<obj_structure>(GLOB.meteor_eyeballs))
        {
            if (eyeball.z != z)
                continue;
            _addtimer(Dm.@new<datum_callback>(eyeball, nameof(atom.take_damage), eyeball.max_integrity), rand(0.5f * SECONDS, 2 * SECONDS), file: "code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm", line: 119); // pop!
        }
        foreach (mob murderer in Dm.each<mob>(range(10, this)))
        {
            if (!Dm.truthy(murderer.client) || isspaceturf(get_turf(murderer)))
                continue;
            shake_camera(murderer, duration: 2 * SECONDS, strength: 2);
        }
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart.dm:41  var/static/list/innate_actions
    internal DmList mob_living_basic_meteor_heart__Initialize__innate_actions = Dm.list(
        Dm.kv(typeof(datum_action_cooldown_mob_cooldown_chasing_spikes), BB_METEOR_HEART_GROUND_SPIKES),
        Dm.kv(typeof(datum_action_cooldown_mob_cooldown_spine_traps), BB_METEOR_HEART_SPINE_TRAPS));
}

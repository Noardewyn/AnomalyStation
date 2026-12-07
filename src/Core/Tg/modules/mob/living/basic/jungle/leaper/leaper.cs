// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/jungle/leaper/leaper.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/mob/living/basic/jungle/leaper/leaper.dm:1
public partial class mob_living_basic_leaper : mob_living_basic
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper.dm:53
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_change_force_on_death), Dm.named("move_resist", MOVE_RESIST_DEFAULT), Dm.named("pull_force", PULL_FORCE_DEFAULT)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_obeys_commands), pet_commands));
        Waiting.NoSleep(AddComponent(typeof(datum_component_seethrough_mob)));
        Waiting.NoSleep(AddElement(typeof(datum_element_wall_smasher)));
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), Dm.named("component_type", typeof(datum_component_riding_creature_leaper))));
        Waiting.NoSleep(AddElement(typeof(datum_element_footstep), Dm.named("footstep_type", FOOTSTEP_MOB_HEAVY)));
        var controller = (datum_ai_controller)ai_controller;
        var volley = Dm.@new<datum_action_cooldown_mob_cooldown_blood_rain>(this);
        Waiting.NoSleep(volley.Grant(this));
        controller.set_blackboard_key(BB_LEAPER_VOLLEY, volley);
        var flop = Dm.@new<datum_action_cooldown_mob_cooldown_belly_flop>(this);
        Waiting.NoSleep(flop.Grant(this));
        controller.set_blackboard_key(BB_LEAPER_FLOP, flop);
        var bubble = Dm.@new<datum_action_cooldown_mob_cooldown_projectile_attack_leaper_bubble>(this);
        Waiting.NoSleep(bubble.Grant(this));
        controller.set_blackboard_key(BB_LEAPER_BUBBLE, bubble);
        var toads = Dm.@new<datum_action_cooldown_spell_conjure_limit_summons_create_suicide_toads>(this);
        Waiting.NoSleep(toads.Grant(this));
        controller.set_blackboard_key(BB_LEAPER_SUMMON, toads);
        return result;
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper.dm:78
    public virtual void set_color_overlay(object toad_color)
    {
        dead_overlay = (mutable_appearance)mutable_appearance(icon, Dm.text("[]_dead_overlay", icon_state));
        dead_overlay.color = toad_color;
        living_overlay = (mutable_appearance)mutable_appearance(icon, Dm.text("[]_overlay", icon_state));
        living_overlay.color = toad_color;
        update_appearance(UPDATE_OVERLAYS);
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper.dm:86
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        var result = await base.update_overlays(__extra);
        if (Dm.eq(stat, DEAD) && dead_overlay != null)
            Dm.append(ref result, dead_overlay);
        else if (living_overlay != null)
            Dm.append(ref result, living_overlay);
        return result;
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper.dm:95
    public override async DmTask<object> throw_at(atom target = null, object range = null, object speed = null, atom thrower = null, float? spin = null, float? diagonals_first = null, datum_callback callback = null, float? force = null, float? gentle = null, object quickstart = null, Type throw_datum_typepath = null, params object[] __extra)
    {
        ADD_TRAIT(this, TRAIT_IMMOBILIZED, LEAPING_TRAIT);
        return await base.throw_at(target, range, speed, thrower, spin, diagonals_first, callback, force, gentle, quickstart, throw_datum_typepath, __extra);
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper.dm:99
    public override object throw_impact(atom hit_atom = null, datum_thrownthing throwingdatum = null, params object[] __extra)
    {
        var dot = base.throw_impact(hit_atom, throwingdatum, __extra);
        REMOVE_TRAIT(this, TRAIT_IMMOBILIZED, LEAPING_TRAIT);
        return dot;
    }
}

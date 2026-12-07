// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/heretic/influences.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_controller_global_vars
{
    public datum_reality_smash_tracker reality_smash_track;
}

public partial class obj_effect_heretic_influence : obj_effect
{
    // tg: code/modules/antagonists/heretic/influences.dm:176
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        GLOB.reality_smash_track ??= Dm.@new<datum_reality_smash_tracker>();
        GLOB.reality_smash_track.smashes.Add(this);
        generate_name();
        var appearance = Dm.image(icon, this, real_icon_state, OBJ_LAYER);
        add_alt_appearance(typeof(datum_atom_hud_alternate_appearance_basic_has_antagonist_heretic), "reality_smash", appearance);
        Waiting.Detach(AddElement(typeof(datum_element_block_turf_fingerprints)));
        Waiting.Detach(AddComponent(typeof(datum_component_redirect_attack_hand_from_turf), Dm.@new<datum_callback>(this, nameof(verify_user_can_see))));
        Waiting.Detach(AddComponent(typeof(datum_component_fishing_spot), GLOB.preset_fish_sources?[typeof(datum_fish_source_dimensional_rift)]));
        monitor = Dm.@new<datum_proximity_monitor_influence_monitor>(this, 7);
        return result;
    }

    // tg: code/modules/antagonists/heretic/influences.dm:189
    public object verify_user_can_see(mob user) => Dm.@in(user.mind, GLOB.reality_smash_track.tracked_heretics) ? TRUE : FALSE;

    // tg: code/modules/antagonists/heretic/influences.dm:192
    public override object Destroy(float? force = null)
    {
        GLOB.reality_smash_track?.smashes.Remove(this);
        qdel(monitor);
        monitor = null;
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/heretic/influences.dm:197
    public override DmTask<object> attack_hand_secondary(mob user = null, DmList modifiers = null)
    {
        if (user is not mob_living living || !Dm.truthy(user.mind?.has_antag_datum(typeof(datum_antagonist_heretic))))
            return DmTask<object>.FromResult(SECONDARY_ATTACK_CALL_NORMAL);
        if (Dm.truthy(being_drained))
            loc.balloon_alert(user, I18n.T("already being drained!"));
        else
            Waiting.Detach(drain_influence(living, 1));
        return DmTask<object>.FromResult(SECONDARY_ATTACK_CANCEL_ATTACK_CHAIN);
    }

    // tg: code/modules/antagonists/heretic/influences.dm:208
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (Dm.truthy(await drain_influence_with_codex(user, tool)))
            return ITEM_INTERACT_SUCCESS;
        return await base.item_interaction(user, tool, modifiers, __extra);
    }

    // tg: code/modules/antagonists/heretic/influences.dm:215
    public async DmTask<object> drain_influence_with_codex(mob_living user, obj_item item)
    {
        if (item is not obj_item_codex_cicatrix codex || Dm.truthy(being_drained))
            return FALSE;
        if (!Dm.truthy(codex.book_open))
            await codex.attack_self(user);
        Waiting.Detach(drain_influence(user, 2, codex.drain_speed));
        return TRUE;
    }

    // tg: code/modules/antagonists/heretic/influences.dm:229
    public async DmTask drain_influence(mob_living user, float knowledge_to_gain, float drain_speed = HERETIC_RIFT_DEFAULT_DRAIN_SPEED)
    {
        being_drained = TRUE;
        loc.balloon_alert(user, I18n.T("draining influence..."));
        var overlay = (mutable_appearance)mutable_appearance("icons/mob/effects/heretic_aura.dmi", "heretic_eye_dripping");
        if (drain_speed < HERETIC_RIFT_DEFAULT_DRAIN_SPEED)
        {
            overlay.pixel_y = 16;
            user.add_overlay(overlay);
        }
        if (!Dm.truthy(await do_after(user, drain_speed, this, cog_icon: null)))
        {
            being_drained = FALSE;
            loc.balloon_alert(user, I18n.T("interrupted!"));
            user.cut_overlay(overlay);
            return;
        }
        loc.balloon_alert(user, I18n.T("influence drained"));
        user.cut_overlay(overlay);
        if (user.mind?.has_antag_datum(typeof(datum_antagonist_heretic)) is datum_antagonist_heretic heretic)
        {
            await heretic.adjust_knowledge_points(knowledge_to_gain);
            heretic.SEND_SIGNAL(COMSIG_HERETIC_INFLUENCE_DRAINED, Dm.list(heretic));
        }
        after_drain(user);
    }

    // tg: code/modules/antagonists/heretic/influences.dm:260
    public void after_drain(mob_living user = null)
    {
        if (user != null)
        {
            to_chat(user, span_hypnophrase(Dm.text("[]", pick_list(HERETIC_INFLUENCE_FILE, "drain_message"))));
            to_chat(user, span_warning(I18n.T("[] begins to fade into reality!", this)));
        }
        var illusion = Dm.@new<obj_effect_visible_heretic_influence>(drop_location());
        illusion.name = Dm.text("\\improper") + pick_list(HERETIC_INFLUENCE_FILE, "drained") + " " + format_text(name);
        GLOB.reality_smash_track.num_drained++;
        qdel(this);
    }

    // tg: code/modules/antagonists/heretic/influences.dm:273
    public void generate_name() => name = Dm.text("\\improper") + pick_list(HERETIC_INFLUENCE_FILE, "prefix") + " " + pick_list(HERETIC_INFLUENCE_FILE, "postfix");
}

public partial class obj_effect_visible_heretic_influence : obj_effect
{
    // tg: code/modules/antagonists/heretic/influences.dm:85
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        _addtimer(Dm.@new<datum_callback>(this, nameof(show_presence)), 15 * SECONDS);
        Waiting.Detach(AddComponent(typeof(datum_component_fishing_spot), GLOB.preset_fish_sources?[typeof(datum_fish_source_dimensional_rift)]));
        var appearance = Dm.image(icon: "icons/effects/eldritch.dmi", loc: this, layer: OBJ_LAYER);
        appearance.@override = TRUE;
        add_alt_appearance(typeof(datum_atom_hud_alternate_appearance_basic_silicons), "pierced_reality", appearance);
        return result;
    }

    // tg: code/modules/antagonists/heretic/influences.dm:96
    public void show_presence() => animate(this, Dm.named("alpha", 255), Dm.named("time", 15 * SECONDS));

    // tg: code/modules/antagonists/heretic/influences.dm:99
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        var result = await base.attack_hand(user, modifiers, __extra);
        if (Dm.truthy(result) || user is not mob_living_carbon_human human)
            return result;
        if (Dm.truthy(human.mind?.has_antag_datum(typeof(datum_antagonist_heretic))))
            to_chat(user, span_boldwarning(I18n.T("You know better than to tempt forces out of your control!")));
        else if (human.get_active_hand() is obj_item_bodypart arm)
        {
            if (prob(25))
            {
                to_chat(user, span_userdanger(I18n.T("An otherwordly presence tears and atomizes your [] as you try to touch the hole in the very fabric of reality!", arm.name)));
                if (Dm.truthy(await arm.dismember()))
                    await arm.forceMove(this);
            }
            else
                to_chat(user, span_danger(I18n.T("You pull your hand away from the hole as the eldritch energy flails, trying to latch onto existence itself!")));
        }
        return TRUE;
    }

    // tg: code/modules/antagonists/heretic/influences.dm:123
    public override async DmTask<object> attack_tk(mob user = null)
    {
        if (user is not mob_living_carbon_human human)
            return null;
        if (Dm.truthy(human.mind?.has_antag_datum(typeof(datum_antagonist_heretic))))
            to_chat(user, span_boldwarning(I18n.T("You know better than to tempt forces out of your control!")));
        else if (Dm.truthy(human.can_block_magic(MAGIC_RESISTANCE_MIND)))
            visible_message(span_danger(I18n.T("Psychic endrils lash out from [], batting ineffectively at []'s head.", this, user)));
        else
        {
            visible_message(span_userdanger(I18n.T("Psychic tendrils lash out from [], psychically grabbing onto []'s psychically sensitive mind and tearing [] head off!", this, user, user.p_their())));
            if (human.get_bodypart(BODY_ZONE_HEAD) is obj_item_bodypart head && Dm.truthy(await head.dismember()))
                await head.forceMove(this);
            else
                await human.gib(DROP_ALL_REMAINS);
            human.investigate_log("has died from using telekinesis on a heretic influence.", INVESTIGATE_DEATHS);
            await dyn_explosion(get_turf(human), 1, flash_range: 1, flame_range: 1);
        }
        return COMPONENT_CANCEL_ATTACK_CHAIN;
    }

    // tg: code/modules/antagonists/heretic/influences.dm:152
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        var lines = await base.examine(user, __extra) as DmList;
        lines.Add(span_hypnophrase(Dm.text("[]", pick_list(HERETIC_INFLUENCE_FILE, "examine"))));
        if (user is mob_living_carbon_human human && !Dm.truthy(human.mind?.has_antag_datum(typeof(datum_antagonist_heretic))))
        {
            lines.Add(span_userdanger(I18n.T("Your mind burns as you stare at the tear!")));
            await human.adjust_organ_loss(ORGAN_SLOT_BRAIN, 10, 190);
            await human.add_mood_event("gates_of_mansus", typeof(datum_mood_event_gates_of_mansus));
        }
        return lines;
    }
}

public partial class datum_proximity_monitor_influence_monitor : datum_proximity_monitor
{
    // tg: code/modules/antagonists/heretic/influences.dm:288
    public override void on_entered(atom source = null, atom_movable arrived = null, turf old_loc = null)
    {
        base.on_entered(source, arrived, old_loc);
        if (arrived is not mob_living living || xray_cooldown > Dm.world.time ||
            !Dm.truthy(living.mind?.has_antag_datum(typeof(datum_antagonist_heretic))))
            return;
        Waiting.Detach(living.apply_status_effect(typeof(datum_status_effect_temporary_xray_eldritch)));
        xray_cooldown = Dm.world.time + 3 * MINUTES;
    }
}

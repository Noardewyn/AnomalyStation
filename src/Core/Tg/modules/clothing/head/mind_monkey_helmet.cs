// Translated from tgstation (snapshot 1d99bd7f): code/modules/clothing/head/mind_monkey_helmet.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the monkey mind magnification helmet. Put on a mindless monkey it polls the ghosts for one to take the monkey;
// a failed poll drops it with sparks and smoke that grow with each failure, and enough failures may enrage, kill, gorillize or gib
// the monkey. Taken off a magnified monkey it breaks. The var block is generated (D111).

//monkey sentience caps

// tg: code/modules/clothing/head/mind_monkey_helmet.dm:4
public partial class obj_item_clothing_head_helmet_monkey_sentience : obj_item_clothing_head_helmet
{
    // tg: code/modules/clothing/head/mind_monkey_helmet.dm:18
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        light_colors = Dm.num(rand(1, 3));
        update_appearance();
        return dot;
    }

    // tg: code/modules/clothing/head/mind_monkey_helmet.dm:23
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        Dm.append(ref dot, span_boldwarning(I18n.T("---WARNING: REMOVAL OF HELMET ON SUBJECT, OR REPEATED SENTIENCE GENERATION FAILURES MAY LEAD TO:---")));
        Dm.append(ref dot, span_warning(I18n.T("BLOOD RAGE")));
        Dm.append(ref dot, span_warning(I18n.T("BRAIN DEATH")));
        Dm.append(ref dot, span_warning(I18n.T("PRIMAL GENE ACTIVATION")));
        Dm.append(ref dot, span_warning(I18n.T("GENETIC MAKEUP MASS SUSCEPTIBILITY")));
        Dm.append(ref dot, span_notice(I18n.T("Warranty voided if helmet is placed after more than ")) + span_boldnotice(I18n.T("two")) + span_notice(I18n.T(" mind magnification failures.")));
        Dm.append(ref dot, span_boldnotice(I18n.T("Ask your CMO if mind magnification is right for you!")));
        return dot;
    }

    // tg: code/modules/clothing/head/mind_monkey_helmet.dm:33
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        object dot = await base.update_icon_state(__extra);
        icon_state = Dm.text("[][][]", Dm.initial(this, nameof(icon_state)), light_colors, magnification != null ? "up" : null);
        return dot;
    }

    // tg: code/modules/clothing/head/mind_monkey_helmet.dm:37
    public override async DmTask equipped__proc(mob user = null, object slot = null, float? initial = null)
    {
        await base.equipped__proc(user, slot, initial);
        if (!Dm.truthy(Dm.bitand(slot, ITEM_SLOT_HEAD)))
            return;
        if (!HAS_TRAIT(user, TRAIT_LESSER_HUMANOID) || Dm.truthy(user.ckey))
        {
            mob_living something = user as mob_living;
            to_chat(something, span_boldnotice(I18n.T("You feel a stabbing pain in the back of your head for a moment.")));
            await something.apply_damage(5, BRUTE, BODY_ZONE_HEAD, FALSE, FALSE, FALSE); //notably: no damage resist (it's in your helmet), no damage spread (it's in your helmet)
            playsound(this, Dm.resource("sound/machines/buzz/buzz-sigh.ogg"), 30, TRUE);
            return;
        }
        if (!Dm.truthy(Dm.bitand(GLOB.ghost_role_flags, GHOSTROLE_STATION_SENTIENCE)))
        {
            await say(I18n.T("ERROR: Central Command has temporarily outlawed monkey sentience helmets in this sector. NEAREST LAWFUL SECTOR: 2.537 million light years away."));
            return;
        }
        magnification = user as mob_living_carbon_human; //this polls ghosts
        visible_message(span_warning(I18n.T("[] powers up!", this)));
        playsound(this, Dm.resource("sound/machines/ping.ogg"), 30, TRUE);
        RegisterSignal(magnification, COMSIG_SPECIES_LOSS, nameof(make_fall_off));
        polling = TRUE;
        mob chosen_one = await SSpolling.poll_ghosts_for_target(check_jobban: ROLE_SENTIENCE, poll_time: 5 * SECONDS, checked_target: magnification, ignore_category: POLL_IGNORE_MONKEY_HELMET, alert_pic: magnification, role_name_text: I18n.T("mind-magnified monkey")) as mob;
        polling = FALSE;
        if (magnification == null)
            return;
        if (chosen_one == null)
        {
            UnregisterSignal(magnification, COMSIG_SPECIES_LOSS);
            magnification = null;
            visible_message(span_notice(I18n.T("[] falls silent and drops on the floor. Maybe you should try again later?", this)));
            if (particle_path != null)
                remove_shared_particles(particle_path);
            // switch(rage_chance): the ranges in tg's order (21 matches the third first)
            if (rage_chance >= -7 && rage_chance <= 0)
            {
                user.visible_message(span_notice(I18n.T("[] falls silent and drops on the floor. Try again later?", this)));
                playsound(this, Dm.resource("sound/machines/buzz/buzz-sigh.ogg"), 30, TRUE);
                particle_path = null;
            }
            else if (rage_chance >= 7 && rage_chance <= 13)
            {
                user.visible_message(span_notice(I18n.T("[] sparkles momentarily, then falls silent and drops on the floor. Maybe you should try again later?", this)));
                playsound(this, SFX_SPARKS, 30, TRUE);
                do_sparks(2, FALSE, this);
                particle_path = typeof(particles_smoke_steam_mild);
            }
            else if (rage_chance >= 14 && rage_chance <= 21)
            {
                user.visible_message(span_notice(I18n.T("[] sparkles and shatters ominously, then falls silent and drops on the floor. Maybe you shouldn't try again later.", this)));
                do_sparks(4, FALSE, this);
                playsound(this, SFX_SPARKS, 15, TRUE);
                playsound(this, SFX_SHATTER, 30, TRUE);
                particle_path = typeof(particles_smoke_steam_bad);
            }
            else if (rage_chance >= 21)
            {
                user.visible_message(span_notice(I18n.T("[] buzzes and smokes heavily, then falls silent and drops on the floor. This is clearly a bad idea.", this)));
                do_sparks(6, FALSE, this);
                playsound(this, Dm.resource("sound/machines/buzz/buzz-two.ogg"), 30, TRUE);
                particle_path = typeof(particles_smoke_steam);
            }
            rage_chance += 7;
            if (particle_path != null)
            {
                add_shared_particles(particle_path);
                _addtimer(Dm.@new<datum_callback>(this, nameof(remove_shared_particles), particle_path), 2 * MINUTES, file: "code/modules/clothing/head/mind_monkey_helmet.dm", line: 89);
                // VARSET_CALLBACK(src, particle_path, null): ___callbackvarset's datum branch for this var (particle_path__varset)
                _addtimer(Dm.@new<datum_callback>(this, nameof(particle_path__varset), null), 2 * MINUTES, file: "code/modules/clothing/head/mind_monkey_helmet.dm", line: 90);
            }

            if ((rage_chance > 0) && prob(rage_chance)) // too much spam means agnry gorilla running at you
                await malfunction(user as mob_living_carbon);
            await user.dropItemToGround(this);
            return;
        }

        magnification.PossessByPlayer(chosen_one.key);
        playsound(this, Dm.resource("sound/machines/microwave/microwave-end.ogg"), 100, FALSE);
        to_chat(magnification, span_notice(I18n.T("You're a mind magnified monkey! Protect your helmet with your life- if you lose it, your sentience goes with it!")));
        object policy = get_policy(ROLE_MONKEY_HELMET);
        if (Dm.truthy(policy))
            to_chat(magnification, policy);
        icon_state = Dm.text("[]up", icon_state);
    }

    /// VARSET_CALLBACK(src, particle_path, null)'s target: ___callbackvarset's datum branch (varset_callback.dm:8-23) for the var.
    [DmCallable]
    public virtual void particle_path__varset(object var_value)
    {
        particle_path = var_value as Type;
    }

    // tg: code/modules/clothing/head/mind_monkey_helmet.dm:105
    public override object Destroy(float? force = null)
    {
        Waiting.NoSleep(disconnect());
        return base.Destroy(force);
    }

    // tg: code/modules/clothing/head/mind_monkey_helmet.dm:109
    public virtual async DmTask disconnect()
    {
        if (magnification == null) //not put on a viable head
            return;
        if (!Dm.truthy(polling)) //put on a viable head, but taken off after polling finished.
        {
            if (magnification.client != null)
            {
                to_chat(magnification, span_userdanger(I18n.T("You feel your flicker of sentience ripped away from you, as everything becomes dim...")));
                magnification.ghostize(FALSE);
            }
            if (prob(10))
                await malfunction(magnification);
        }
        //either used up correctly or taken off before polling finished (punish this by destroying the helmet)
        UnregisterSignal(magnification, COMSIG_SPECIES_LOSS);
        playsound(this, Dm.resource("sound/machines/buzz/buzz-sigh.ogg"), 30, TRUE);
        playsound(this, SFX_SPARKS, 100, TRUE, SHORT_RANGE_SOUND_EXTRARANGE);
        visible_message(span_warning(I18n.T("[] fizzles and breaks apart!", this)));
        magnification = null;
        Dm.@new<obj_effect_decal_cleanable_ash>(drop_location()); //just in case they're in a locker or other containers it needs to use crematorium ash, see the path itself for an explanation
    }

    // tg: code/modules/clothing/head/mind_monkey_helmet.dm:126
    public virtual async DmTask malfunction(mob_living_carbon target = null)
    {
        switch (Dm.num(rand(1, 4)))
        {
            case 1: //blood rage
            {
                datum_ai_controller_monkey monky_controller = target.ai_controller as datum_ai_controller_monkey;
                monky_controller.set_trip_mode(mode: FALSE);
                monky_controller.set_blackboard_key(BB_MONKEY_AGGRESSIVE, TRUE);
                break;
            }
            case 2: //brain death
                await target.apply_damage(500, BRAIN, BODY_ZONE_HEAD, FALSE, FALSE, FALSE);
                break;
            case 3: //primal gene (gorilla)
                await target.gorillize();
                break;
            case 4: //genetic mass susceptibility (gib)
                await target.gib(DROP_ALL_REMAINS);
                break;
        }
    }

    // tg: code/modules/clothing/head/mind_monkey_helmet.dm:139
    public override async DmTask<object> dropped(mob user = null, float? silent = null, params object[] __extra)
    {
        object dot = await base.dropped(user, silent, __extra);
        if (magnification != null || Dm.truthy(polling))
            qdel(this); //runs disconnect code
        return dot;
    }

    // tg: code/modules/clothing/head/mind_monkey_helmet.dm:144
    [SignalHandler]
    public virtual void make_fall_off()
    {
        if (magnification != null)
        {
            visible_message(span_warning(I18n.T("[] falls off of []'s head as it changes shape!", this, magnification)));
            Waiting.NoSleep(magnification.dropItemToGround(this));
        }
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/datums/status_effects/debuffs/choke.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: choking on something stuck in the throat (a cigarette swallowed on a heavy hit). The choker is mute, loses
// breath, coughs on a loop, shakes their view and has a mood; a helper's Heimlich or a vomit gets it out. The var blocks are
// generated.

// Status effect given to you if you're choking on something
// tg: code/datums/status_effects/debuffs/choke.dm:2
public partial class datum_status_effect_choke : datum_status_effect
{
    // tg: code/datums/status_effects/debuffs/choke.dm:21
    [DmParams("new_owner", "choke_on", "flaming", "vomit_delay")]
    public override async DmTask<object> on_creation(mob_living new_owner = null, params object[] __extra)
    {
        atom_movable choke_on = Dm.arg(__extra, 0) as atom_movable;
        object flaming = Dm.arg(__extra, 1) ?? FALSE;
        object vomit_delay = Dm.arg(__extra, 2) ?? -1;
        choking_on_ref = WEAKREF(choke_on) as datum_weakref;
        this.flaming = flaming;
        this.duration = Dm.num(vomit_delay);
        return await base.on_creation(new_owner, __extra);
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:27
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        if (!iscarbon(owner)) // Ghosts do not have stomachs, and non carbons can't vomit
            return FALSE;
        atom_movable choking_on = choking_on_ref?.resolve() as atom_movable;
        if (choking_on == null)
            return FALSE;
        // If we've got an item, remove it from storage
        if (isitem(choking_on))
        {
            obj_item chokin_item = (obj_item)choking_on;
            if (Dm.truthy(Dm.bitand(chokin_item.item_flags, IN_INVENTORY)))
            {
                mob inventory_in = (mob)chokin_item.loc;
                await inventory_in.transferItemToLoc(chokin_item, owner, force: TRUE, silent: TRUE);
            }
            else if (!Dm.truthy(Dm.bitand(chokin_item.item_flags, IN_STORAGE)) || !Dm.truthy(await chokin_item.remove_item_from_storage(owner)))
                await choking_on.forceMove(owner); // backup
        }
        else
            await choking_on.forceMove(owner);
        RegisterSignal(owner, SIGNAL_ADDTRAIT(TRAIT_NOBREATH), nameof(no_breathing));
        RegisterSignal(owner, COMSIG_MOB_LOGOUT, nameof(on_logout));
        RegisterSignal(owner, COMSIG_LIVING_DEATH, nameof(on_death));
        // Of note, this means plasma lovers lose some methods of vomiting up
        RegisterSignal(owner, COMSIG_CARBON_VOMITED, nameof(on_vomit));
        RegisterSignal(owner, COMSIG_CARBON_ATTEMPT_EAT, nameof(attempt_eat));
        RegisterSignal(owner, COMSIG_CARBON_PRE_HELP, nameof(helped));
        RegisterSignal(owner, COMSIG_CARBON_PRE_MISC_HELP, nameof(shook));

        RegisterSignal(choking_on, COMSIG_QDELETING, nameof(remove_choke));
        RegisterSignal(choking_on, COMSIG_MOVABLE_MOVED, nameof(hazard_moved));
        ADD_TRAIT(owner, TRAIT_MUTE, CHOKING_TRAIT);

        await owner.add_mood_event(id, typeof(datum_mood_event_choke));
        //stop on death
        choke_loop = Dm.@new<datum_looping_sound_choking>(owner);
        check_audio_state();

        owner.visible_message(span_bolddanger(I18n.T("[] tries to speak, but can't! They're choking!", owner)),
            span_userdanger(I18n.T("You try to breathe, but there's a block! You're choking!")));

        //barticles
        if (Dm.truthy(flaming))
        {
            ash = Dm.@new<obj_effect_abstract_particle_holder>(owner, typeof(particles_smoke_ash), PARTICLE_ATTACH_MOB);
            float clear_in = rand(15 * SECONDS, 25 * SECONDS);
            if (duration != STATUS_EFFECT_PERMANENT)
                clear_in = Dm.num(min(duration, clear_in));
            _addtimer(Dm.@new<datum_callback>(this, nameof(clear_flame)), clear_in, file: "code/datums/status_effects/debuffs/choke.dm", line: 71);
        }
        return TRUE;
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:74
    public virtual object should_do_effects()
    {
        return Dm.num(owner.stat != DEAD && !HAS_TRAIT(owner, TRAIT_NOBREATH));
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:77
    public virtual void check_audio_state()
    {
        if (!Dm.truthy(should_do_effects()))
        {
            choke_loop.stop();
            return;
        }
        choke_loop.start();
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:83
    public override async DmTask<object> on_remove()
    {
        owner.clear_mood_event(id);
        REMOVE_TRAIT(owner, TRAIT_MUTE, CHOKING_TRAIT);
        clean_client();
        clear_flame();
        if (choke_loop != null)
            QDEL_NULL(ref choke_loop);
        await vomit_up();
        return await base.on_remove();
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:93
    public virtual void clean_client()
    {
        // juuust in case, reset our x and y's
        client client_owner = owner.canon_client;
        if (client_owner != null)
        {
            // Ok listen I want to use non relative animates here but BYOND WILL NOT LET ME
            // REEEEEEEEE
            client_owner.dm_camera_recoil = false;
            animate(client_owner, Dm.named("pixel_x", client_owner.pixel_x - delta_x), Dm.named("pixel_y", client_owner.pixel_y - delta_y), 0.05f * SECONDS, ANIMATION_PARALLEL);
        }
        delta_x = 0;
        delta_y = 0;
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:103
    public virtual void clear_flame()
    {
        flaming = FALSE;
        if (ash != null)
            QDEL_NULL(ref ash);
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:108
    public virtual async DmTask vomit_up()
    {
        atom_movable choking_on = choking_on_ref?.resolve() as atom_movable;
        if (choking_on != null && iscarbon(owner))
        {
            mob_living_carbon carbon_owner = (mob_living_carbon)owner;
            // This will yeet the thing we're choking on out of us
            await carbon_owner.vomit(vomit_flags: Dm.bitor(VOMIT_CATEGORY_DEFAULT, MOB_VOMIT_FORCE), lost_nutrition: 20, distance: 2);
        }
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:115
    [SignalHandler]
    public virtual void on_vomit(mob source = null, object distance = null, object force = null)
    {
        atom_movable choking_on = choking_on_ref?.resolve() as atom_movable;
        if (choking_on != null)
        {
            choking_on_ref = null;
            Waiting.NoSleep(choking_on.forceMove(get_turf(source))); // Gotta be on a tile to throw yourself bestie
            atom target = get_edge_target_turf(source, source.dir) as atom;
            Waiting.NoSleep(choking_on.throw_at(target, distance, 1, source));
        }
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:124
    public override object get_examine_text(mob examiner = null)
    {
        return span_boldwarning(I18n.T("[] [] choking!", owner.p_They(), owner.p_are()));
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:127
    [SignalHandler]
    public virtual void remove_choke(datum source = null)
    {
        if (!QDELETED(this))
            qdel(this);
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:132
    [SignalHandler]
    public virtual void hazard_moved(atom_movable source = null)
    {
        if (QDELETED(this))
            return;
        if (source.loc != owner)
            qdel(this);
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:139
    [SignalHandler]
    public virtual void no_breathing(mob_living source = null)
    {
        RegisterSignal(source, SIGNAL_REMOVETRAIT(TRAIT_NOBREATH), nameof(on_breathable));
        check_audio_state();
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:144
    [SignalHandler]
    public virtual void on_breathable(mob_living source = null)
    {
        UnregisterSignal(source, SIGNAL_REMOVETRAIT(TRAIT_NOBREATH));
        check_audio_state();
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:149
    [SignalHandler]
    public virtual void on_logout(datum source = null)
    {
        clean_client();
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:153
    [SignalHandler]
    public virtual void on_death(mob_living source = null)
    {
        RegisterSignal(source, COMSIG_LIVING_REVIVE, nameof(on_revive));
        check_audio_state();
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:158
    [SignalHandler]
    public virtual void on_revive(mob_living source = null)
    {
        UnregisterSignal(source, COMSIG_LIVING_REVIVE);
        check_audio_state();
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:163
    [SignalHandler]
    public virtual object attempt_eat(mob source = null, atom eating = null)
    {
        source.balloon_alert(source, I18n.T("can't get it down!"));
        return BLOCK_EAT_ATTEMPT;
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:168
    [SignalHandler]
    public virtual object helped(mob source = null, mob helping = null)
    {
        Waiting.Detach(heimlich(source, helping)); // INVOKE_ASYNC(src, PROC_REF(heimlich), source, helping)
        return COMPONENT_BLOCK_HELP_ACT;
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:173
    [SignalHandler]
    public virtual object shook(mob source = null, mob helping = null)
    {
        Waiting.Detach(heimlich(source, helping)); // INVOKE_ASYNC(src, PROC_REF(heimlich), source, helping)
        return COMPONENT_BLOCK_MISC_HELP;
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:178
    public virtual async DmTask heimlich(mob victim = null, mob aggressor = null)
    {
        if (victim == aggressor)
            return;
        if (Dm.truthy(DOING_INTERACTION_WITH_TARGET(aggressor, victim)))
        {
            victim.balloon_alert(aggressor, I18n.T("already helping!"));
            return;
        }
        if (Dm.truthy(DOING_INTERACTION(aggressor, "heimlich")))
        {
            victim.balloon_alert(aggressor, I18n.T("already helping someone!"));
            return;
        }

        if (!Dm.truthy(thrusting_continues(victim as mob_living, aggressor, before_work: TRUE)))
            return;
        await aggressor.start_pulling(victim);
        // I want the thing to look vaugely like the heimlich. Sue me
        await victim.setDir(aggressor.dir);

        string hand_name = I18n.T("hand");
        if (!iscarbon(aggressor))
            hand_name = I18n.T("paw"); // Fuck you

        mob_living livin_victim = (mob_living)victim;
        if (iscarbon(aggressor) && Dm.eq(livin_victim.body_position, STANDING_UP))
        {
            owner.visible_message(span_warning(I18n.T("[] wraps [] arms around []'s stomach, and begins thrusting [] fists towards themselves!", aggressor, aggressor.p_their(), victim, aggressor.p_their())),
                span_boldwarning(I18n.T("[] wraps [] arms around you, and begins thrusting their hands into your chest. [] that hurts!", aggressor, aggressor.p_their(), capitalize(GLOB.deity))));
        }
        else
        {
            owner.visible_message(span_warning(I18n.T("[] places [] []s on []'s back, and begins forcefully striking it!", aggressor, aggressor.p_their(), hand_name, victim)),
                span_boldwarning(I18n.T("You feel []'s []s on your back, and then repeated striking!", aggressor, hand_name)));
        }

        if (!Dm.truthy(await do_after(aggressor, 7 * SECONDS, victim, extra_checks: Dm.@new<datum_callback>(this, nameof(thrusting_continues), victim, aggressor), interaction_key: "heimlich")))
        {
            await aggressor.stop_pulling();
            return;
        }
        await aggressor.stop_pulling();

        atom_movable choking_on = choking_on_ref?.resolve() as atom_movable;
        owner.visible_message(span_green(I18n.T("[] vomits up []. [] gonna make it!", victim, choking_on, victim.p_Theyre())),
            span_green(I18n.T("You vomit up that accursed blockage. YOU CAN BREATHE! The broken chest is a hell of a price to pay.")));
        if (iscarbon(victim))
        {
            mob_living_carbon carbon_victim = (mob_living_carbon)victim;
            obj_item_bodypart chest = carbon_victim.get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart;
            await carbon_victim.cause_wound_of_type_and_severity(WOUND_BLUNT, chest, WOUND_SEVERITY_SEVERE, wound_source: "human force to the chest");
        }

        Dm.Deferred("code/datums/status_effects/debuffs/choke.dm:220", "heimlich: aggressor.client?.give_award(/datum/award/achievement/misc/samaritan, aggressor) (the achievements)");

        playsound(owner, Dm.resource("sound/mobs/humanoids/human/gag_vomit/crack_vomit.ogg"), 120, extrarange: 5, falloff_exponent: 4);
        await vomit_up();
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:225
    [SignalHandler]
    public virtual void mirror_dir(atom source = null, object old_dir = null, object new_dir = null)
    {
        owner.dir = Dm.num(new_dir);
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:229
    public virtual object thrusting_continues(mob_living victim = null, mob aggressor = null, float? before_work = null)
    {
        before_work ??= FALSE;
        if (iscarbon(aggressor))
        {
            float free_hands = 0;
            // Listen bud, you need at least 2 free hands for this
            for (int hand_i = 1; hand_i <= length(aggressor.held_items); hand_i++)
            {
                if (!Dm.truthy(aggressor.has_hand_for_held_index(hand_i)) || Dm.truthy(aggressor.held_items[hand_i]))
                    continue;
                free_hands += 1;
            }
            if (free_hands < 2)
            {
                victim.balloon_alert(aggressor, I18n.T("need 2 free hands!"));
                return FALSE;
            }
        }

        if (iscarbon(victim))
        {
            mob_living_carbon carbon_victim = (mob_living_carbon)victim;
            if (carbon_victim.stat == DEAD || HAS_TRAIT(carbon_victim, TRAIT_FAKEDEATH))
            {
                victim.balloon_alert(aggressor, I18n.T("too late..."));
                return FALSE;
            }
        }

        if (choking_on_ref == null)
            return FALSE;

        if (!Dm.truthy(before_work))
        {
            // This check isn't valid at first because it looks dumb if other things fail
            if (victim.pulledby != aggressor)
            {
                victim.balloon_alert(aggressor, I18n.T("must be able to move them!"));
                return FALSE;
            }

            // Similarly, but also this is a burden of knowhow that's cringe
            if (!Dm.eq(aggressor.dir, get_dir(aggressor, victim)))
            {
                victim.balloon_alert(aggressor, I18n.T("must be facing them!"));
                return FALSE;
            }

            // See above
            if (!Dm.eq(victim.dir, aggressor.dir))
            {
                victim.balloon_alert(aggressor, I18n.T("must be facing the same way!"));
                return FALSE;
            }
        }

        // If we ain't starting, deal a tad bit of brute, as a treat
        // Note, we attempt to process 10 times a second, so over 7 seconds this'll deal 14 brute
        if (!Dm.truthy(before_work))
            Waiting.NoSleep(victim.adjust_brute_loss(0.2f));
        return TRUE;
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:272
    public override async DmTask<object> tick(object seconds_between_ticks = null)
    {
        if (!Dm.truthy(should_do_effects()))
            return null;

        await deal_damage(seconds_between_ticks);

        client client_owner = owner.client;
        if (client_owner != null)
            do_vfx(client_owner);
        return null;
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:282
    public virtual async DmTask deal_damage(object seconds_between_ticks = null)
    {
        owner.losebreath += 1 * Dm.num(seconds_between_ticks); // 1 breath loss a second. This will deal additional breath damage, and prevent breathing
        if (Dm.truthy(flaming))
        {
            await owner.apply_damage(2 * Dm.num(seconds_between_ticks), BURN, BODY_ZONE_HEAD, attacking_item: "choking");
            await owner.apply_damage(2 * Dm.num(seconds_between_ticks), STAMINA);
        }
    }

    // tg: code/datums/status_effects/debuffs/choke.dm:288
    public virtual void do_vfx(client vfx_on = null)
    {
        float old_x = delta_x;
        delta_x = WRAP(delta_x + rand(1, 6), -13, 13);
        float old_y = delta_y;
        delta_y = WRAP(delta_y + rand(1, 6), -13, 13);
        // We run on fast process, which procs us once every 0.2 seconds. We want to move every 0.05, so we do 4 animates
        // In other news, ANIMATION_RELATIVE does not work on client.pixel_x/y. Thanks byond
        // DEVIATION(DV96): the chain that follows is a shake (the replicator sends the client's last chain with its kind)
        vfx_on.dm_camera_recoil = false;
        animate(vfx_on, Dm.named("pixel_x", vfx_on.pixel_x + (delta_x - old_x)), Dm.named("pixel_y", vfx_on.pixel_y + (delta_y - old_y)), Dm.named("time", 0.05f * SECONDS), Dm.named("flags", ANIMATION_PARALLEL));
        for (int i = 1; i <= 3; i++)
        {
            old_x = delta_x;
            delta_x = WRAP(delta_x + rand(1, 6), -13, 13);
            old_y = delta_y;
            delta_y = WRAP(delta_y + rand(1, 6), -13, 13);
            animate(Dm.named("pixel_x", vfx_on.pixel_x + (delta_x - old_x)), Dm.named("pixel_y", vfx_on.pixel_y + (delta_y - old_y)), Dm.named("time", 0.05f * SECONDS));
        }
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/datums/status_effects/cuffed_item.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the status effect of an item cuffed to a wrist (the cuffable item element, elements/cuffable_item.cs), its
// alert (the item and the cuffs drawn on the HUD style's background; a click starts removing the cuffs) and the chain that
// keeps a dropped or snatched item next to its owner (chained_together: a leash, a tug and a "chain" beam). The var blocks
// are generated.

/**
 * The status effect given by the cuffable_item.
 * It basically binds an item to your arm, basically making it undroppable until the cuffs or item are removed, usually done by one of:
 * - clicking the status alert
 * - using the topic hyperlink
 * - strip menu for others
 * - alternatively, dismemberment or destroying the item
 */
// tg: code/datums/status_effects/cuffed_item.dm:9
public partial class datum_status_effect_cuffed_item : datum_status_effect
{
    // tg: code/datums/status_effects/cuffed_item.dm:22
    [DmParams("new_owner", "cuffed", "cuffs")]
    public override async DmTask<object> on_creation(mob_living new_owner = null, params object[] __extra)
    {
        this.cuffed = Dm.arg(__extra, 0) as obj_item;
        this.cuffs = Dm.arg(__extra, 1) as obj_item_restraints_handcuffs;
        object dot = await base.on_creation(new_owner, __extra); //throws the alert and all
        if (QDELETED(this))
            return dot;
        linked_alert.update_appearance(UPDATE_OVERLAYS);
        return dot;
    }

    // tg: code/datums/status_effects/cuffed_item.dm:30
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        await owner.temporarilyRemoveItemFromInventory(cuffs, force: TRUE);
        cuffed_to = owner.get_inactive_hand() as obj_item_bodypart_arm;
        // NB: This is the only time we init a link without having any other signal registered
        // This can cause issues due do signal registration order where some stuff gets resolved before the link instead of after the link
        if (cuffed_to == null || !Dm.truthy(update_link()))
        {
            cuffed_to = null; // we need to keep track if the cuffing failed, so we don't "revert" the nonexistent slowdown
            await owner.put_in_hands(cuffs);
            qdel(this);
            return FALSE;
        }

        RegisterSignals(cuffed, Dm.list(COMSIG_ITEM_EQUIPPED, COMSIG_ITEM_DROPPED, COMSIG_MOVABLE_MOVED), nameof(check_for_link));
        RegisterSignal(cuffed, COMSIG_QDELETING, nameof(cleanup_effect));
        RegisterSignal(cuffed, COMSIG_ATOM_UPDATE_APPEARANCE, nameof(on_item_update_appearance));
        RegisterSignal(cuffed, COMSIG_ATOM_EXAMINE, nameof(cuffed_examine));
        RegisterSignal(cuffed, COMSIG_TOPIC, nameof(topic_handler));
        RegisterSignal(cuffed, COMSIG_ITEM_GET_STRIPPABLE_ALT_ACTIONS, nameof(get_strippable_action));
        RegisterSignal(cuffed, COMSIG_ITEM_STRIPPABLE_ALT_ACTION, nameof(do_strippable_action));
        RegisterSignal(cuffed, COMSIG_ITEM_PRE_STORAGE_INSERTION, nameof(block_storage_insert));
        RegisterSignal(cuffed, COMSIG_ITEM_PRE_CUFFED_TO_MOB, nameof(block_item_cuff));
        RegisterSignal(cuffed, COMSIG_ITEM_PRE_UNEQUIP, nameof(try_unequip));

        RegisterSignals(cuffs, Dm.list(COMSIG_ITEM_EQUIPPED, COMSIG_QDELETING, COMSIG_MOVABLE_MOVED), nameof(cleanup_effect));
        RegisterSignal(cuffs, COMSIG_ATOM_UPDATE_APPEARANCE, nameof(on_item_update_appearance));

        await cuffed_to.set_speed_modifiers(cuffed_to.interaction_modifier + 0.25f, cuffed_to.click_cd_modifier + 0.25f);
        RegisterSignal(cuffed_to, COMSIG_QDELETING, nameof(cleanup_effect));
        RegisterSignal(cuffed_to, COMSIG_BODYPART_REMOVED, nameof(cuffed_to_removed));

        RegisterSignal(owner, COMSIG_MOVABLE_MOVED, nameof(check_for_link));

        owner.log_message(Dm.text("bound [] to [] with restraints", cuffed, owner.p_themselves()), LOG_GAME);
        SSblackbox?.record_feedback("tally", "cuffed_item", 1, cuffed.type);

        return TRUE;
    }

    // tg: code/datums/status_effects/cuffed_item.dm:66
    public override async DmTask<object> on_remove()
    {
        //Prevent possible recursions from these signals
        UnregisterSignal(cuffed, Dm.list(
            COMSIG_ATOM_EXAMINE,
            COMSIG_ATOM_UPDATE_APPEARANCE,
            COMSIG_ITEM_DROPPED,
            COMSIG_ITEM_EQUIPPED,
            COMSIG_ITEM_GET_STRIPPABLE_ALT_ACTIONS,
            COMSIG_ITEM_PRE_CUFFED_TO_MOB,
            COMSIG_ITEM_PRE_STORAGE_INSERTION,
            COMSIG_ITEM_PRE_UNEQUIP,
            COMSIG_ITEM_STRIPPABLE_ALT_ACTION,
            COMSIG_MOVABLE_MOVED,
            COMSIG_QDELETING,
            COMSIG_TOPIC
        ));
        UnregisterSignal(cuffs, Dm.list(
            COMSIG_ATOM_UPDATE_APPEARANCE,
            COMSIG_ITEM_EQUIPPED,
            COMSIG_MOVABLE_MOVED,
            COMSIG_QDELETING
        ));
        if (cuffed_to != null)
        {
            UnregisterSignal(cuffed_to, Dm.list(
                COMSIG_BODYPART_REMOVED,
                COMSIG_QDELETING
            ));
        }
        UnregisterSignal(owner, Dm.list(
            COMSIG_CARBON_POST_ATTACH_LIMB,
            COMSIG_MOVABLE_MOVED
        ));
        cuffed = null;

        if (!QDELETED(cuffs))
        {
            cuffs.on_uncuffed(wearer: owner);
            if (!QDELETED(owner) && cuffs.loc == owner && !Dm.@in(cuffs, owner.get_equipped_items(INCLUDE_POCKETS | INCLUDE_HELD)))
                await cuffs.forceMove(owner.drop_location() as atom);
        }
        cuffs = null;

        if (cuffed_to != null)
        {
            await cuffed_to.set_speed_modifiers(cuffed_to.interaction_modifier - 0.25f, cuffed_to.click_cd_modifier - 0.25f);
            cuffed_to = null;
        }

        break_leash();
        return null;
    }

    ///Called when someone examines the owner twice, so they can know if someone has a cuffed item
    // tg: code/datums/status_effects/cuffed_item.dm:112
    public override object get_examine_text(mob examiner = null)
    {
        object handcuff_text = cuffs.examine_title(examiner);
        if (isliving(examiner) && get_dist(examiner, get_turf(cuffed)) <= 2)
            handcuff_text = Dm.text("<a href='byond://?src=[];remove_cuffs_item=1'>[]</a>", REF(cuffed), handcuff_text);

        return span_notice(I18n.T("There is [] bound to [] [] by [].", cuffed.examine_title(examiner), owner.p_their(), cuffed_to.plaintext_zone, handcuff_text));
    }

    /// What happens if the limb we're cuffed to is removed?
    // tg: code/datums/status_effects/cuffed_item.dm:120
    [SignalHandler]
    public virtual void cuffed_to_removed(datum source = null, mob_living_carbon owner = null, object special = null)
    {
        // if special we will just wait for the new limb
        if (Dm.truthy(special))
        {
            UnregisterSignal(cuffed_to, Dm.list(COMSIG_QDELETING, COMSIG_BODYPART_REMOVED));
            Waiting.NoSleep(cuffed_to.set_speed_modifiers(cuffed_to.interaction_modifier - 0.25f, cuffed_to.click_cd_modifier - 0.25f));
            cuffed_to = null;
            RegisterSignal(owner, COMSIG_CARBON_POST_ATTACH_LIMB, nameof(new_cuffed_to_attached));
            return;
        }
        // otherwise we wipe the effect
        qdel(this);
    }

    /// Specifically if our cuffed limb is removed "specially", change it to the newly applied arm
    // tg: code/datums/status_effects/cuffed_item.dm:133
    [SignalHandler]
    public virtual void new_cuffed_to_attached(datum source = null, obj_item_bodypart limb = null, object special = null)
    {
        if (!istype(limb, typeof(obj_item_bodypart_arm)))
            return;

        cuffed_to = limb as obj_item_bodypart_arm;
        Waiting.NoSleep(cuffed_to.set_speed_modifiers(cuffed_to.interaction_modifier + 0.25f, cuffed_to.click_cd_modifier + 0.25f));
        RegisterSignal(cuffed_to, COMSIG_QDELETING, nameof(cleanup_effect));
        RegisterSignal(cuffed_to, COMSIG_BODYPART_REMOVED, nameof(cuffed_to_removed));
        UnregisterSignal(owner, COMSIG_CARBON_POST_ATTACH_LIMB);
    }

    /// Hooking doUnEquip to stop all forms of unequipping the item to an inappropriate location (such as in another object's contents)
    // tg: code/datums/status_effects/cuffed_item.dm:146
    [SignalHandler]
    public virtual object try_unequip(datum source = null, object force = null, atom newloc = null, object no_move = null, object invdrop = null, object silent = null)
    {
        // moving to turf is fine, that's just dropping
        // moving to mob is also fine, that's just picking up or pocketing
        // but moving to an object will almost always be a disaster so prevent it
        // of course, stuff like forceMove will override this - but update_link() acts as a failsafe to break the link
        return (!Dm.truthy(force) && isobj(newloc)) ? COMPONENT_ITEM_BLOCK_UNEQUIP : NONE;
    }

    /// Check if we need to spawn the tether effect or not
    // tg: code/datums/status_effects/cuffed_item.dm:155
    [SignalHandler]
    public virtual void check_for_link(params object[] __extra)
    {
        if (!Dm.truthy(update_link()))
            qdel(this);
    }

    /// Updates our link and beam effect based on our state
    /// Returns TRUE if we are in a valid link state, FALSE otherwise
    // tg: code/datums/status_effects/cuffed_item.dm:162
    public virtual object update_link()
    {
        // when held, we need no tether
        if (cuffed.loc == owner)
            return break_leash();

        // when on the ground, init a tether between item <-> owner
        if (isturf(cuffed.loc))
        {
            if (Dm.truthy(cuffed.anchored) || cuffed.move_resist > owner.move_force)
                return init_leash(cuffed, owner);
            return init_leash(owner, cuffed);
        }

        // when being picked up by something else, init a tether between grabber <-> owner
        if (ismovable(cuffed.loc) && isturf(cuffed.loc.loc))
        {
            atom_movable leash_to = cuffed.loc as atom_movable;
            if (Dm.truthy(leash_to.anchored) || leash_to.move_resist > owner.move_force)
                return init_leash(leash_to, owner);
            return init_leash(owner, leash_to);
        }

        // we have no idea where it is...
        return FALSE;
    }

    /// Inits the leash and beam effect to the given target, cleaning up old ones if necessary
    /// Return TRUE if the leash was successfully applied or did not need to be applied, FALSE if it failed to apply
    // tg: code/datums/status_effects/cuffed_item.dm:185
    public virtual object init_leash(atom_movable leash_from = null, atom_movable leash_to = null)
    {
        if (link_effect != null)
        {
            if (link_effect.parent == leash_to)
                return TRUE;
            break_leash();
        }

        link_effect = Waiting.NoSleep(leash_to.AddComponentFrom(REF(this), typeof(datum_component_chained_together), Dm.named("chained_to", leash_from))) as datum_component_chained_together;
        if (!QDELETED(link_effect))
            return TRUE; // successful application

        // chain component failed to apply
        if (ismob(leash_to))
        {
            mob leash_to_mob = leash_to as mob;
            _addtimer(Dm.@new<datum_callback>(this, nameof(eject_item), leash_to_mob), 1, file: "code/datums/status_effects/cuffed_item.dm", line: 198);
            return TRUE; // we're returning true despite failing because we have unique fail behavior
        }
        return FALSE;
    }

    // tg: code/datums/status_effects/cuffed_item.dm:203
    public virtual object break_leash()
    {
        if (link_effect != null)
        {
            UnregisterSignal(link_effect.parent, COMSIG_MOVABLE_SET_ANCHORED);
            link_effect.parent.RemoveComponentSource(REF(this), typeof(datum_component_chained_together));
            link_effect = null;
        }
        return TRUE;
    }

    // Delayed unequip after an invalid pickup. This sucks but I can't think of a better way around due to move order shenanigans
    // tg: code/datums/status_effects/cuffed_item.dm:211
    public virtual async DmTask<object> eject_item(mob leash_to_mob = null)
    {
        if (QDELETED(this) || cuffed.loc != leash_to_mob)
            return null;
        if (!Dm.truthy(await leash_to_mob.dropItemToGround(cuffed)))
        {
            qdel(this);
            return null;
        }
        to_chat(leash_to_mob, span_warning(I18n.T("[] binding [] to [] tugs it out of your grasp!", cuffs, cuffed, owner)));
        return null;
    }

    /// Stops it from being stored anywhere
    // tg: code/datums/status_effects/cuffed_item.dm:220
    [SignalHandler]
    public virtual object block_storage_insert(obj_item source = null, atom target_storage = null, mob user = null, object force = null, object messages = null)
    {
        if (Dm.truthy(messages))
            target_storage.balloon_alert(user, I18n.T("can't store [] while cuffed!", source.name));
        return BLOCK_STORAGE_INSERT;
    }

    /// Stops double cuff
    // tg: code/datums/status_effects/cuffed_item.dm:227
    [SignalHandler]
    public virtual object block_item_cuff(obj_item source = null, mob cuffer = null, obj_item cuffs = null)
    {
        source.balloon_alert(cuffer, I18n.T("cuffed to someone else!"));
        return BLOCK_ITEM_CUFF;
    }

    ///What happens if one of the items is moved away from the mob
    // tg: code/datums/status_effects/cuffed_item.dm:233
    [SignalHandler]
    public virtual void cleanup_effect(params object[] __extra)
    {
        qdel(this);
    }

    ///Tell the player that the item is stuck to their hands someway. Also another way to trigger the try_remove_cuffs proc.
    // tg: code/datums/status_effects/cuffed_item.dm:238
    [SignalHandler]
    public virtual void cuffed_examine(obj_item item = null, mob user = null, DmList examine_texts = null)
    {
        object cuff_text = cuffs.examine_title(user);
        if (isliving(user) && get_dist(user, get_turf(cuffed)) <= CARBON_EXAMINE_EMBEDDING_MAX_DIST + 1)
            cuff_text = Dm.text("<a href='byond://?src=[];remove_cuffs_item=1'>[]</a>", REF(item), cuff_text);

        Dm.append(ref examine_texts, span_notice(I18n.T("[] cuffed to [] [] by [].", item.p_Theyre(), user == owner ? I18n.T("your") : I18n.T("[]'s", owner), cuffed_to.plaintext_zone, cuff_text)));
    }

    /// This mainly exists as a fallback in the rare case the alert icon is not reachable (too many alerts?). You should be somewhat able to examine items while blind so all good.
    // tg: code/datums/status_effects/cuffed_item.dm:248
    [SignalHandler]
    public virtual void topic_handler(atom source = null, object user = null, object href_list = null)
    {
        if (Dm.truthy((href_list as DmList)?["remove_cuffs_item"]))
            Waiting.Detach(try_remove_cuffs(user as mob_living)); // INVOKE_ASYNC
    }

    // tg: code/datums/status_effects/cuffed_item.dm:254
    [SignalHandler]
    public virtual void get_strippable_action(obj_item source = null, atom owner = null, mob user = null, DmList alt_actions = null)
    {
        Dm.append(ref alt_actions, "remove_item_cuffs");
    }

    // tg: code/datums/status_effects/cuffed_item.dm:258
    [SignalHandler]
    public virtual object do_strippable_action(obj_item source = null, atom owner = null, mob user = null, object action_key = null)
    {
        if (!Dm.eq(action_key, "remove_item_cuffs"))
            return NONE;
        if (source != cuffed || !isliving(user))
            return NONE;

        Waiting.Detach(try_remove_cuffs(user as mob_living)); // INVOKE_ASYNC
        return COMPONENT_ALT_ACTION_DONE;
    }

    ///The main proc responsible for attempting to remove the hancfuss.
    // tg: code/datums/status_effects/cuffed_item.dm:269
    public virtual async DmTask<object> try_remove_cuffs(mob_living user = null)
    {
        object interaction_key = REF(this);
        if (Dm.truthy(LAZYACCESS(user.do_afters, interaction_key)))
            return FALSE;

        if (!Dm.truthy(Dm.bitand(user.mobility_flags, MOBILITY_USE)))
        {
            owner.balloon_alert(user, I18n.T("can't do it right now!"));
            return FALSE;
        }

        if (!Dm.truthy(await cuffed.IsReachableBy(user)))
        {
            owner.balloon_alert(user, I18n.T("can't reach []!", cuffed));
            return FALSE;
        }

        if (user == owner)
        {
            owner.visible_message(
                span_notice(I18n.T("[] tries to remove [] binding [] to []", user, cuffs, cuffed, owner.p_themselves())),
                span_notice(I18n.T("You try to remove [] binding [] to yourself...", cuffs, cuffed))
            );
        }
        else
        {
            owner.visible_message(
                span_notice(I18n.T("[] tries to remove [] binding [] to []...", user, cuffs, cuffed, owner)),
                span_warning(I18n.T("[] tries to remove [] binding [] to you...", user, cuffs, cuffed))
            );
        }

        owner.balloon_alert(user, I18n.T("removing cuffs..."));
        playsound(owner, cuffs.cuffsound, 30, TRUE, -2);
        if (!Dm.truthy(await do_after(user, cuffs.get_handcuff_time(user) * 1.5f * (owner == user ? 1 : 2), owner, interaction_key: interaction_key)) || QDELETED(this))
        {
            owner.balloon_alert(user, I18n.T("interrupted!"));
            return FALSE;
        }

        if (user == owner)
        {
            owner.visible_message(
                span_notice(I18n.T("[] removes [] binding [] to [].", user, cuffs, cuffed, owner.p_themselves())),
                span_notice(I18n.T("You remove [] binding [] to yourself.", cuffs, cuffed))
            );
        }
        else
        {
            owner.visible_message(
                span_notice(I18n.T("[] removes [] binding [] to [].", user, cuffs, cuffed, owner)),
                span_warning(I18n.T("[] removes [] binding [] to you.", user, cuffs, cuffed))
            );
        }

        log_combat(user, owner, Dm.text("removed restraints binding [] to", cuffed));

        obj_item_restraints_handcuffs ref_cuffs = cuffs;
        mob_living ref_owner = owner;
        await ref_cuffs.forceMove(owner.drop_location() as atom); //This will cause the status effect to delete itself, which unsets the 'cuffs' var
        await user.put_in_hands(ref_cuffs);
        ref_owner.balloon_alert(user, I18n.T("cuffs removed from item"));

        return TRUE;
    }

    ///Whenever the appearance of one of either cuffed or cuffs is updated, update the alert appearance
    // tg: code/datums/status_effects/cuffed_item.dm:322
    [SignalHandler]
    public virtual void on_item_update_appearance(datum source = null)
    {
        linked_alert.update_appearance(UPDATE_OVERLAYS);
    }
}

///The status alert linked to the cuffed_item status effect
// tg: code/datums/status_effects/cuffed_item.dm:327
public partial class atom_movable_screen_alert_status_effect_cuffed_item : atom_movable_screen_alert_status_effect
{
    // tg: code/datums/status_effects/cuffed_item.dm:334
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);
        if (attached_effect == null)
            return dot;
        datum_status_effect_cuffed_item effect = attached_effect as datum_status_effect_cuffed_item;
        Dm.append(ref dot, add_atom_icon(effect.cuffed));
        mutable_appearance cuffs_appearance = add_atom_icon(effect.cuffs) as mutable_appearance;
        cuffs_appearance.transform = Dm.mul(cuffs_appearance.transform, 0.8f);
        Dm.append(ref dot, cuffs_appearance);
        return dot;
    }

    // tg: code/datums/status_effects/cuffed_item.dm:344
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        object dot = await base.Click(location, control, @params);
        if (Dm.truthy(dot))
        {
            datum_status_effect_cuffed_item effect = attached_effect as datum_status_effect_cuffed_item;
            if (effect != null)
                await effect.try_remove_cuffs(owner as mob_living);
        }
        return dot;
    }
}

// Chains two movable to be adjacent to each other. YMMV using this
// tg: code/datums/status_effects/cuffed_item.dm:351
public partial class datum_component_chained_together : datum_component
{
    // tg: code/datums/status_effects/cuffed_item.dm:360
    [DmParams("source", "chained_to")]
    public override async DmTask<object> on_source_add(object source = null, params object[] __extra)
    {
        object chained_to = Dm.arg(__extra, 0);
        // more sources are only allowed if they're chaining to the same thing
        // having something linked to two different things is not supported now, and will break horribly
        return Dm.eq(chained_to_weakref?.resolve(), chained_to) ? await base.on_source_add(source, __extra) : COMPONENT_REDUNDANT;
    }

    // tg: code/datums/status_effects/cuffed_item.dm:365
    [DmParams("chained_to")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        atom_movable chained_to = Dm.arg(__extra, 0) as atom_movable;
        if (!ismovable(parent) || !ismovable(chained_to))
            return COMPONENT_INCOMPATIBLE;

        chained_to_weakref = WEAKREF(chained_to) as datum_weakref;
        atom_movable movable_parent = parent as atom_movable;
        link_effect = await movable_parent.AddComponent(typeof(datum_component_leash), Dm.named("owner", chained_to), Dm.named("distance", 1)) as datum_component_leash;
        tug_effect = await movable_parent.AddComponent(typeof(datum_component_tug_towards), Dm.named("tugging_to", chained_to), Dm.named("strength", 0.66f)) as datum_component_tug_towards;
        beam_effect = movable_parent.Beam(chained_to, "chain", animate: FALSE) as datum_beam;
        RegisterSignal(link_effect, COMSIG_QDELETING, nameof(delete_self));
        RegisterSignal(tug_effect, COMSIG_QDELETING, nameof(delete_self));
        RegisterSignal(beam_effect, COMSIG_QDELETING, nameof(recreate_beam));
        return null;
    }

    // tg: code/datums/status_effects/cuffed_item.dm:378
    public override object Destroy(float? force = null)
    {
        if (beam_effect != null)
            UnregisterSignal(beam_effect, COMSIG_QDELETING);
        if (link_effect != null)
            UnregisterSignal(link_effect, COMSIG_QDELETING);
        if (tug_effect != null)
            UnregisterSignal(tug_effect, COMSIG_QDELETING);
        if (!QDELETED(link_effect))
            qdel(link_effect);
        if (!QDELETED(tug_effect))
            qdel(tug_effect);
        if (!QDELETED(beam_effect))
            qdel(beam_effect);

        beam_effect = null;
        link_effect = null;
        tug_effect = null;
        return base.Destroy(force);
    }

    // tg: code/datums/status_effects/cuffed_item.dm:397
    [SignalHandler]
    public virtual void recreate_beam(params object[] __extra)
    {
        if (beam_effect != null)
        {
            UnregisterSignal(beam_effect, COMSIG_QDELETING);
            beam_effect = null;
        }

        atom_movable movable_parent = parent as atom_movable;
        if (!isturf(movable_parent.loc))
        {
            RegisterSignal(movable_parent, COMSIG_MOVABLE_MOVED, nameof(check_for_recreate_beam), @override: TRUE);
            return;
        }

        beam_effect = movable_parent.Beam(chained_to_weakref.resolve() as atom, "chain", animate: FALSE) as datum_beam;
        RegisterSignal(beam_effect, COMSIG_QDELETING, nameof(recreate_beam));
    }

    // tg: code/datums/status_effects/cuffed_item.dm:412
    [SignalHandler]
    public virtual void check_for_recreate_beam(atom_movable source = null, atom_movable moved_atom = null, params object[] __extra)
    {
        atom_movable movable_parent = parent as atom_movable;
        if (!isturf(movable_parent.loc))
            return;
        recreate_beam();
        UnregisterSignal(movable_parent, COMSIG_MOVABLE_MOVED);
    }

    // tg: code/datums/status_effects/cuffed_item.dm:421
    [SignalHandler]
    public virtual void delete_self(datum source = null)
    {
        qdel(this);
    }
}

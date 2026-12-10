// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/staff.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/staff.dm:1
public partial class obj_item_gun_magic_staff : obj_item_gun_magic
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:14
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_walking_aid)));
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:18
    public virtual object is_wizard_or_friend(mob user) =>
        HAS_MIND_TRAIT(user, TRAIT_MAGICALLY_GIFTED) || Dm.truthy(allow_intruder_use) ? TRUE : FALSE;

    // tg: code/modules/projectiles/guns/magic/staff.dm:23
    public override DmTask<object> can_trigger_gun(mob_living user = null, object akimbo_usage = null) =>
        Dm.truthy(akimbo_usage) && !Dm.truthy(is_wizard_or_friend(user))
            ? DmTask<object>.FromResult(FALSE) : base.can_trigger_gun(user, akimbo_usage);

    // tg: code/modules/projectiles/guns/magic/staff.dm:28
    public override async DmTask<object> check_botched(mob_living user = null, atom target = null)
    {
        if (!Dm.truthy(is_wizard_or_friend(user)))
            return Dm.truthy(await on_intruder_use(user, target)) ? FALSE : TRUE;
        return await base.check_botched(user, target);
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:35
    public virtual DmTask<object> on_intruder_use(mob_living user, atom target) => DmTask<object>.FromResult(TRUE);
}

// tg: code/modules/projectiles/guns/magic/staff.dm:39
public partial class obj_item_gun_magic_staff_change : obj_item_gun_magic_staff
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:55
    public override async DmTask<object> pickup(mob user = null)
    {
        var result = await base.pickup(user);
        if (!Dm.truthy(is_wizard_or_friend(user)))
        {
            to_chat(user, span_hypnophrase(I18n.T("<span style='font-size: 24px'>You don't feel strong enough to properly wield this staff!</span>")));
            balloon_alert(user, I18n.T("you feel weak holding this staff"));
        }
        return result;
    }

    /// Transforms the user
    // tg: code/modules/projectiles/guns/magic/staff.dm:62
    public virtual async DmTask<object> transform_self(mob_living user = null)
    {
        await user.dropItemToGround(this, TRUE);
        var wabbajack_into = Dm.truthy(preset_wabbajack_type) ? preset_wabbajack_type : pick(WABBAJACK_MONKEY, WABBAJACK_HUMAN, WABBAJACK_ANIMAL);
        var new_body = await user.wabbajack(wabbajack_into, preset_wabbajack_changeflag == null ? null : Dm.num(preset_wabbajack_changeflag)) as mob_living;
        if (new_body == null)
            return null;
        balloon_alert(new_body, I18n.T("wabbajack, wabbajack!"));
        return new_body;
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:71
    public override async DmTask<object> on_intruder_use(mob_living user, atom target)
    {
        await transform_self(user);
        return FALSE;
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:74
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        playsound(loc as atom, fire_sound, 50, TRUE, -1);
        var transformed = await transform_self(user) as mob_living;
        await transformed.death();
        transformed.set_suicide(TRUE);
        return MANUAL_SUICIDE;
    }
}

// tg: code/modules/projectiles/guns/magic/staff.dm:127
public partial class obj_item_gun_magic_staff_healing : obj_item_gun_magic_staff
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:138
    public override async DmTask<object> pickup(mob user = null)
    {
        var result = await base.pickup(user);
        if (!Dm.truthy(is_wizard_or_friend(user)))
        {
            to_chat(user, span_hypnophrase(I18n.T("<span style='font-size: 24px'>The staff feels weaker as you touch it</span>")));
            user.balloon_alert(user, I18n.T("the staff feels weaker as you touch it"));
        }
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:144
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        var result = await base.examine(user, __extra);
        if (!Dm.truthy(is_wizard_or_friend(user)))
            Dm.append(ref result, span_notice(I18n.T("On the handle you notice a beautiful engraving in High Spaceman, \"Thou shalt not crosseth thy beams.\"")));
        return result;
    }
    // tg: code/modules/projectiles/guns/magic/staff.dm:149
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        healing_beam = Dm.@new<obj_item_gun_medbeam>(this);
        healing_beam.mounted = TRUE;
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:154
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref healing_beam);
        return base.Destroy(force);
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:161
    public override async DmTask<object> on_intruder_use(mob_living user, atom target)
    {
        if (target != user)
            await healing_beam.process_fire(target, user);
        return FALSE;
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:167
    public override DmTask<object> dropped(mob user = null, float? silent = null, params object[] __extra)
    {
        healing_beam.LoseTarget();
        return base.dropped(user, silent, __extra);
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:171
    public override DmTask<object> handle_suicide(mob_living_carbon_human user = null, mob_living_carbon_human target = null,
        object @params = null, object bypass_timer = null) => DmTask<object>.FromResult(null);

    // tg: code/modules/projectiles/guns/magic/staff.dm:174
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        playsound(loc as atom, fire_sound, 50, TRUE, -1);
        if (Dm.truthy(Dm.bitand(user.mob_biotypes, MOB_UNDEAD)))
        {
            await user.dust(drop_items: TRUE);
            return MANUAL_SUICIDE;
        }
        user.visible_message(span_suicide(I18n.T("...but nothing happens.")));
        return SHAME;
    }
}

// tg: code/modules/projectiles/guns/magic/staff.dm:183
public partial class obj_item_gun_magic_staff_chaos : obj_item_gun_magic_staff
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:228
    public override DmTask<object> process_fire(atom target = null, mob_living user = null, float? message = null,
        object @params = null, string zone_override = null, float? bonus_spread = null)
    {
        chambered.projectile_type = pick(allowed_projectile_types) as Type;
        return base.process_fire(target, user, message, @params, zone_override, bonus_spread);
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:232
    public override async DmTask<object> on_intruder_use(mob_living user, atom target)
    {
        if (!Dm.truthy(user.can_cast_magic()))
        {
            balloon_alert(user, I18n.T("the staff refuses to fire!"));
            return FALSE;
        }
        if (prob(95))
            return TRUE;
        balloon_alert(user, I18n.T("chaos!"));
        await user.dropItemToGround(this, TRUE);
        await process_fire(user, user, FALSE);
        return FALSE;
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:244
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        charges++; // We already subtracted one
        for (int i = 1; i <= 5; i++)
        {
            if (charges == 0 || user.stat == DEAD || QDELETED(user))
                break;
            playsound(loc as atom, fire_sound, 50, TRUE, -1);
            await process_fire(user, user, FALSE);
            charges--;
            await sleep(0.25f * SECONDS);
        }

        return FIRELOSS;
    }
}

// tg: code/modules/projectiles/guns/magic/staff.dm:343
public partial class obj_item_gun_magic_staff_spellblade : obj_item_gun_magic_staff
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:362
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_butchering), Dm.named("speed", 15),
            Dm.named("effectiveness", 125), Dm.named("bonus_modifier", 0), Dm.named("butcher_sound", hitsound)));
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:371
    public override DmTask<object> hit_reaction(mob_living_carbon_human owner = null, atom_movable hitby = null,
        string attack_text = null, float? final_block_chance = null, float? damage = null, float? attack_type = null, string damage_type = null)
    {
        if (attack_type == PROJECTILE_ATTACK || attack_type == LEAP_ATTACK || attack_type == OVERWHELMING_ATTACK)
            final_block_chance = 0;
        return base.hit_reaction(owner, hitby, attack_text, final_block_chance, damage, attack_type, damage_type);
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:376
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        if (!iscarbon(user))
            return BRUTELOSS;
        var suicider = (mob_living_carbon)user;
        foreach (obj_item_bodypart limb in Dm.each<obj_item_bodypart>(suicider.get_bodyparts()))
        {
            await limb.dismember(BRUTE, silent: FALSE, wounding_type: WOUND_SLASH);
            await sleep(0.25f * SECONDS);
        }

        return BRUTELOSS;
    }
}

// tg: code/modules/projectiles/guns/magic/staff.dm:83
public partial class obj_item_gun_magic_staff_animate : obj_item_gun_magic_staff
{

    // tg: code/modules/projectiles/guns/magic/staff.dm:120
    public override async DmTask<object> animate_atom_living(mob_living owner = null)
    {
        await DmTask.CompletedTask;
        var living_staff = Dm.@new<mob_living_basic_mimic_copy_ranged>(drop_location(), this, owner);
        QDEL_NULL(ref living_staff.ai_controller);
        living_staff.ai_controller = Dm.@new<datum_ai_controller_basic_controller_mimic_copy_gun_animator>(living_staff);
        return living_staff;
    }

    // tg: code/modules/projectiles/guns/magic/staff.dm:91
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await user.Stun(20 * SECONDS, ignore_canstun: TRUE);
        var my_shit = await user.unequip_everything() as DmList;
        Dm.remove(ref my_shit, this);
        await user.put_in_active_hand(this); // Keep this one for now
        charges++; // We already subtracted one
        await user.Paralyze(2 * SECONDS, ignore_canstun: TRUE); // We have at most 6 charges so this is slightly longer than necessary
        while (Dm.truthy(length(my_shit)) && charges > 0)
        {
            if (QDELETED(user) || user.stat == DEAD)
                break;
            charges--;
            playsound(loc as atom, fire_sound, 50, TRUE, -1);
            var my_thing = (obj_item)pop(my_shit);
            await user.dropItemToGround(my_thing);
            var angry_thing = await my_thing.animate_atom_living() as mob_living;
            (angry_thing.ai_controller as datum_ai_controller)?.set_blackboard_key(BB_CURRENT_TARGET, user);
            (angry_thing.ai_controller as datum_ai_controller)?.set_blackboard_key(BB_TARGET_MINIMUM_STAT, HARD_CRIT);
            if (angry_thing.ai_controller is datum_ai_controller controller)
                await controller.ai_interact(user, TRUE);
            await user.apply_damage(35, BRUTE); // Mimics are not actually very strong so we pretend that it just bit us so we die faster, at least 3 charges & worn items should do it
            await sleep(0.25f * SECONDS);
        }

        if (QDELETED(user))
            return MANUAL_SUICIDE;
        if (!Dm.truthy(IS_UNCONSCIOUS_OR_CRIT(user)))
            return SHAME;
        if (user.stat != DEAD)
            await user.death(); // If you got put into crit by the mobs we'll finish you off
        return MANUAL_SUICIDE;
    }
}

// tg: code/modules/projectiles/guns/magic/staff.dm:297
public partial class obj_item_gun_magic_staff_door : obj_item_gun_magic_staff
{

    // tg: code/modules/projectiles/guns/magic/staff.dm:308
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        var door = Dm.@new<obj_machinery_door_airlock_material>(user.drop_location());
        await door.set_custom_materials(Dm.list(Dm.kv(await SSmaterials.get_material(typeof(datum_material_meat)), SHEET_MATERIAL_AMOUNT)));
        door.update_appearance(updates: UPDATE_ICON);
        door.name = Dm.str(user.real_name);
        _addtimer(Dm.@new<datum_callback>(door, nameof(obj_machinery_door.open)), 1.5f * SECONDS, file: "code/modules/projectiles/guns/magic/staff.dm", line: 313);
        await user.drop_everything();
        user.ghostize();
        qdel(user);
        return MANUAL_SUICIDE;
    }
}

// tg: code/modules/projectiles/guns/magic/staff.dm:389
public partial class obj_item_gun_magic_staff_locker : obj_item_gun_magic_staff
{

    // tg: code/modules/projectiles/guns/magic/staff.dm:400
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        var locker = Dm.@new<obj_structure_closet_decay>(user.drop_location());
        await locker.insert(user);
        locker.welded = TRUE;
        locker.update_appearance(UPDATE_ICON_STATE);
        return BRUTELOSS;
    }
}

// tg: code/modules/projectiles/guns/magic/staff.dm:479
public partial class obj_item_gun_magic_staff_shrink : obj_item_gun_magic_staff
{

    // tg: code/modules/projectiles/guns/magic/staff.dm:492
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        playsound(user, fire_sound, 50, TRUE);
        await user.unequip_everything();
        user.visible_message(span_suicide(I18n.T("[] shrinks into nothing!", user)), span_suicide(I18n.T("You shrink into nothing!")));
        await user.Stun(20 * SECONDS, ignore_canstun: TRUE);
        user.set_suicide(TRUE);
        user.ghostize();
        animate(user, Dm.named("transform", new matrix().Scale(0)), Dm.named("time", 1 * SECONDS));
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), user), 1 * SECONDS, file: "code/modules/projectiles/guns/magic/staff.dm", line: 500); // QDEL_IN(user, 1 SECONDS)
        return MANUAL_SUICIDE;
    }
}

// tg: code/modules/projectiles/guns/magic/staff.dm:427
public partial class obj_item_gun_magic_staff_babel : obj_item_gun_magic_staff
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:436
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        await process_fire(user, user, FALSE);
        await user.say(I18n.T("I wish I was dead."), forced: "failed babel staff suicide");
        return SHAME;
    }
}

/// Makes people slip really hard
// tg: code/modules/projectiles/guns/magic/staff.dm:321
public partial class obj_item_gun_magic_staff_honk : obj_item_gun_magic_staff
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:332
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        Dm.@new<obj_effect_decal_cleanable_food_pie_smudge>(user.drop_location());
        await user.AddComponent(typeof(datum_component_face_decal_splat),
            Dm.named("icon_state", "creampie"),
            Dm.named("layers", Dm.list(Dm.kv(EXTERNAL_FRONT, BODY_FRONT_LAYER))));
        return SHAME;
    }
}

/// Makes targets "fly" by throwing them away
// tg: code/modules/projectiles/guns/magic/staff.dm:409
public partial class obj_item_gun_magic_staff_flying : obj_item_gun_magic_staff
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:419
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        var throw_target = get_edge_target_turf(user, pick(GLOB.alldirs)) as atom;
        await user.throw_at(throw_target, 200, 4);
        return BRUTELOSS;
    }
}

/// Deals damage to the target and recharges their spells if they have any
// tg: code/modules/projectiles/guns/magic/staff.dm:443
public partial class obj_item_gun_magic_staff_necropotence : obj_item_gun_magic_staff
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:453
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        await user.unequip_everything();
        var stone = Dm.@new<obj_item_soulstone_anybody>(user.drop_location());
        await stone.capture_soul(user, user: null, forced: TRUE);
        await user.death();
        return MANUAL_SUICIDE;
    }
}

/// Asks a ghost to start playing as the poor victim
// tg: code/modules/projectiles/guns/magic/staff.dm:462
public partial class obj_item_gun_magic_staff_wipe : obj_item_gun_magic_staff
{
    // tg: code/modules/projectiles/guns/magic/staff.dm:472
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        await process_fire(user, user, FALSE);
        return MANUAL_SUICIDE_NONLETHAL; // Someone else is you now
    }
}

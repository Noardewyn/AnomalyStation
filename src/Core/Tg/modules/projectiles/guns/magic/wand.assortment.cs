// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wand.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wand.dm:70
public partial class obj_item_gun_magic_wand_death : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:80
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        charges--;
        if (Dm.truthy(user.can_block_magic()))
        {
            user.visible_message(span_warning(I18n.T("[] has no effect on []!", this, user)));
            return;
        }
        if (Dm.truthy(Dm.bitand(user.mob_biotypes, MOB_UNDEAD)))
        {
            await user.revive(ADMIN_HEAL_ALL, force_grab_ghost: TRUE);
            if (!Dm.truthy(suicide))
                to_chat(user, span_notice(I18n.T("You feel great!")));
            return;
        }
        to_chat(user, span_warning(I18n.T("You irradiate yourself with pure negative energy! []", pick(I18n.T("Do not pass go. Do not collect 200 zorkmids."), I18n.T("You feel more confident in your spell casting skills."), I18n.T("You die..."), I18n.T("Do you want your possessions identified?")))));
        await user.death(FALSE);
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:96
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        if (user.stat == DEAD)
            return MANUAL_SUICIDE;
        user.visible_message(span_suicide(I18n.T("...but if anything [] look[] healthier than before.", user.p_they(), user.p_s())));
        return SHAME;
    }
}

// tg: code/modules/projectiles/guns/magic/wand.dm:112
public partial class obj_item_gun_magic_wand_resurrection : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:122
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        charges--;
        if (Dm.truthy(user.can_block_magic()))
        {
            user.visible_message(span_warning(I18n.T("[] has no effect on []!", this, user)));
            return;
        }
        if (Dm.truthy(Dm.bitand(user.mob_biotypes, MOB_UNDEAD)))
        {
            to_chat(user, span_warning(I18n.T("You irradiate yourself with pure positive energy! []", pick(I18n.T("Do not pass go. Do not collect 200 zorkmids."), I18n.T("You feel more confident in your spell casting skills."), I18n.T("You die..."), I18n.T("Do you want your possessions identified?")))));
            user.investigate_log("has been killed by a bolt of resurrection.", INVESTIGATE_DEATHS);
            await user.death(FALSE);
            return;
        }
        await user.revive(ADMIN_HEAL_ALL, force_grab_ghost: TRUE);
        if (!Dm.truthy(suicide))
            to_chat(user, span_notice(I18n.T("You feel great!")));
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:140
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        if (user.stat == DEAD)
            return MANUAL_SUICIDE;
        user.visible_message(span_suicide(I18n.T("...but if anything [] look[] healthier than before.", user.p_they(), user.p_s())));
        return SHAME;
    }
}

// tg: code/modules/projectiles/guns/magic/wand.dm:155
public partial class obj_item_gun_magic_wand_polymorph : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:165
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        await user.wabbajack();
        charges--;
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:170
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        Type[] corpse_types = { typeof(obj_effect_decal_cleanable_insectguts), typeof(obj_item_food_deadmouse), typeof(obj_item_trash_bee) }; // var/static/list, never changed
        playsound(loc as atom, fire_sound, 50, TRUE, -1);
        var corpse_path = (Type)pick(corpse_types);
        var corpse = Dm.@new(corpse_path, user.drop_location()) as atom;
        corpse.name = Dm.str(user.real_name);
        await user.unequip_everything();
        user.ghostize();
        qdel(user);
        return MANUAL_SUICIDE;
    }
}

// tg: code/modules/projectiles/guns/magic/wand.dm:186
public partial class obj_item_gun_magic_wand_teleport : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:197
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        if (Dm.truthy(await do_teleport(user, user, 10, channel: TELEPORT_CHANNEL_MAGIC)))
        {
            await do_smoke(3, this, user.loc);
            charges--;
        }
        await base.zap_self(user, suicide);
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:203
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        playsound(loc as atom, fire_sound, 50, TRUE, -1);
        await do_smoke(3, this, user.loc);
        if (!iscarbon(user))
            return SHAME;

        var suicider = (mob_living_carbon)user;
        var teleport_part = suicider.get_organ_slot(ORGAN_SLOT_BRAIN) as obj_item;
        if (teleport_part == null)
            teleport_part = suicider.get_bodypart(BODY_ZONE_HEAD) as obj_item;
        if (teleport_part == null)
            return SHAME;

        var destination = user.drop_location() as atom; // Grab this first in case moving the brain out dusts you or something

        if (isorgan(teleport_part))
        {
            var brain = (obj_item_organ)teleport_part;
            await brain.Remove(suicider, special: FALSE);
        }
        else
        {
            var head = (obj_item_bodypart)teleport_part;
            await head.dismember(BRUTE);
        }

        await teleport_part.forceMove(destination);
        await do_teleport(teleport_part, destination, 10, channel: TELEPORT_CHANNEL_MAGIC);
        if (user.stat != DEAD)
            return SHAME;
        return MANUAL_SUICIDE;
    }
}

// tg: code/modules/projectiles/guns/magic/wand.dm:267
public partial class obj_item_gun_magic_wand_door : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:278
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        to_chat(user, span_notice(I18n.T("You feel vaguely more open with your feelings.")));
        charges--;
        await base.zap_self(user, suicide);
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:283
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        if (!iscarbon(user))
        {
            await base.do_suicide(user);
            object[] shared_feelings = { I18n.T("I can't take it any more!!"), I18n.T("I can't do this any more!!"), I18n.T("I don't want to live in this world!!"), I18n.T("I wish I was dead!!"), I18n.T("Nothing matters to me any more!!"), I18n.T("Someone please kill me!!"), I18n.T("The pain is unbearable!!") }; // var/static/list, never changed
            await user.say((string)pick(shared_feelings), forced: "failed wand suicide");
            return SHAME;
        }
        playsound(loc as atom, fire_sound, 50, TRUE, -1);
        var suicider = (mob_living_carbon)user;
        var chest = suicider.get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart; // I think it's impossible not to have a chest so we'll just assume they have one
        user.visible_message(span_suicide(I18n.T("[]'s chest swings open like a door!", user)));
        await chest.dismember(BRUTE, silent: FALSE, wounding_type: WOUND_SLASH);
        return BRUTELOSS;
    }
}

// tg: code/modules/projectiles/guns/magic/wand.dm:305
public partial class obj_item_gun_magic_wand_fireball : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:315
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        await base.zap_self(user, suicide);
        await explosion(user, devastation_range: -1, light_impact_range: 2, flame_range: 2, flash_range: 3, adminlog: FALSE, explosion_cause: this);
        charges--;
    }
}

// tg: code/modules/projectiles/guns/magic/wand.dm:382
public partial class obj_item_gun_magic_wand_shrink : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:393
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        to_chat(user, span_notice(I18n.T("The world grows large...")));
        charges--;
        await user.AddComponent(typeof(datum_component_shrink), -1);
        await base.zap_self(user, suicide);
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:399
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        playsound(user, fire_sound, 50, TRUE);
        await user.unequip_everything();
        user.visible_message(span_suicide(I18n.T("[] shrinks into nothing!", user)), span_suicide(I18n.T("You shrink into nothing!")));
        await user.Stun(20 * SECONDS, ignore_canstun: TRUE);
        user.set_suicide(TRUE);
        user.ghostize();
        animate(user, Dm.named("transform", new matrix().Scale(0)), Dm.named("time", 1 * SECONDS));
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), user), 1 * SECONDS, file: "code/modules/projectiles/guns/magic/wand.dm", line: 406); // QDEL_IN(user, 1 SECONDS)
        return MANUAL_SUICIDE;
    }
}

// tg: code/modules/projectiles/guns/magic/wand.dm:322
public partial class obj_item_gun_magic_wand_nothing : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:356
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        return SHAME;
    }

    // Animating a nothing wand makes it into an animating wand (and also animates it)
    // tg: code/modules/projectiles/guns/magic/wand.dm:361
    public override async DmTask<object> animate_atom_living(mob_living owner = null)
    {
        var animated_wand = Dm.@new<obj_item_gun_magic_wand_animate>(loc);
        animated_wand.charges = charges;
        animated_wand.name = name + "?";

        qdel(this);
        return await animated_wand.animate_atom_living(owner);
    }
}

/// Wand of go somewhere else which is safe-ish
// tg: code/modules/projectiles/guns/magic/wand.dm:232
public partial class obj_item_gun_magic_wand_safety : obj_item_gun_magic_wand
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:243
    public override async DmTask zap_self(mob_living user = null, float? suicide = null)
    {
        var origin = get_turf(user);
        var destination = find_safe_turf(extended_safety_checks: TRUE) as turf;

        if (!Dm.truthy(await do_teleport(user, destination, channel: TELEPORT_CHANNEL_MAGIC)))
        {
            await base.zap_self(user, suicide);
            return;
        }

        foreach (turf smoke_turf in Dm.each<turf>(Dm.list(origin, destination)))
            await do_smoke(0, this, smoke_turf);
        await base.zap_self(user, suicide);
    }

    // tg: code/modules/projectiles/guns/magic/wand.dm:254
    public override async DmTask<object> do_suicide(mob_living user = null)
    {
        await base.do_suicide(user);
        return SHAME; // It's a safety wand sorry
    }
}

/// Also wand of doing fuck all
// tg: code/modules/projectiles/guns/magic/wand.dm:370
public partial class obj_item_gun_magic_wand_nothing_fake_resurrection : obj_item_gun_magic_wand_nothing
{
    // tg: code/modules/projectiles/guns/magic/wand.dm:378
    public override async DmTask<object> animate_atom_living(mob_living owner = null)
    {
        return Dm.@new<mob_living_basic_mimic_copy_ranged>(drop_location(), this, owner);
    }
}

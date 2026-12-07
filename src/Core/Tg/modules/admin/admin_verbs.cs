// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/admin_verbs.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: add_admin_verbs, remove_admin_verbs, OSay, the bomb verbs and Create Mob Worm. The file's other ADMIN_VERBs come in the campaign's
// slices (docs/ai/specs/admin.md). control_freak is BYOND's skin and macro lock (rules 13).

public partial class client
{
    // tg: code/modules/admin/admin_verbs.dm:4
    public virtual void add_admin_verbs()
    {
        // control_freak = CONTROL_FREAK_SKIN | CONTROL_FREAK_MACROS: BYOND's skin (rules 13)
        SSadmin_verbs?.assosciate_admin(this);
    }

    // tg: code/modules/admin/admin_verbs.dm:8
    public virtual void remove_admin_verbs()
    {
        // control_freak = initial(control_freak): BYOND's skin (rules 13)
        SSadmin_verbs?.deassosciate_admin(this);
    }
}

// tg: code/modules/admin/admin_verbs.dm:540  ADMIN_VERB(deadmin, R_NONE, "DeAdmin", "Shed your admin powers.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_deadmin : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        user.holder.deactivate();
        to_chat(user, span_interface("You are now a normal player."));
        log_admin(Dm.text("[] deadminned themselves.", key_name(user)));
        message_admins(Dm.text("[] deadminned themselves.", key_name_admin(user)));
        // BLACKBOX_LOG_ADMIN_VERB("Deadmin"): the blackbox (not translated)
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/admin_verbs.dm:121  ADMIN_VERB(check_antagonists, R_ADMIN, "Check Antagonists", ...)
public partial class datum_admin_verb_check_antagonists : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.holder.check_antagonists();
        log_admin(Dm.text("[] checked antagonists.", key_name(user)));
        if (!isobserver(user.mob) && Dm.truthy(SSticker.HasRoundStarted()))
            message_admins(Dm.text("[] checked antagonists.", key_name_admin(user)));
        // BLACKBOX_LOG_ADMIN_VERB("Check Antagonists"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/admin_verbs.dm:499  ADMIN_VERB_AND_CONTEXT_MENU(object_say, R_FUN, "OSay", ..., /obj)
public partial class datum_admin_verb_object_say : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_object_say), "/datum/admin_verb/object_say/proc/__avd_do_verb", "speaker", VERB_ARG_TYPE_OBJ, typeof(obj), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var speaker = structured_args["speaker"] as obj;
        object message = await tgui_input_text(user, "What do you want the message to be?", "Make Sound", encode: FALSE);
        if (!Dm.truthy(message))
            return;
        await speaker.say(message, sanitize: FALSE);
        log_admin(Dm.text("[] made [] at [] say \"[]\"", key_name(user), speaker, AREACOORD(speaker), message));
        message_admins(span_adminnotice(Dm.text("[] made [] at []. say \"[]\"", key_name_admin(user), speaker, AREACOORD(speaker), message)));
        // BLACKBOX_LOG_ADMIN_VERB("Object Say"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/admin_verbs.dm:247  ADMIN_VERB(drop_bomb, R_FUN, "Drop Bomb", ...)
// DEVIATION(DV217): the custom bomb's BYOND input() prompts are tgui's number prompt.
public partial class datum_admin_verb_drop_bomb : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList choices = Dm.list("Small Bomb (1, 2, 3, 3)", "Medium Bomb (2, 3, 4, 4)", "Big Bomb (3, 5, 7, 5)", "Maxcap", "Custom Bomb");
        object choice = await tgui_input_list(user, "What size explosion would you like to produce? NOTE: You can do all this rapidly and in an IC manner (using cruise missiles!) with the Config/Launch Supplypod verb. WARNING: These ignore the maxcap", "Drop Bomb", choices);
        if (choice == null)
            return;
        atom epicenter = user.mob.loc as atom;

        switch (choice as string)
        {
            case "Small Bomb (1, 2, 3, 3)":
                await explosion(epicenter, devastation_range: 1, heavy_impact_range: 2, light_impact_range: 3, flash_range: 3, adminlog: TRUE, ignorecap: TRUE, explosion_cause: user.mob);
                break;
            case "Medium Bomb (2, 3, 4, 4)":
                await explosion(epicenter, devastation_range: 2, heavy_impact_range: 3, light_impact_range: 4, flash_range: 4, adminlog: TRUE, ignorecap: TRUE, explosion_cause: user.mob);
                break;
            case "Big Bomb (3, 5, 7, 5)":
                await explosion(epicenter, devastation_range: 3, heavy_impact_range: 5, light_impact_range: 7, flash_range: 5, adminlog: TRUE, ignorecap: TRUE, explosion_cause: user.mob);
                break;
            case "Maxcap":
                await explosion(epicenter, devastation_range: GLOB.MAX_EX_DEVESTATION_RANGE, heavy_impact_range: GLOB.MAX_EX_HEAVY_RANGE, light_impact_range: GLOB.MAX_EX_LIGHT_RANGE, flash_range: GLOB.MAX_EX_FLASH_RANGE, adminlog: TRUE, ignorecap: TRUE, explosion_cause: user.mob);
                break;
            case "Custom Bomb":
                object range_devastation = await admin_input_number(user, "Devastation range (in tiles):", "Input");
                if (range_devastation == null)
                    return;
                object range_heavy = await admin_input_number(user, "Heavy impact range (in tiles):", "Input");
                if (range_heavy == null)
                    return;
                object range_light = await admin_input_number(user, "Light impact range (in tiles):", "Input");
                if (range_light == null)
                    return;
                object range_flash = await admin_input_number(user, "Flash range (in tiles):", "Input");
                if (range_flash == null)
                    return;
                if (Dm.num(range_devastation) > GLOB.MAX_EX_DEVESTATION_RANGE || Dm.num(range_heavy) > GLOB.MAX_EX_HEAVY_RANGE || Dm.num(range_light) > GLOB.MAX_EX_LIGHT_RANGE || Dm.num(range_flash) > GLOB.MAX_EX_FLASH_RANGE)
                {
                    if (!Dm.eq(await tgui_alert(user, "Bomb is bigger than the maxcap. Continue?", null, Dm.list("Yes", "No")), "Yes"))
                        return;
                }
                epicenter = get_turf(user.mob); //We need to reupdate as they may have moved again
                await explosion(epicenter, devastation_range: Dm.num(range_devastation), heavy_impact_range: Dm.num(range_heavy), light_impact_range: Dm.num(range_light), flash_range: Dm.num(range_flash), adminlog: TRUE, ignorecap: TRUE, explosion_cause: user.mob);
                break;
        }
        message_admins(Dm.text("[] creating an admin explosion at [].", ADMIN_LOOKUPFLW(user.mob), epicenter.loc));
        log_admin(Dm.text("[] created an admin explosion at [].", key_name(user), epicenter.loc));
        // BLACKBOX_LOG_ADMIN_VERB("Drop Bomb"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/admin_verbs.dm:285  ADMIN_VERB(drop_bomb_dynex, R_FUN, "Drop DynEx Bomb", ...)
public partial class datum_admin_verb_drop_bomb_dynex : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object ex_power = await admin_input_number(user, "Explosive Power:");
        atom epicenter = get_turf(user.mob);
        if (!Dm.truthy(ex_power) || epicenter == null)
            return;
        await dyn_explosion(epicenter, ex_power);
        message_admins(Dm.text("[] creating an admin explosion at [].", ADMIN_LOOKUPFLW(user.mob), epicenter.loc));
        log_admin(Dm.text("[] created an admin explosion at [].", key_name(user), epicenter.loc));
        // BLACKBOX_LOG_ADMIN_VERB("Drop Dynamic Bomb"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/admin_verbs.dm:295  ADMIN_VERB(get_dynex_range, R_FUN, "Get DynEx Range", ...)
public partial class datum_admin_verb_get_dynex_range : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object ex_power = await admin_input_number(user, "Explosive Power:");
        if (ex_power == null)
            return;
        float range = round(Dm.pow(2 * Dm.num(ex_power), GLOB.DYN_EX_SCALE));
        to_chat(user, Dm.text("Estimated Explosive Range: (Devastation: [], Heavy: [], Light: [])", round(range * 0.25f), round(range * 0.5f), round(range)), confidential: TRUE);
    }
}

// tg: code/modules/admin/admin_verbs.dm:302  ADMIN_VERB(get_dynex_power, R_FUN, "Get DynEx Power", ...)
public partial class datum_admin_verb_get_dynex_power : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object ex_range = await admin_input_number(user, "Light Explosion Range:");
        if (ex_range == null)
            return;
        float power = Dm.pow(0.5f * Dm.num(ex_range), 1 / GLOB.DYN_EX_SCALE);
        to_chat(user, Dm.text("Estimated Explosive Power: []", power), confidential: TRUE);
    }
}

// tg: code/modules/admin/admin_verbs.dm:309  ADMIN_VERB(set_dynex_scale, R_FUN, "Set DynEx Scale", ...)
public partial class datum_admin_verb_set_dynex_scale : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object ex_scale = await admin_input_number(user, "New DynEx Scale:");
        if (!Dm.truthy(ex_scale))
            return;
        GLOB.DYN_EX_SCALE = Dm.num(ex_scale);
        log_admin(Dm.text("[] has modified Dynamic Explosion Scale: []", key_name(user), ex_scale));
        message_admins(Dm.text("[] has  modified Dynamic Explosion Scale: []", key_name_admin(user), ex_scale));
    }
}

// tg: code/modules/admin/admin_verbs.dm:700  ADMIN_VERB(create_mob_worm, R_FUN, "Create Mob Worm", ...)
public partial class datum_admin_verb_create_mob_worm : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (!isliving(user.holder.marked_datum))
        {
            to_chat(user, span_warning("Error: Please mark a mob to attach mobs to."));
            return;
        }
        mob_living head = user.holder.marked_datum as mob_living;

        object attempted_target_path = await tgui_input_text(
            user,
            "Enter typepath of a mob you'd like to make your chain from.",
            "Typepath",
            Dm.text("[]", typeof(mob_living_basic_pet_dog_corgi_ian)));

        if (attempted_target_path == null)
            return; //The user pressed "Cancel"

        object desired_mob = text2path(attempted_target_path as string);
        if (!ispath(desired_mob))
            desired_mob = await pick_closest_path(attempted_target_path, make_types_fancy(subtypesof(typeof(mob_living))) as DmList);
        if (desired_mob == null || !ispath(desired_mob) || QDELETED(head))
            return; //The user pressed "Cancel"

        object amount = await tgui_input_number(user, "How long should our tail be?", "Worm Configurator", @default: 3, min_value: 1);
        if (amount == null || Dm.num(amount) < 1 || QDELETED(head))
            return;
        await head.AddComponent(typeof(datum_component_mob_chain));
        mob_living previous = head;
        for (float i = 1; i <= Dm.num(amount); i++)
        {
            mob_living segment = await Dm.new_async((Type)desired_mob, head.drop_location()) as mob_living;
            if (QDELETED(segment)) // ffs mobs which replace themselves with other mobs
            {
                i--;
                continue;
            }
            ADD_TRAIT(segment, TRAIT_PERMANENTLY_MORTAL, INNATE_TRAIT);
            QDEL_NULL(ref segment.ai_controller);
            await segment.AddComponent(typeof(datum_component_mob_chain), Dm.named("front", previous));
            previous = segment;
        }
    }
}

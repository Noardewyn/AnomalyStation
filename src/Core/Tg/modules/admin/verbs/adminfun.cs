// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/adminfun.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// BYOND's input(...) as num|null prompts are tgui's number prompt (DV217), with wide bounds so that it accepts what input() accepts.
// BLACKBOX_LOG_ADMIN_VERB at the end of each verb below: the blackbox (not translated).

public static partial class GlobalProcs
{
    /// "Turns" people into objects. Really, we just add them to the contents of the item.
    // tg: code/modules/admin/verbs/adminfun.dm:276
    public static async DmTask objectify(atom_movable target = null, object path_or_instance = null)
    {
        atom tomb;
        if (ispath(path_or_instance))
            tomb = await Dm.new_async((Type)path_or_instance, get_turf(target)) as atom;
        else
            tomb = path_or_instance as atom;
        await target.forceMove(tomb);
        await target.AddComponent(typeof(datum_component_itembound), tomb);
    }
}

public static partial class GlobalProcs
{
    /// The number prompt of the fun verbs: BYOND's input() as num|null, which has no bounds (DV217).
    public static async DmTask<object> admin_input_number(client user, string message, string title = "Input")
    {
        return await tgui_input_number(user, message, title, 0, 1000000000, -1000000000, round_value: FALSE);
    }

    /**
     * firing_squad is a proc for the :B:erforate smite to shoot each individual bullet at them, so that we can add actual delays without sleep() nonsense
     *
     * Hilariously, if you drag someone away mid smite, the bullets will still chase after them from the original spot, possibly hitting other people. Too funny to fix imo
     *
     * Arguments:
     * * target- guy we're shooting obviously
     * * source_turf- where the bullet begins, preferably on a turf next to the target
     * * body_zone- which bodypart we're aiming for, if there is one there
     * * wound_bonus- the wounding power we're assigning to the bullet, since we don't care about the base one
     * * damage- the damage we're assigning to the bullet, since we don't care about the base one
     */
    // tg: code/modules/admin/verbs/adminfun.dm:297
    public static async DmTask firing_squad(mob_living_carbon target = null, turf source_turf = null, object body_zone = null, object wound_bonus = null, object damage = null)
    {
        if (target.get_bodypart(body_zone as string) == null)
            return;
        playsound(target, Dm.resource("sound/items/weapons/gun/revolver/shot.ogg"), 100);
        obj_projectile_bullet_smite divine_wrath = Dm.@new<obj_projectile_bullet_smite>(source_turf);
        divine_wrath.damage = Dm.num(damage);
        divine_wrath.wound_bonus = Dm.num(wound_bonus);
        divine_wrath.original = target;
        divine_wrath.def_zone = Dm.str(body_zone);
        divine_wrath.spread = 0;
        await divine_wrath.aim_projectile(target, source_turf);
        await divine_wrath.fire();
    }

    /// Returns only traits that apply to mobs
    // tg: code/modules/admin/verbs/adminfun.dm:254
    public static object get_mob_admin_traits()
    {
        DmList @out = Dm.list();
        foreach (object key in Dm.each(GLOB.admin_visible_traits))
        {
            if (ispath(key, typeof(mob))) // key is a mob type or subtype
                Dm.append(ref @out, GLOB.admin_visible_traits[key]);
        }
        return @out;
    }
}

public partial class client
{
    // tg: code/modules/admin/verbs/adminfun.dm:310
    public virtual void punish_log(object whom = null, object punishment = null)
    {
        string msg = Dm.text("[] punished [] with [].", key_name_admin(this), key_name_admin(whom), punishment);
        message_admins(msg);
        admin_ticket_log(whom, msg);
        log_admin(Dm.text("[] punished [] with [].", key_name(this), key_name(whom), punishment));
    }
}

// tg: code/modules/admin/verbs/adminfun.dm:1  ADMIN_VERB(admin_explosion, R_ADMIN|R_FUN, "Explosion", ...)
public partial class datum_admin_verb_admin_explosion : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_admin_explosion), "/datum/admin_verb/admin_explosion/proc/__avd_do_verb", "orignator", VERB_ARG_TYPE_OBJ | VERB_ARG_TYPE_TURF | VERB_ARG_TYPE_MOB, typeof(atom), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var orignator = structured_args["orignator"] as atom;
        object devastation_in = await admin_input_number(user, "Range of total devastation. -1 to none");
        if (devastation_in == null)
            return;
        object heavy_in = await admin_input_number(user, "Range of heavy impact. -1 to none");
        if (heavy_in == null)
            return;
        object light_in = await admin_input_number(user, "Range of light impact. -1 to none");
        if (light_in == null)
            return;
        object flash_in = await admin_input_number(user, "Range of flash. -1 to none");
        if (flash_in == null)
            return;
        object flames_in = await admin_input_number(user, "Range of flames. -1 to none");
        if (flames_in == null)
            return;
        float devastation = Dm.num(devastation_in);
        float heavy = Dm.num(heavy_in);
        float light = Dm.num(light_in);
        float flash = Dm.num(flash_in);
        float flames = Dm.num(flames_in);

        if (devastation != -1 || heavy != -1 || light != -1 || flash != -1 || flames != -1)
        {
            if (devastation > 20 || heavy > 20 || light > 20 || flames > 20)
            {
                if (Dm.eq(await tgui_alert(user, "Are you sure you want to do this? It will laaag.", "Confirmation", Dm.list("Yes", "No")), "No"))
                    return;
            }

            await explosion(orignator, devastation, heavy, light, flames, flash, explosion_cause: user.mob);
            log_admin(Dm.text("[] created an explosion ([],[],[],[]) at []", key_name(user), devastation, heavy, light, flames, AREACOORD(orignator)));
            message_admins(Dm.text("[] created an explosion ([],[],[],[]) at []", key_name_admin(user), devastation, heavy, light, flames, AREACOORD(orignator)));
        }
    }
}

// tg: code/modules/admin/verbs/adminfun.dm:29  ADMIN_VERB(admin_emp, R_ADMIN|R_FUN, "EM Pulse", ...)
public partial class datum_admin_verb_admin_emp : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_admin_emp), "/datum/admin_verb/admin_emp/proc/__avd_do_verb", "orignator", VERB_ARG_TYPE_OBJ | VERB_ARG_TYPE_TURF | VERB_ARG_TYPE_MOB, typeof(atom), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var orignator = structured_args["orignator"] as atom;
        object heavy = await admin_input_number(user, "Range of heavy pulse.");
        if (heavy == null)
            return;
        object light = await admin_input_number(user, "Range of light pulse.");
        if (light == null)
            return;

        if (Dm.truthy(heavy) || Dm.truthy(light))
        {
            await empulse(orignator, heavy, light);
            log_admin(Dm.text("[] created an EM Pulse ([],[]) at []", key_name(user), heavy, light, AREACOORD(orignator)));
            message_admins(Dm.text("[] created an EM Pulse ([],[]) at []", key_name_admin(user), heavy, light, AREACOORD(orignator)));
        }
    }
}

// tg: code/modules/admin/verbs/adminfun.dm:44  ADMIN_VERB(gib_them, R_ADMIN, "Gib", ...)
public partial class datum_admin_verb_gib_them : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_gib_them), "/datum/admin_verb/gib_them/proc/__avd_do_verb", "victim", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var victim = structured_args["victim"] as mob;
        object confirm = await tgui_alert(user, "Drop a brain?", "Confirm", Dm.list("Yes", "No", "Cancel"));
        if (!Dm.truthy(confirm))
            confirm = "Cancel";
        if (Dm.eq(confirm, "Cancel"))
            return;
        //Due to the delay here its easy for something to have happened to the mob
        if (victim == null)
            return;

        log_admin(Dm.text("[] has gibbed []", key_name(user), key_name(victim)));
        message_admins(Dm.text("[] has gibbed []", key_name_admin(user), key_name_admin(victim)));

        if (isobserver(victim))
        {
            await Dm.new_async<obj_effect_gibspawner_generic>(get_turf(victim));
            return;
        }

        mob_living living_victim = victim as mob_living;
        if (living_victim != null)
        {
            living_victim.investigate_log("has been gibbed by an admin.", INVESTIGATE_DEATHS);
            if (Dm.eq(confirm, "Yes"))
                await living_victim.gib(DROP_ALL_REMAINS);
            else
                await living_victim.gib(DROP_ORGANS | DROP_BODYPARTS);
        }
    }
}

// tg: code/modules/admin/verbs/adminfun.dm:70  ADMIN_VERB(gib_self, R_ADMIN, "Gibself", ...)
public partial class datum_admin_verb_gib_self : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object confirm = await tgui_alert(user, "You sure?", "Confirm", Dm.list("Yes", "No"));
        if (!Dm.eq(confirm, "Yes"))
            return;
        log_admin(Dm.text("[] used gibself.", key_name(user)));
        message_admins(span_adminnotice(Dm.text("[] used gibself.", key_name_admin(user))));

        mob_living ourself = user.mob as mob_living;
        if (ourself != null)
            await ourself.gib();
    }
}

// tg: code/modules/admin/verbs/adminfun.dm:82  ADMIN_VERB(dust_self, R_ADMIN, "Dustself", ...)
public partial class datum_admin_verb_dust_self : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object confirm = await tgui_alert(user, "You sure?", "Confirm", Dm.list("Yes", "No"));
        if (!Dm.eq(confirm, "Yes"))
            return;
        log_admin(Dm.text("[] used dustself.", key_name(user)));
        message_admins(span_adminnotice(Dm.text("[] used dustself.", key_name_admin(user))));

        mob_living ourself = user.mob as mob_living;
        if (ourself != null)
            await ourself.dust(just_ash: FALSE, drop_items: FALSE, force: TRUE);
    }
}

// tg: code/modules/admin/verbs/adminfun.dm:94  ADMIN_VERB(everyone_random, R_SERVER, "Make Everyone Random", ...)
public partial class datum_admin_verb_everyone_random : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (Dm.truthy(SSticker.HasRoundStarted()))
        {
            to_chat(user, "Nope you can't do this, the game's already started. This only works before rounds!", confidential: TRUE);
            return;
        }

        object frn = config.Get(typeof(datum_config_entry_flag_force_random_names));
        if (Dm.truthy(frn))
        {
            await config.Set(typeof(datum_config_entry_flag_force_random_names), FALSE);
            message_admins(Dm.text("Admin [] has disabled \"Everyone is Special\" mode.", key_name_admin(user)));
            to_chat(user, "Disabled.", confidential: TRUE);
            return;
        }

        object notifyplayers = await tgui_alert(user, "Do you want to notify the players?", "Options", Dm.list("Yes", "No", "Cancel"));
        if (!Dm.truthy(notifyplayers))
            notifyplayers = "Cancel";
        if (Dm.eq(notifyplayers, "Cancel"))
            return;

        log_admin(Dm.text("Admin [] has forced the players to have random appearances.", key_name(user)));
        message_admins(Dm.text("Admin [] has forced the players to have random appearances.", key_name_admin(user)));

        if (Dm.eq(notifyplayers, "Yes"))
            to_chat(world, span_adminnotice(Dm.text("Admin [] has forced the players to have completely random identities!", user.key)), confidential: TRUE);

        to_chat(user, "<i>Remember: you can always disable the randomness by using the verb again, assuming the round hasn't started yet</i>.", confidential: TRUE);

        await config.Set(typeof(datum_config_entry_flag_force_random_names), TRUE);
    }
}

// tg: code/modules/admin/verbs/adminfun.dm:121  ADMIN_VERB(mass_zombie_infection, R_ADMIN, "Mass Zombie Infection", ...)
public partial class datum_admin_verb_mass_zombie_infection : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object confirm = await tgui_alert(user, "Please confirm you want to add latent zombie organs in all humans?", "Confirm Zombies", Dm.list("Yes", "No"));
        if (!Dm.eq(confirm, "Yes"))
            return;

        foreach (mob_living_carbon_human H in Dm.each_cast<mob_living_carbon_human>(GLOB.human_list))
            await Dm.new_async<obj_item_organ_zombie_infection_nodamage>(H);

        message_admins(Dm.text("[] added a latent zombie infection to all humans.", key_name_admin(user)));
        log_admin(Dm.text("[] added a latent zombie infection to all humans.", key_name(user)));
    }
}

// tg: code/modules/admin/verbs/adminfun.dm:134  ADMIN_VERB(mass_zombie_cure, R_ADMIN, "Mass Zombie Cure", ...)
public partial class datum_admin_verb_mass_zombie_cure : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object confirm = await tgui_alert(user, "Please confirm you want to cure all zombies?", "Confirm Zombie Cure", Dm.list("Yes", "No"));
        if (!Dm.eq(confirm, "Yes"))
            return;

        // the organ removes itself from the list when it is deleted, so the loop walks a copy
        foreach (obj_item_organ_zombie_infection_nodamage I in Dm.each<obj_item_organ_zombie_infection_nodamage>(GLOB.zombie_infection_list.Copy()))
            qdel(I);

        message_admins(Dm.text("[] cured all zombies.", key_name_admin(user)));
        log_admin(Dm.text("[] cured all zombies.", key_name(user)));
    }
}

// tg: code/modules/admin/verbs/adminfun.dm:146  ADMIN_VERB(polymorph_all, R_ADMIN, "Polymorph All", ...)
public partial class datum_admin_verb_polymorph_all : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object confirm = await tgui_alert(user, "Please confirm you want polymorph all mobs?", "Confirm Polymorph", Dm.list("Yes", "No"));
        if (!Dm.eq(confirm, "Yes"))
            return;

        DmList mobs = shuffle(GLOB.alive_mob_list.Copy()) as DmList; // might change while iterating
        string who_did_it = Dm.str(key_name_admin(user));

        message_admins(Dm.text("[] started polymorphed all living mobs.", key_name_admin(user)));
        log_admin(Dm.text("[] polymorphed all living mobs.", key_name(user)));

        foreach (mob_living M in Dm.each<mob_living>(mobs))
        {
            CHECK_TICK();

            if (M == null)
                continue;

            M.audible_message(span_hear("...wabbajack...wabbajack..."));
            playsound(M.loc as atom, Dm.resource("sound/effects/magic/staff_change.ogg"), 50, TRUE, -1);

            await M.wabbajack();
        }

        message_admins(Dm.text("Mass polymorph started by [] is complete.", who_did_it));
    }
}

/// Allow admin to mass add or remove a trait across all mobs
// tg: code/modules/admin/verbs/adminfun.dm:172  ADMIN_VERB(mass_modify_traits, R_FUN, "Mass Modify Traits", ...)
public partial class datum_admin_verb_mass_modify_traits : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object choice = await tgui_alert(user, "Add or Remove Trait?", "Mass Add/Remove Trait", Dm.list("Add", "Remove"));
        if (choice == null)
            return;
        bool is_add = Dm.eq(choice, "Add");
        string lower_choice = Dm.str(lowertext(choice));

        // Build list of valid traits that can be applied to mobs
        DmList available_traits = Dm.list();
        foreach (object key in Dm.each(GLOB.admin_visible_traits))
        {
            if (ispath(typeof(mob), key as Type)) // so we get atom and atom/movable traits too, which doing (istype(key, /mob)) would skip
                Dm.append(ref available_traits, GLOB.admin_visible_traits[key]);
        }
        if (length(available_traits) == 0)
            return;

        available_traits = sort_list(available_traits, "/proc/" + nameof(GlobalProcs.cmp_typepaths_asc)) as DmList; // sort alphabetically

        object mob_trait = await tgui_input_list(user, Dm.text("Select a trait to [].", lower_choice), Dm.text("Mass [] Trait", choice), available_traits);
        if (mob_trait == null)
            return;
        mob_trait = available_traits[mob_trait];

        object target_scope = await tgui_alert(user, Dm.text("[] [] all mobs, or only cliented ones?", choice, lower_choice == "add" ? "to" : "from"), "Scope", Dm.list("All", "Cliented"));
        if (!Dm.truthy(target_scope))
            return;
        bool cliented_only = Dm.eq(target_scope, "Cliented");

        // So we get readable trait name to display in the uis
        if (GLOB.admin_trait_name_map == null)
            GLOB.admin_trait_name_map = generate_admin_trait_name_map() as DmList;
        object trait_name = GLOB.admin_trait_name_map[mob_trait];
        if (!Dm.truthy(trait_name))
            trait_name = mob_trait;

        // Ask for confirmation first
        string action_word = is_add ? "to" : "from";
        object confirm = await tgui_alert(
            user,
            Dm.text("Please confirm you want to [] [] [] every [] mob?", lower_choice, trait_name, action_word, cliented_only ? "cliented" : ""),
            Dm.text("Confirm Mass [] Trait", choice),
            Dm.list("Yes", "No"));
        if (!Dm.eq(confirm, "Yes"))
            return;

        // Perform operation
        float affected = 0;
        if (is_add) // Adding trait
        {
            object needs_movetype = GLOB.movement_type_trait_to_flag[mob_trait];
            foreach (mob mob_to_modify in Dm.each_cast<mob>(GLOB.alive_mob_list))
            {
                if (cliented_only && mob_to_modify.client == null)
                    continue;
                if (Dm.truthy(needs_movetype))
                    await mob_to_modify.AddElement(typeof(datum_element_movetype_handler));
                ADD_TRAIT(mob_to_modify, mob_trait, TRAIT_ADMIN_GRANTED);
                affected++;
            }
        }
        else // Removing trait
        {
            object source = null;
            object remove_mode = await tgui_alert(user, "Remove from specific source?", "Mass Remove Trait", Dm.list("All", "Admin-Granted Traits", "Specific"));
            if (remove_mode == null)
                return;

            switch (remove_mode as string)
            {
                case "Admin-Granted Traits":
                    source = TRAIT_ADMIN_GRANTED;
                    break;
                case "Specific":
                    object typed_source = await tgui_input_text(user, "Enter source", "Mass Remove Trait", max_length: MAX_NAME_LEN);
                    if (typed_source == null)
                        return;
                    source = lowertext(typed_source);
                    break;
            }

            foreach (mob mob_to_modify in Dm.each_cast<mob>(GLOB.alive_mob_list))
            {
                if (cliented_only && mob_to_modify.client == null)
                    continue;
                REMOVE_TRAIT(mob_to_modify, mob_trait, source);
                affected++;
            }
        }

        if (affected != 0)
        {
            string plural = affected == 1 ? "mob" : "mobs";
            string log_msg = Dm.text("[] mass [][] [] [] [] [].", key_name_admin(user), lower_choice, is_add ? "ed" : "d", trait_name, action_word, affected, plural);
            message_admins(log_msg);
            log_admin(log_msg);
        }
    }
}

// tg: code/modules/admin/verbs/adminfun.dm:261  ADMIN_VERB_AND_CONTEXT_MENU(admin_smite, R_ADMIN|R_FUN, "Smite", ...)
public partial class datum_admin_verb_admin_smite : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_admin_smite), "/datum/admin_verb/admin_smite/proc/__avd_do_verb", "target", VERB_ARG_TYPE_MOB, typeof(mob_living), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var target = structured_args["target"] as mob_living;
        object punishment = await tgui_input_list(user, "Choose a punishment", "DIVINE SMITING", GLOB.smites);

        if (QDELETED(target) || !Dm.truthy(punishment))
            return;

        Type smite_path = GLOB.smites[punishment] as Type;
        datum_smite smite = await Dm.new_async(smite_path) as datum_smite;
        object configuration_success = await smite.configure(user);
        if (configuration_success != null && Dm.eq(configuration_success, FALSE))
            return;
        await smite.do_effect(user, target);
    }
}

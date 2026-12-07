// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/adminjump.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class atom_movable
{
    /// Proc to hook user-enacted teleporting behavior and keep logging of the event.
    // tg: code/modules/admin/verbs/adminjump.dm:87
    public virtual async DmTask admin_teleport(atom new_location = null)
    {
        if (new_location == null)
        {
            log_admin(Dm.text("[] teleported [] to nullspace", key_name(usr), key_name(this)));
            await moveToNullspace();
        }
        else
        {
            turf location = get_turf(new_location);
            log_admin(Dm.text("[] teleported [] to []", key_name(usr), key_name(this), AREACOORD(location)));
            await forceMove(new_location);
        }
    }
}

public partial class mob
{
    // tg: code/modules/admin/verbs/adminjump.dm:96
    public override async DmTask admin_teleport(atom new_location = null)
    {
        turf location = get_turf(new_location);
        string msg = Dm.text("[] teleported [] to []", key_name_admin(usr), ADMIN_LOOKUPFLW(this), new_location == null ? "nullspace" : ADMIN_VERBOSEJMP(location));
        message_admins(msg);
        admin_ticket_log(this, msg);
        await base.admin_teleport(new_location);
    }
}

// BLACKBOX_LOG_ADMIN_VERB at the end of each verb below: the blackbox (not translated).

// tg: code/modules/admin/verbs/adminjump.dm:1  ADMIN_VERB(jump_to_area, R_ADMIN, "Jump To Area", ...)
public partial class datum_admin_verb_jump_to_area : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_jump_to_area), "/datum/admin_verb/jump_to_area/proc/__avd_do_verb", "target", VERB_ARG_TYPE_AREA, typeof(area), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var target = structured_args["target"] as area;
        turf drop_location = null;
        foreach (DmList zlevel_turfs in Dm.each_cast<DmList>(target.get_zlevel_turf_lists()))
        {
            foreach (turf area_turf in Dm.each_cast<turf>(zlevel_turfs))
            {
                if (Dm.truthy(area_turf.density))
                    continue;
                drop_location = area_turf;
                goto top_level__break;
            }
        }
        top_level__break:

        if (drop_location == null)
        {
            to_chat(user, span_warning("No valid drop location found in the area!"));
            return;
        }

        await user.mob.abstract_move(drop_location);
        log_admin(Dm.text("[] jumped to []", key_name(user), AREACOORD(drop_location)));
        message_admins(Dm.text("[] jumped to []", key_name_admin(user), AREACOORD(drop_location)));
    }
}

// tg: code/modules/admin/verbs/adminjump.dm:20  ADMIN_VERB_ONLY_CONTEXT_MENU(jump_to_turf, R_ADMIN, "Jump To Turf", /turf)
public partial class datum_admin_verb_jump_to_turf : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_jump_to_turf), "/datum/admin_verb/jump_to_turf/proc/__avd_do_verb", "locale", VERB_ARG_TYPE_TURF, typeof(turf), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var locale = structured_args["locale"] as turf;
        log_admin(Dm.text("[] jumped to []", key_name(user), AREACOORD(locale)));
        message_admins(Dm.text("[] jumped to []", key_name_admin(user), AREACOORD(locale)));
        await user.mob.abstract_move(locale);
    }
}

// tg: code/modules/admin/verbs/adminjump.dm:27  ADMIN_VERB_ONLY_CONTEXT_MENU(jump_to_mob, R_ADMIN, "Jump To Mob", /mob)
public partial class datum_admin_verb_jump_to_mob : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_jump_to_mob), "/datum/admin_verb/jump_to_mob/proc/__avd_do_verb", "target", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var target = structured_args["target"] as mob;
        await user.mob.abstract_move(target.loc as atom);
        log_admin(Dm.text("[] jumped to []", key_name(user), key_name(target)));
        message_admins(Dm.text("[] jumped to [] at []", key_name_admin(user), ADMIN_LOOKUPFLW(target), AREACOORD(target)));
    }
}

// tg: code/modules/admin/verbs/adminjump.dm:34  ADMIN_VERB(jump_to_coord, R_ADMIN, "Jump To Coordinate", ...)
public partial class datum_admin_verb_jump_to_coord : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_jump_to_coord), "/datum/admin_verb/jump_to_coord/proc/__avd_do_verb", "cx", VERB_ARG_TYPE_NUM, null, VERB_ARG_SOURCE_INPUT);
        ____register_verb_arg(typeof(datum_admin_verb_jump_to_coord), "/datum/admin_verb/jump_to_coord/proc/__avd_do_verb", "cy", VERB_ARG_TYPE_NUM, null, VERB_ARG_SOURCE_INPUT);
        ____register_verb_arg(typeof(datum_admin_verb_jump_to_coord), "/datum/admin_verb/jump_to_coord/proc/__avd_do_verb", "cz", VERB_ARG_TYPE_NUM, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object cx = structured_args["cx"];
        object cy = structured_args["cy"];
        object cz = structured_args["cz"];
        turf where_we_droppin = locate(Dm.num(cx), Dm.num(cy), Dm.num(cz));
        if (where_we_droppin == null)
        {
            to_chat(user, span_warning("Invalid coordinates."));
            return;
        }

        await user.mob.abstract_move(where_we_droppin);
        message_admins(Dm.text("[] jumped to coordinates [], [], []", key_name_admin(user), cx, cy, cz));
    }
}

// tg: code/modules/admin/verbs/adminjump.dm:46  ADMIN_VERB(jump_to_key, R_ADMIN, "Jump To Key", ...)
public partial class datum_admin_verb_jump_to_key : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (!isobserver(user.mob))
        {
            // The AGhost verb has no translated body yet (it is hidden, DV911): without it the admin jumps in the body they have.
            if (SSadmin_verbs.admin_verbs_by_type[typeof(datum_admin_verb_admin_ghost)] != null)
                await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_admin_ghost));
            else
                Dm.Deferred("code/modules/admin/verbs/adminjump.dm:48", "jump_to_key: the AGhost verb (admin_verbs.dm:19), the admin keeps their body");
        }

        DmList keys = Dm.list();
        foreach (mob M in Dm.each_cast<mob>(GLOB.player_list))
            keys.Add(M.client);
        // BYOND's input(...) as null|anything in list is tgui's list prompt (DV217)
        var selection = await tgui_input_list(user, "Please, select a player!", "Admin Jumping", sort_key(keys) as DmList) as client;
        if (selection == null)
        {
            to_chat(user, "No keys found.", confidential: TRUE);
            return;
        }
        mob M2 = selection.mob;
        log_admin(Dm.text("[] jumped to []", key_name(user), key_name(M2)));
        message_admins(Dm.text("[] jumped to []", key_name_admin(user), ADMIN_LOOKUPFLW(M2)));
        await user.mob.abstract_move(M2.loc as atom);
    }
}

// tg: code/modules/admin/verbs/adminjump.dm:63  ADMIN_VERB(jump_to_ghost, R_ADMIN, "Jump To Ghost", ...)
public partial class datum_admin_verb_jump_to_ghost : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var ghost = user.mob as mob_dead_observer;
        if (!isobserver(ghost))
            return;
        var body = ghost?.mind?.current as mob_living;
        if (body == null)
        {
            to_chat(user, "No valid body to bring to ghost.", confidential: TRUE);
            return;
        }
        log_admin(Dm.text("[] jumped to their Aghost at []", key_name(user), AREACOORD(ghost.loc as atom)));
        message_admins(Dm.text("[] jumped to their Aghost [] at []", key_name_admin(user), ADMIN_FLW(body), AREACOORD(ghost.loc as atom)));
        await body.abstract_move(ghost.loc as atom);
        await body.setDir(ghost.dir);
        if (SSadmin_verbs.admin_verbs_by_type[typeof(datum_admin_verb_admin_ghost)] != null)
            await SSadmin_verbs.dynamic_invoke_verb(user, typeof(datum_admin_verb_admin_ghost));
        else
            Dm.Deferred("code/modules/admin/verbs/adminjump.dm:77", "jump_to_ghost: the AGhost verb (admin_verbs.dm:19), the admin stays a ghost");
    }
}

// tg: code/modules/admin/verbs/adminjump.dm:80  ADMIN_VERB_AND_CONTEXT_MENU(get_mob, R_ADMIN, "Get Mob", ..., /mob)
public partial class datum_admin_verb_get_mob : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_get_mob), "/datum/admin_verb/get_mob/proc/__avd_do_verb", "target", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var target = structured_args["target"] as mob;
        atom loc = get_turf(user.mob);
        await target.admin_teleport(loc);
    }
}

// tg: code/modules/admin/verbs/adminjump.dm:104  ADMIN_VERB(get_key, R_ADMIN, "Get Key", ...)
public partial class datum_admin_verb_get_key : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList keys = Dm.list();
        foreach (mob M in Dm.each_cast<mob>(GLOB.player_list))
            keys.Add(M.client);
        var selection = await tgui_input_list(user, "Please, select a player!", "Admin Jumping", sort_key(keys) as DmList) as client;
        if (selection == null)
            return;
        mob M2 = selection.mob;

        if (M2 == null)
            return;
        log_admin(Dm.text("[] teleported []", key_name(user), key_name(M2)));
        string msg = Dm.text("[] teleported []", key_name_admin(user), ADMIN_LOOKUPFLW(M2));
        message_admins(msg);
        admin_ticket_log(M2, msg);
        if (M2 != null)
            await M2.forceMove(get_turf(user.mob)); // tg passes the client; get_turf of a client finds nothing here, so its mob stands in
    }
}

// tg: code/modules/admin/verbs/adminjump.dm:122  ADMIN_VERB_AND_CONTEXT_MENU(send_mob, R_ADMIN, "Send Mob", ..., /mob)
public partial class datum_admin_verb_send_mob : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_send_mob), "/datum/admin_verb/send_mob/proc/__avd_do_verb", "jumper", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var jumper = structured_args["jumper"] as mob;
        DmList sorted_areas = get_sorted_areas() as DmList;
        if (!Dm.truthy(length(sorted_areas)))
        {
            to_chat(user, "No areas found.", confidential: TRUE);
            return;
        }
        var target_area = await tgui_input_list(user, "Pick an area", "Send Mob", sorted_areas);
        if (target_area == null)
            return;
        if (target_area is not area)
            return;
        DmList turfs = get_area_turfs(target_area) as DmList;
        if (Dm.truthy(length(turfs)) && Dm.truthy(await jumper.forceMove(pick(turfs) as turf)))
        {
            log_admin(Dm.text("[] teleported [] to []", key_name(user), key_name(jumper), AREACOORD(jumper)));
            string msg = Dm.text("[] teleported [] to []", key_name_admin(user), ADMIN_LOOKUPFLW(jumper), AREACOORD(jumper));
            message_admins(msg);
            admin_ticket_log(jumper, msg);
        }
        else
            to_chat(user, "Failed to move mob to a valid location.", confidential: TRUE);
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/spawn_panel/spawn_handling.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. selected_atom of the spawn params is a typepath here (a Type), as tg's is.

public partial class datum_spawnpanel
{
    /*
        Handles spawning an atom. See the call examples for the proper spawn parameters fetching.
    */
    // tg: code/modules/admin/spawn_panel/spawn_handling.dm:17
    public virtual async DmTask spawn_atom(DmList spawn_params = null, mob user = null)
    {
        if (!Dm.truthy(check_rights(R_SPAWN)) || spawn_params == null)
            return;

        Type atom_to_spawn = spawn_params["selected_atom"] as Type;

        if (atom_to_spawn == null || (!ispath(atom_to_spawn, typeof(obj)) && !ispath(atom_to_spawn, typeof(turf)) && !ispath(atom_to_spawn, typeof(mob))))
            return;

        float amount = clamp(Dm.num(text2num(spawn_params["atom_amount"])), 1, ADMIN_SPAWN_CAP);

        float X = Dm.truthy(offset["X"]) ? Dm.num(offset["X"]) : 0;
        float Y = Dm.truthy(offset["Y"]) ? Dm.num(offset["Y"]) : 0;
        float Z = Dm.truthy(offset["Z"]) ? Dm.num(offset["Z"]) : 0;

        float atom_dir = Dm.truthy(text2num(spawn_params["atom_dir"])) ? Dm.num(text2num(spawn_params["atom_dir"])) : 1;
        string atom_name = Dm.str(sanitize(spawn_params["atom_name"])) ?? "";

        string where_target_type = Dm.str(spawn_params["where_target_type"]);
        atom target = null;

        if (where_target_type == WHERE_MOB_HAND || where_target_type == WHERE_TARGETED_MOB_HAND)
        {
            target = where_target_type == WHERE_TARGETED_MOB_HAND ? spawn_params["target"] as atom : user;

            if (target == null)
            {
                to_chat(user, span_warning("No target specified."));
                return;
            }

            if (!ismob(target))
            {
                to_chat(user, span_warning("The targeted atom is not a mob."));
                return;
            }

            if (!iscarbon(target) && !iscyborg(target))
            {
                to_chat(user, span_warning("Can only spawn in hand when the target is a carbon mob or a cyborg."));
                where_target_type = WHERE_FLOOR_BELOW_MOB;
            }
        }
        else if (where_target_type == WHERE_MARKED_OBJECT || where_target_type == WHERE_IN_MARKED_OBJECT)
        {
            if (!Dm.truthy(user.client.holder.marked_datum))
            {
                to_chat(user, span_warning("You don't have any object marked."));
                return;
            }
            else if (user.client.holder.marked_datum is not atom marked)
            {
                to_chat(user, span_warning("The object you have marked cannot be used as a target. Target must be of type /atom."));
                return;
            }
            else
                target = where_target_type == WHERE_MARKED_OBJECT ? get_turf(marked) : marked;
        }
        else if (where_target_type == WHERE_TARGETED_LOCATION || where_target_type == WHERE_TARGETED_LOCATION_POD)
            target = spawn_params["target"] as atom;
        else
        {
            switch (Dm.str(spawn_params["offset_type"]))
            {
                case OFFSET_ABSOLUTE:
                    target = locate(X, Y, Z);
                    break;

                case OFFSET_RELATIVE:
                {
                    turf relative_turf = null;
                    atom user_loc = user.loc as atom;

                    if (user_loc != null)
                        relative_turf = get_turf(user_loc);

                    if (relative_turf == null)
                    {
                        if (isobserver(user))
                        {
                            var user_observer = (mob_dead_observer)user;
                            relative_turf = get_turf(user_observer.client?.eye as atom) ?? get_turf(user_observer);
                        }
                        if (relative_turf == null)
                            relative_turf = locate(1, 1, 1);
                    }

                    if (relative_turf == null)
                    {
                        to_chat(user, span_warning("Could not determine a valid relative location."));
                        return;
                    }

                    target = locate(relative_turf.x + X, relative_turf.y + Y, relative_turf.z + Z);
                    break;
                }
            }
        }

        if (target == null)
            return;

        bool use_droppod = where_target_type == WHERE_SUPPLY_BELOW_MOB || where_target_type == WHERE_TARGETED_LOCATION_POD;

        obj_structure_closet_supplypod_centcompod pod = null;
        if (use_droppod)
            pod = Dm.@new<obj_structure_closet_supplypod_centcompod>();

        for (float i = 1; i <= amount; i++)
        {
            if (ispath(atom_to_spawn, typeof(turf)))
            {
                turf original_turf = get_turf(target); //Get_turf is required here, because if target is not a turf we are cooked chat.
                turf created_turf = await original_turf.ChangeTurf(atom_to_spawn) as turf;
                if (created_turf != null && atom_name.Length > 0)
                    created_turf.name = atom_name;
                continue;
            }

            atom created_atom = await Dm.new_async(atom_to_spawn, use_droppod ? pod : target) as atom;

            if (QDELETED(created_atom))
                return;

            Dm.combine(ref created_atom.flags_1, ADMIN_SPAWNED_1);

            if (Dm.truthy(spawn_params["apply_icon_override"]))
            {
                if (Dm.truthy(spawn_params["selected_atom_icon"]))
                    created_atom.icon = Dm.resource(Dm.str(spawn_params["selected_atom_icon"]));

                if (Dm.truthy(spawn_params["selected_atom_icon_state"]))
                    created_atom.icon_state = Dm.str(spawn_params["selected_atom_icon_state"]);
            }

            if (Dm.truthy(spawn_params["atom_icon_size"]))
            {
                // tg casts any mob; only a living mob has a size
                if (created_atom is mob_living created_mob)
                {
                    created_mob.current_size = Dm.num(spawn_params["atom_icon_size"]) / 100;
                }
            }

            if (atom_dir != 0)
                await created_atom.setDir(atom_dir);

            if (atom_name.Length > 0)
            {
                created_atom.name = atom_name;
                if (ismob(created_atom))
                {
                    var created_mob = (mob)created_atom;
                    created_mob.real_name = atom_name;
                }
            }

            if ((where_target_type == WHERE_MOB_HAND || where_target_type == WHERE_TARGETED_MOB_HAND) && isliving(target) && isitem(created_atom))
            {
                var living_target = (mob_living)target;
                var created_item = (obj_item)created_atom;
                await living_target.put_in_hands(created_item);

                if (iscyborg(living_target))
                {
                    var target_robot = (mob_living_silicon_robot)living_target;
                    if (target_robot.model != null)
                    {
                        await target_robot.model.add_module(created_item, TRUE, TRUE);
                        await target_robot.activate_module(created_item);
                    }
                }
            }
        }

        if (pod != null)
            Dm.@new<obj_effect_pod_landingzone>(target, pod);

        log_admin(Dm.text("[] created [] of []", key_name(user), amount == 1 ? "an instance" : Dm.text("[] instances", amount), atom_to_spawn));
        if (ispath(atom_to_spawn, typeof(mob)))
            message_admins(Dm.text("[] created [] of []", key_name_admin(user), amount == 1 ? "an instance" : Dm.text("[] instances", amount), atom_to_spawn));
    }
}

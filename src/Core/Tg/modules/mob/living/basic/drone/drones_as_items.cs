// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/drone/drones_as_items.dm and code/modules/mob_spawn/ghost_roles/drone_roles.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Silicons SI7 (D326): the whole files. The drone shell: a ghost role item for drones.

/** Drone Shell: Ghost role item for drones
 *
 * A simple mob spawner item that transforms into a maintenance drone
 * Respects drone minimum age
 */
// tg: code/modules/mob/living/basic/drone/drones_as_items.dm:7
public partial class obj_effect_mob_spawn_ghost_role_drone : obj_effect_mob_spawn_ghost_role
{
    // tg: code/modules/mob/living/basic/drone/drones_as_items.dm:25
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        var area = get_area(this) as area;
        if (area != null)
        {
            notify_ghosts(
                I18n.T("A drone shell has been created in [].", area.name),
                source: this,
                header: "Drone Shell Created",
                click_interact: TRUE,
                ignore_key: POLL_IGNORE_DRONE,
                notify_flags: GHOST_NOTIFY_IGNORE_MAPLOAD);
        }
        return dot;
    }

    // tg: code/modules/mob/living/basic/drone/drones_as_items.dm:37
    public override object allow_spawn(mob user = null, object silent = null)
    {
        silent ??= FALSE;
        client user_client = user.client;
        if (!Dm.initial(mob_type, (mob_living_basic_drone d) => Dm.truthy(d.shy)) || user_client == null || !Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_restrictions_other))))
            return base.allow_spawn(user, silent);
        object required_role = config.Get(typeof(datum_config_entry_string_drone_required_role));
        float required_playtime = Dm.num(config.Get(typeof(datum_config_entry_number_drone_role_playtime))) * 60;
        if (Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_restrictions_admin_bypass))) && Dm.truthy(check_rights_for(user.client, R_ADMIN)))
            return base.allow_spawn(user, silent);
        if (Dm.truthy(Dm.bitand(user?.client?.prefs.db_flags, DB_FLAG_EXEMPT)))
            return base.allow_spawn(user, silent);
        if (required_playtime <= 0)
            return base.allow_spawn(user, silent);
        object current_playtime = user_client?.calc_exp_type(required_role);
        if (Dm.lt(current_playtime, required_playtime))
        {
            float minutes_left = required_playtime - Dm.num(current_playtime);
            string playtime_left = DisplayTimeText(minutes_left * (1 * MINUTES));
            if (!Dm.truthy(silent))
                to_chat(user, span_danger(Dm.text("You need to play [] more as [] to spawn as a Maintenance Drone!", playtime_left, required_role)));
            return FALSE;
        }
        return base.allow_spawn(user, silent);
    }
}

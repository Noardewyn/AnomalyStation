// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_action_cooldown_grand_ritual : datum_action_cooldown
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:60
    private static ref Type[] area_whitelist => ref TgState.Current.datum_action_cooldown_grand_ritual__area_whitelist;

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:75
    private static ref Type[] area_blacklist => ref TgState.Current.datum_action_cooldown_grand_ritual__area_blacklist;

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:207
    public Type get_appropriate_rune_typepath()
    {
        if (times_completed < GRAND_RITUAL_FINALE_COUNT - 1 || Dm.truthy(drew_finale))
            return typeof(obj_effect_grand_rune);
        if (total_cheese_sacrificed >= 50)
            return typeof(obj_effect_grand_rune_finale_cheesy);
        return typeof(obj_effect_grand_rune_finale);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:105
    public override async DmTask<object> Grant(mob grant_to = null, params object[] __extra)
    {
        var result = await base.Grant(grant_to, __extra);
        if (owner != null)
            RegisterSignal(owner, COMSIG_MOVABLE_MOVED, nameof(update_status_on_signal));
        if (owner != null && target_area == null)
            set_new_area();
        return result;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:113
    public override async DmTask Remove(mob remove_from = null)
    {
        await base.Remove(remove_from);
        UnregisterSignal(remove_from, COMSIG_MOVABLE_MOVED);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:86
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        if (!Dm.truthy(await base.IsAvailable(feedback)))
            return FALSE;
        if (owner?.loc is turf)
            return TRUE;
        if (Dm.truthy(feedback))
            owner?.balloon_alert(owner, I18n.T("can't reach the floor!"));
        return FALSE;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:124
    public static object is_nexus_area(Type path)
    {
        if (path == null || Dm.truthy(Dm.initial(path, "outdoors")))
            return FALSE;
        return Array.Exists(area_whitelist, type => type.IsAssignableFrom(path)) && !Array.Exists(area_blacklist, type => type.IsAssignableFrom(path)) ? TRUE : FALSE;
    }

    public void set_new_area()
    {
        var candidates = Dm.list();
        foreach (var path in Dm.each<Type>(GLOB.the_station_areas))
        {
            if (!Dm.truthy(is_nexus_area(path)))
                continue;
            if (get_area_turfs(path) is DmList { len: > 0 })
                candidates.Add(path);
        }
        target_area = candidates.len > 0 ? Dm.pick(candidates) as Type : null;
        if (target_area != null)
            to_chat(owner, span_alert(I18n.T("The next nexus of power lies within []", Dm.initial(target_area, "name"))));
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:97
    public override async DmTask<object> Activate(atom target = null)
    {
        var result = await base.Activate(target);
        if (owner?.loc is not turf floor)
            return result;
        validate_area();
        if (target_area != null && target_area.IsInstanceOfType(get_area(owner)))
            start_drawing_rune(floor);
        else if (target_area != null)
            pinpoint_area();
        return result;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:117
    public object validate_area()
    {
        if (target_area != null && get_area_turfs(target_area) is DmList { len: > 0 })
            return TRUE;
        set_new_area();
        return FALSE;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:245
    public void pinpoint_area()
    {
        var destination = Dm.pick(get_area_turfs(target_area) as DmList) as turf;
        owner.balloon_alert(owner, get_pinpoint_text(destination, get_turf(owner)));
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:137
    public void start_drawing_rune(turf floor)
    {
        if (rune?.resolve() != null)
        {
            owner.balloon_alert(owner, I18n.T("rune already exists!"));
            return;
        }
        foreach (var tile in Dm.each<turf>(range(1, floor)))
            if (tile is turf_closed_indestructible or turf_open_chasm or turf_open_indestructible or turf_open_lava or turf_open_openspace or turf_open_space)
            {
                owner.balloon_alert(owner, I18n.T("invalid floor!"));
                return;
            }
        if (Dm.locate_type(typeof(obj_effect_grand_rune), range(3, floor)) != null)
        {
            owner.balloon_alert(owner, I18n.T("rune too close!"));
            return;
        }
        if (Dm.truthy(drawing_rune))
        {
            owner.balloon_alert(owner, I18n.T("already drawing!"));
            return;
        }
        Waiting.WaitforFalse(draw_rune(floor));
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:161
    public async DmTask draw_rune(turf floor)
    {
        drawing_rune = TRUE;
        try
        {
            var path = get_appropriate_rune_typepath();
            floor.balloon_alert(owner, I18n.T("conjuring rune..."));
            var cheese = path == typeof(obj_effect_grand_rune_finale_cheesy);
            var drawEffect = (atom)Dm.@new(cheese ? typeof(obj_effect_temp_visual_wizard_rune_drawing_cheese) : typeof(obj_effect_temp_visual_wizard_rune_drawing), floor);
            if (!Dm.truthy(await do_after(owner, 4 * SECONDS, floor)))
            {
                floor.balloon_alert(owner, I18n.T("interrupted!"));
                qdel(drawEffect);
                Dm.@new(cheese ? typeof(obj_effect_temp_visual_wizard_rune_failed_cheese) : typeof(obj_effect_temp_visual_wizard_rune_failed), floor);
                return;
            }
            var evaporated_obstacles = FALSE;
            foreach (var obstacle in Dm.each<atom>(range(1, floor)))
            {
                if (!Dm.truthy(obstacle.density))
                    continue;
                evaporated_obstacles = TRUE;
                Dm.@new<obj_effect_temp_visual_emp_pulse>(obstacle);
                if (obstacle is turf_closed_wall wall)
                    await wall.dismantle_wall(devastated: TRUE);
                else
                    await obstacle.atom_destruction("magic");
            }
            if (Dm.truthy(evaporated_obstacles))
                playsound(floor, "sound/effects/magic/blind.ogg", 100, TRUE);
            floor.balloon_alert(owner, I18n.T("rune created"));
            var drawn = (obj_effect_grand_rune)Dm.@new(path, floor, times_completed);
            if (drawn is obj_effect_grand_rune_finale)
                drew_finale = TRUE;
            rune = WEAKREF(drawn) as datum_weakref;
            RegisterSignal(drawn, COMSIG_GRAND_RUNE_COMPLETE, nameof(on_rune_complete));
            StartCooldown(2 * MINUTES);
        }
        finally
        {
            drawing_rune = FALSE;
        }
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:217
    public void on_rune_complete(atom source, float cheese_sacrificed)
    {
        if (source == null || !Dm.eq(source, rune?.resolve()))
            return;
        UnregisterSignal(source, COMSIG_GRAND_RUNE_COMPLETE);
        total_cheese_sacrificed += cheese_sacrificed;
        if (total_cheese_sacrificed >= 50)
        {
            if (!Dm.truthy(total_cheese_goal_met))
            {
                total_cheese_goal_met = TRUE;
                to_chat(owner, span_revenbignotice(I18n.T("YES! CHEESE! CHEESE FOR EVERYONE! SUCH A GRAND FEAST! YOU SHALL HAVE YOUR PRIZE, MY CHAMPION!!")));
            }
            else
                to_chat(owner, span_revennotice(I18n.T("You hear maddening laughter as you are hit with an overwhelming odor of fine cheddar...")));
        }
        else if (Dm.truthy(total_cheese_sacrificed))
            to_chat(owner, span_revendanger(I18n.T("You please me, mortal. Do continue to send cheese, my feast still needs <b>[]</b> more to be magnificent...", 50 - total_cheese_sacrificed)));
        rune = null;
        times_completed++;
        set_new_area();
        if (times_completed == GRAND_RITUAL_RUNES_WARNING_POTENCY)
            to_chat(owner, span_warning(I18n.T("Your collected power is growing, but further rituals will alert your enemies to your position.")));
        if (times_completed == GRAND_RITUAL_IMMINENT_FINALE_POTENCY)
            to_chat(owner, span_warning(total_cheese_sacrificed >= 50
                ? I18n.T("You are overflowing with chaotic energies! Your next Grand Ritual will conjure a powerful artefact for your use, and grant you victory.")
                : I18n.T("You are overflowing with power! Your next Grand Ritual will allow you to choose a powerful effect, and grant you victory.")));
        if (times_completed == GRAND_RITUAL_FINALE_COUNT)
            SEND_SIGNAL(COMSIG_GRAND_RITUAL_FINAL_COMPLETE, Dm.list(this));
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:255
    public string get_pinpoint_text(turf destination, turf origin)
    {
        if (!Dm.truthy(destination?.z) || !Dm.truthy(origin?.z))
            return I18n.T("on another plane!");
        if (destination.z != origin.z)
        {
            if (!Dm.truthy(is_station_level(destination.z)))
                return I18n.T("something went wrong!");
            if (!Dm.truthy(is_station_level(origin.z)))
                return I18n.T("on station!");
            return origin.z > destination.z ? I18n.T("below you!") : I18n.T("above you!");
        }
        var direction = dir2text(get_dir(origin, destination));
        return get_dist(origin, destination) switch
        {
            <= 15 => I18n.T("very near, []!", direction),
            <= 31 => I18n.T("near, []!", direction),
            <= 127 => I18n.T("far, []!", direction),
            _ => I18n.T("very far!"),
        };
    }
}


public partial class obj_effect_temp_visual_wizard_rune : obj_effect_temp_visual
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:305
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        var siliconImage = Dm.image(icon: "icons/effects/eldritch.dmi", loc: this);
        siliconImage.@override = TRUE;
        add_alt_appearance(typeof(datum_atom_hud_alternate_appearance_basic_silicons), "wizard_rune", siliconImage);
        return result;
    }
}

public sealed partial class TgState
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:60
    internal Type[] datum_action_cooldown_grand_ritual__area_whitelist =
    [
        typeof(area_station_cargo),
        typeof(area_station_command),
        typeof(area_station_commons),
        typeof(area_station_construction),
        typeof(area_station_engineering),
        typeof(area_station_maintenance_disposal),
        typeof(area_station_maintenance_radshelter),
        typeof(area_station_maintenance_tram),
        typeof(area_station_medical),
        typeof(area_station_science),
        typeof(area_station_security),
        typeof(area_station_service),
    ];

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_ritual.dm:75
    internal Type[] datum_action_cooldown_grand_ritual__area_blacklist =
    [
        typeof(area_station_engineering_supermatter),
        typeof(area_station_engineering_transit_tube),
        typeof(area_station_science_ordnance_bomb),
        typeof(area_station_science_ordnance_burnchamber),
        typeof(area_station_science_ordnance_freezerchamber),
        typeof(area_station_science_server),
        typeof(area_station_security_prison_safe),
    ];
}

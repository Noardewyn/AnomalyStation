// Translated from tgstation (snapshot 1d99bd7f): code/modules/mining/equipment/mineral_scanner.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The file whole: the manual and automatic mining scanners, their pulse over the rock and the ore vents' ping.

/**********************Mining Scanners**********************/
// tg: code/modules/mining/equipment/mineral_scanner.dm:3
public partial class obj_item_mining_scanner : obj_item
{
    // tg: code/modules/mining/equipment/mineral_scanner.dm:19
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        if (user.client == null)
            return null;
        if (current_cooldown <= world.time)
        {
            current_cooldown = world.time + cooldown;
            mineral_scan_pulse(get_turf(user), scanner: this);
        }
        return null;
    }
}

//Debug item to identify all ore spread quickly
// tg: code/modules/mining/equipment/mineral_scanner.dm:29
public partial class obj_item_mining_scanner_admin : obj_item_mining_scanner
{
    // tg: code/modules/mining/equipment/mineral_scanner.dm:29
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        foreach (turf_closed_mineral rock in Dm.each<turf_closed_mineral>(world))
        {
            if (Dm.truthy(rock.scan_state))
            {
                mutable_appearance rock_overlay = mutable_appearance(rock.scan_icon, rock.scan_state, FLASH_LAYER, rock, ABOVE_LIGHTING_PLANE, appearance_flags: RESET_TRANSFORM) as mutable_appearance;
                rock.add_overlay(rock_overlay);
            }
        }
        qdel(this);
        return null;
    }
}

// tg: code/modules/mining/equipment/mineral_scanner.dm:37
public partial class obj_item_t_scanner_adv_mining_scanner : obj_item_t_scanner
{
    //get no effects from the t-ray scanner, which auto-shuts off.
    // tg: code/modules/mining/equipment/mineral_scanner.dm:54
    public override async DmTask cyborg_unequip(mob user = null) { }

    // tg: code/modules/mining/equipment/mineral_scanner.dm:69
    public override void scan()
    {
        if (current_cooldown <= world.time)
        {
            current_cooldown = world.time + cooldown;
            turf t = get_turf(this);
            mineral_scan_pulse(t, range, this);
        }
    }
}

// tg: code/modules/mining/equipment/mineral_scanner.dm:57
public partial class obj_item_t_scanner_adv_mining_scanner_cyborg : obj_item_t_scanner_adv_mining_scanner
{
    // tg: code/modules/mining/equipment/mineral_scanner.dm:57
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        toggle_on();
        return dot;
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/mining/equipment/mineral_scanner.dm:75
    public static void mineral_scan_pulse(turf start_turf = null, object range = null, obj_item scanner = null)
    {
        range ??= world.view;
        // A runtime in tg: world.view is the text "15x15" and RANGE_TURFS does arithmetic on it; its half width is what the pulse means.
        if (range is string view_text)
            range = (Dm.num((getviewsize(view_text))[1]) - 1) / 2;
        float vents_nearby = FALSE;
        float undiscovered = FALSE;
        float radar_volume = 30;

        foreach (obj_structure_ore_vent vent in Dm.each<obj_structure_ore_vent>(Builtins.range(range, start_turf)))
        {
            if (!Dm.truthy(vents_nearby) && (!Dm.truthy(vent.discovered) || !Dm.truthy(vent.tapped)))
            {
                vents_nearby = TRUE;
                // tg's own test: a discovered vent sets it, so the radar ping plays for a discovered, untapped vent
                if (Dm.truthy(vent.discovered))
                    undiscovered = TRUE;
            }
            float potential_volume = 80 - (Dm.num(get_dist(scanner, vent)) * 10);
            radar_volume = max(potential_volume, radar_volume);
            vent.add_mineral_overlays();
        }

        foreach (turf_closed_mineral mineral in Dm.each<turf_closed_mineral>(RANGE_TURFS(range, start_turf)))
        {
            if (Dm.truthy(mineral.scan_state))
                mineral.flash_scan();
        }

        if (Dm.truthy(vents_nearby) && scanner != null)
        {
            if (Dm.truthy(undiscovered))
            {
                playsound(scanner, Dm.resource("sound/machines/radar-ping.ogg"), radar_volume, FALSE);
                scanner.balloon_alert_to_viewers(I18n.T("ore vent nearby"));
            }
            else
                playsound(scanner, Dm.resource("sound/machines/sonar-ping.ogg"), radar_volume, FALSE);
            scanner.spasm_animation(1.5f * SECONDS);
        }
    }
}

// tg: code/modules/mining/equipment/mineral_scanner.dm:102
public partial class obj_effect_temp_visual_mining_overlay : obj_effect_temp_visual
{
    // tg: code/modules/mining/equipment/mineral_scanner.dm:113
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        animate(this, Dm.named("alpha", 0), Dm.named("time", duration), Dm.named("easing", easing_style));
        return dot;
    }
}

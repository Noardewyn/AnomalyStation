// Translated from tgstation (snapshot 1d99bd7f): code/game/turfs/closed/indestructible.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only the base type /turf/closed/indestructible (the toy wall) translated: its var overrides (W4.0 contracts,
// rules 10.2) and its procs (:11-23, package B, wave 4); the subtypes of indestructible.dm (:25-409) come with the map
// (M3). Gaps BR1 (D339): the dense rock's Initialize (:268); the domains' plastitanium windows (:225). CentCom's title screen
// turf (:61, its procs guarded for the missing SStitle) and the fake window (:200).

// tg: code/game/turfs/closed/indestructible.dm:1
[DmPath("/turf/closed/indestructible")]
public partial class turf_closed_indestructible : turf_closed
{
    // tg: code/game/turfs/closed/indestructible.dm:2-8
    public turf_closed_indestructible()
    {
        name = "wall";
        desc = "Effectively impervious to conventional methods of destruction.";
        icon = Dm.resource("icons/turf/walls.dmi");
        explosive_resistance = 50;
        rust_resistance = RUST_RESISTANCE_ABSOLUTE;
        turf_flags = Dm.bitor(IS_SOLID, NO_RUST);
        baseturfs = typeof(turf_open_indestructible_plating);
    }

    // tg: code/game/turfs/closed/indestructible.dm:11  TerraformTurf(path, new_baseturf, flags, defer_change, ignore_air):
    // not declared, its root /turf/proc/TerraformTurf (game/turfs/change_turf.dm) is translated with ChangeTurf (M3, M5).
    // tg: code/game/turfs/closed/indestructible.dm:14
    [DmParams("acidpwr", "acid_volume", "acid_id")]
    public override async DmTask<object> acid_act(object acidpwr = null, object acid_volume = null, params object[] __extra)
    {
        return FALSE;
    }

    // tg: code/game/turfs/closed/indestructible.dm:17
    public override async DmTask<object> Melt()
    {
        to_be_destroyed = FALSE;
        return this;
    }

    // tg: code/game/turfs/closed/indestructible.dm:21  singularity_act(): not declared yet, translated with the singularity
    // (M5x slice 5, D149; its /atom root is declared, M5x slice 1).
}

// tg: code/game/turfs/closed/indestructible.dm:21 (interleaved types, rules 1.9; M5x slice 5)
public partial class turf_closed_indestructible : turf_closed
{
    // tg: code/game/turfs/closed/indestructible.dm:21
    public override async DmTask<object> singularity_act()
    {
        return null;
    }
}

// Gaps BR1 (D339): the dense rock of the virtual domains (grasslands hunt) draws its large wall overlay
// tg: code/game/turfs/closed/indestructible.dm:246
public partial class turf_closed_indestructible_rock : turf_closed_indestructible
{
    // tg: code/game/turfs/closed/indestructible.dm:268
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        add_large_wall_overlay(Dm.resource("icons/turf/mining.dmi"), wall_icon_state);
        return dot;
    }
}

// The plastitanium windows of the virtual domains (the abductor ship): a grille and plating drawn under the glass
// tg: code/game/turfs/closed/indestructible.dm:215
public partial class turf_closed_indestructible_opsglass : turf_closed_indestructible
{
    // tg: code/game/turfs/closed/indestructible.dm:225
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Dm.append(underlays, mutable_appearance(Dm.resource("icons/obj/structures.dmi"), "grille", layer - 0.01f, this));
        Dm.append(underlays, mutable_appearance(Dm.resource("icons/turf/floors.dmi"), "plating", layer - 0.02f, this));
        return dot;
    }
}

// Lavaland L1 (D304): the necropolis walls of the boss arenas show basalt where they meet the floor
// tg: code/game/turfs/closed/indestructible.dm:329
public partial class turf_closed_indestructible_riveted_boss : turf_closed_indestructible_riveted
{
    // tg: code/game/turfs/closed/indestructible.dm:347
    public override object get_smooth_underlay_icon(mutable_appearance underlay_appearance = null, turf asking_turf = null, object adjacency_dir = null)
    {
        underlay_appearance.icon = Dm.resource("icons/turf/floors.dmi");
        underlay_appearance.icon_state = "basalt";
        return TRUE;
    }
}

// tg: code/game/turfs/closed/indestructible.dm:305  (Lavaland's gluttony ruin)
public partial class turf_closed_indestructible_necropolis : turf_closed_indestructible
{
    // tg: code/game/turfs/closed/indestructible.dm:312
    public override object get_smooth_underlay_icon(mutable_appearance underlay_appearance = null, turf asking_turf = null, object adjacency_dir = null)
    {
        underlay_appearance.icon = Dm.resource("icons/turf/floors.dmi");
        underlay_appearance.icon_state = "necro1";
        return TRUE;
    }
}

// tg: code/game/turfs/closed/indestructible.dm:352  (the hierophant's arena)
public partial class turf_closed_indestructible_riveted_hierophant : turf_closed_indestructible_riveted
{
    // tg: code/game/turfs/closed/indestructible.dm:361
    public override object set_smoothed_icon_state(object new_junction = null)
    {
        object dot = base.set_smoothed_icon_state(new_junction);
        update_appearance(UPDATE_OVERLAYS);
        return dot;
    }

    // tg: code/game/turfs/closed/indestructible.dm:365
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);
        // . += emissive_appearance('icons/turf/walls/hierophant_wall_e.dmi', icon_state, src): the runes' glow on the emissive plane
        // (DEVIATION DV12)
        return dot;
    }
}

// tg: code/game/turfs/closed/indestructible.dm:61
public partial class turf_closed_indestructible_splashscreen : turf_closed_indestructible
{
    // The New() that INITIALIZE_IMMEDIATE(/turf/closed/indestructible/splashscreen) defines (__DEFINES/subsystems.dm:96; inline, rules 11.1 (c), (d))
    // tg: code/game/turfs/closed/indestructible.dm:70
    [DmParams("loc")]
    public override async DmTask New(params object[] __extra)
    {
        object loc = Dm.arg(__extra, 0);
        await base.New(Dm.forward(__extra, loc));
        if (!Dm.truthy(Dm.bitand(flags_1, INITIALIZED_1)))
        {
            float previous_initialized_value = SSatoms.initialized;
            SSatoms.initialized = INITIALIZATION_INNEW_MAPLOAD;
            DmList args = Dm.args(Dm.forward(__extra, loc));
            args[1] = TRUE;
            SSatoms.InitAtom(this, FALSE, args);
            SSatoms.initialized = previous_initialized_value;
        }
    }

    // tg: code/game/turfs/closed/indestructible.dm:72
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        // GAP(lead): SStitle (controllers/subsystem/title.dm) is not declared: the port's lobby draws its own title screen
        // (modules/lobby_menu), so it reads as null (a stand-in local, rules 2.5) and the splash keeps its blank icon.
        datum_controller_subsystem_title SStitle__gap = null;
        if (SStitle__gap == null)
            return dot;
        SStitle__gap.splash_turf = this;
        if (Dm.truthy(SStitle__gap.icon))
        {
            icon = SStitle__gap.icon;
            handle_generic_titlescreen_sizes();
        }
        return dot;
    }

    ///helper proc that will center the screen if the icon is changed to a generic width, to make admins have to fudge around with pixel_x less. returns null
    // tg: code/game/turfs/closed/indestructible.dm:80
    public virtual void handle_generic_titlescreen_sizes()
    {
        datum_controller_subsystem_title SStitle__gap = null; // GAP(lead): SStitle is not declared (Initialize, above)
        if (SStitle__gap == null)
            return;
        var size_check = Dm.icon(SStitle__gap.icon, icon_state);
        float width = size_check.Width();
        if (width == 480) // 480x480 is nonwidescreen
            pixel_x = 0;
        else if (width == 608) // 608x480 is widescreen
            pixel_x = -64;
    }

    // tg: code/game/turfs/closed/indestructible.dm:88
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        object dot = await base.vv_edit_var(var_name, var_value);
        datum_controller_subsystem_title SStitle__gap = null; // GAP(lead): SStitle is not declared (Initialize, above)
        if (Dm.truthy(dot) && SStitle__gap != null)
        {
            if (Dm.eq(var_name, nameof(icon)))
            {
                SStitle__gap.icon = icon as Anomaly.Core.DmShim.icon;
                handle_generic_titlescreen_sizes();
            }
        }
        return dot;
    }

    // tg: code/game/turfs/closed/indestructible.dm:96
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        desc = pick(strings(SPLASH_FILE, "splashes") as DmList) as string;
        return await base.examine(user, __extra);
    }
}

// tg: code/game/turfs/closed/indestructible.dm:200
public partial class turf_closed_indestructible_fakeglass : turf_closed_indestructible
{
    // tg: code/game/turfs/closed/indestructible.dm:209
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Dm.append(underlays, mutable_appearance(Dm.resource("icons/obj/structures.dmi"), "grille", layer - 0.01f, this)); //add a grille underlay
        Dm.append(underlays, mutable_appearance(Dm.resource("icons/turf/floors.dmi"), "plating", layer - 0.02f, this)); //add the plating underlay, below the grille
        return dot;
    }
}

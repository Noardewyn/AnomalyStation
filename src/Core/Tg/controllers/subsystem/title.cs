// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/title.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the round's title screen, picked from the server's config/title_screens/images/ (the server mounts that folder
// of its config folder; a PNG becomes a runtime image the clients are sent) or tg's default title. The lobby draws it as its
// background, the splash screens and the splash turf show it. The var block is generated.

// tg: code/controllers/subsystem/title.dm:1 SUBSYSTEM_DEF(title)
public partial class datum_controller_subsystem_title : datum_controller_subsystem
{
    // The New() that SUBSYSTEM_DEF(title) defines (__DEFINES/MC.dm), with NEW_SS_GLOBAL(SStitle) (__DEFINES/MC.dm:29) expanded inline.
    // tg: code/controllers/subsystem/title.dm:1
    public override async DmTask New(params object[] __extra)
    {
        if (SStitle != this)
        {
            if (SStitle is datum_controller_subsystem_title)
            {
                Recover();
                qdel(SStitle);
            }
            SStitle = this;
        }
        PreInit();
    }

    // tg: code/controllers/subsystem/title.dm:10
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        if (Dm.truthy(file_path) && Dm.truthy(icon))
            return SS_INIT_SUCCESS;

        if (Dm.truthy(fexists("data/previous_title.dat")))
        {
            object previous_path = file2text("data/previous_title.dat");
            if (istext(previous_path))
                previous_icon = Dm.icon(previous_icon); // tg's own: an icon of previous_icon (null here), not of previous_path
        }
        fdel("data/previous_title.dat");

        DmList provisional_title_screens = flist(Dm.text("[]/title_screens/images/", config.directory));
        DmList title_screens = Dm.list();
        bool use_rare_screens = prob(1);

        foreach (object S in Dm.each(provisional_title_screens))
        {
            DmList L = splittext(S, "+");
            if ((L.len == 1 && (!Dm.eq(L[1], "exclude") && !Dm.eq(L[1], "blank.png")))
                || (L.len > 1 && ((use_rare_screens && LOWER_TEXT(L[1]) == "rare") || (LOWER_TEXT(L[1]) == LOWER_TEXT(SSmapping.current_map.map_name)))))
                Dm.append(ref title_screens, S);
        }

        if (Dm.truthy(length(title_screens)))
            file_path = Dm.text("[]/title_screens/images/[]", config.directory, pick(title_screens));

        if (!Dm.truthy(file_path))
            file_path = "icons/runtime/default_title.dmi";

        // ASSERT(fexists(file_path)): DEVIATION(DV1342), the server holds no tg icon file (D104), so only a config title is checked; tg's
        // default title is the client's
        if (!Dm.eq(file_path, "icons/runtime/default_title.dmi") && !Dm.truthy(fexists(file_path)))
            throw CRASH("assertion failed: fexists(file_path)");

        icon = Dm.icon(fcopy_rsc(file_path));

        if (splash_turf != null)
        {
            splash_turf.icon = icon;
            splash_turf.handle_generic_titlescreen_sizes();
        }

        return SS_INIT_SUCCESS;
    }

    // tg: code/controllers/subsystem/title.dm:44
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        object dot = await base.vv_edit_var(var_name, var_value);
        if (Dm.truthy(dot))
        {
            if (Dm.eq(var_name, nameof(icon)))
            {
                if (splash_turf != null)
                    splash_turf.icon = icon;
            }
        }
        return dot;
    }

    // tg: code/controllers/subsystem/title.dm:52
    public override async DmTask Shutdown()
    {
        if (Dm.truthy(file_path))
            text2file(file_path, "data/previous_title.dat"); // var/F = file("data/previous_title.dat"); WRITE_FILE(F, file_path)

        foreach (object thing in Dm.each(GLOB.clients))
        {
            if (!Dm.truthy(thing))
                continue;
            atom_movable_screen_splash S = Dm.@new<atom_movable_screen_splash>(null, null, thing, FALSE);
            S.fade(FALSE, FALSE);
        }
    }

    // tg: code/controllers/subsystem/title.dm:64
    public override void Recover()
    {
        icon = SStitle.icon;
        splash_turf = SStitle.splash_turf;
        file_path = SStitle.file_path;
        previous_icon = SStitle.previous_icon;
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/title.dm:1  SUBSYSTEM_DEF(title): GLOBAL_REAL(SStitle, /datum/controller/subsystem/title)
    internal datum_controller_subsystem_title SStitle;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_title SStitle => ref TgState.Current.SStitle;

    /// <summary>
    /// The resource path of the round's title screen as the client names an icon file: a runtime image's <c>rsc/</c> path for a
    /// config title, tg's default title's path, or tg's default title while SStitle has not picked one (a world without it).
    /// </summary>
    public static string title_screen_path()
    {
        object file = SStitle?.icon?.dm_file;
        return (file as DmResource)?.Path ?? file as string ?? "icons/runtime/default_title.dmi";
    }
}

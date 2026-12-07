// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/basic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

// tg: code/modules/buildmode/submodes/basic.dm:2
public partial class datum_buildmode_mode_basic : datum_buildmode_mode
{
    // tg: code/modules/buildmode/submodes/basic.dm:5
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Left Mouse Button\n[] -> Right Mouse Button\n[] -> Left Mouse Button + Ctrl\n[] -> Left Mouse Button + Alt \n\nUse the button in the upper left corner to change the direction of built objects.",
                span_bold(I18n.T("Construct / Upgrade")), span_bold(I18n.T("Deconstruct / Delete / Downgrade")), span_bold(I18n.T("R-Window")), span_bold(I18n.T("Airlock"))))));
    }

    // tg: code/modules/buildmode/submodes/basic.dm:15
    public override async DmTask<object> handle_click(client c = null, object @params = null, object @object = null)
    {
        DmList modifiers = params2list(@params);

        object left_click = LAZYACCESS(modifiers, LEFT_CLICK);
        object right_click = LAZYACCESS(modifiers, RIGHT_CLICK);
        object alt_click = LAZYACCESS(modifiers, ALT_CLICK);
        object ctrl_click = LAZYACCESS(modifiers, CTRL_CLICK);

        if (istype(@object, typeof(turf)) && Dm.truthy(left_click) && !Dm.truthy(alt_click) && !Dm.truthy(ctrl_click))
        {
            var clicked_turf = (turf)@object;
            if (isplatingturf(@object))
                await clicked_turf.place_on_top(typeof(turf_open_floor_iron), flags: CHANGETURF_INHERIT_AIR);
            else if (isfloorturf(@object))
                await clicked_turf.place_on_top(typeof(turf_closed_wall));
            else if (iswallturf(@object))
                await clicked_turf.place_on_top(typeof(turf_closed_wall_r_wall));
            else
                await clicked_turf.place_on_top(typeof(turf_open_floor_plating), flags: CHANGETURF_INHERIT_AIR); // Gotta do something
            log_admin(Dm.text("Build Mode: [] built [] at []", key_name(c), clicked_turf, AREACOORD(clicked_turf)));
            return null;
        }
        else if (Dm.truthy(right_click))
        {
            log_admin(Dm.text("Build Mode: [] deleted [] at []", key_name(c), @object, AREACOORD(@object as atom)));
            if (isturf(@object))
            {
                var T = (turf)@object;
                await T.ScrapeAway(flags: CHANGETURF_INHERIT_AIR);
            }
            else if (isobj(@object))
                qdel(@object);
            return null;
        }
        else if (istype(@object, typeof(turf)) && Dm.truthy(alt_click) && Dm.truthy(left_click))
        {
            log_admin(Dm.text("Build Mode: [] built an airlock at []", key_name(c), AREACOORD(@object as atom)));
            await Dm.new_async<obj_machinery_door_airlock>(get_turf(@object));
        }
        else if (istype(@object, typeof(turf)) && Dm.truthy(ctrl_click) && Dm.truthy(left_click))
        {
            obj_structure_window_reinforced window;
            if (Dm.@in(BM.build_dir, GLOB.diagonals))
                window = await Dm.new_async<obj_structure_window_reinforced_fulltile>(get_turf(@object));
            else
            {
                window = await Dm.new_async<obj_structure_window_reinforced>(get_turf(@object));
                if (bm_gone())
                    return null;
                await window.setDir(BM.build_dir);
            }
            log_admin(Dm.text("Build Mode: [] built a window at []", key_name(c), AREACOORD(@object as atom)));
        }
        return null;
    }
}

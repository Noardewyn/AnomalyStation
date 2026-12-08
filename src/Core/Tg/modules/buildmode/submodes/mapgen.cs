// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/mapgen.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The generators that are not translated (every one of procedural_mapping's mapGenerators/ but the cave generator) are left out of
// the list, and with them the reload_station_map check of tg's click (GLOB.reloading_map, a generator that is not translated).
// DEVIATION(DV1041): the region is held to BUILDMODE_REGION_MAX tiles.

// tg: code/modules/buildmode/submodes/mapgen.dm:1
public partial class datum_buildmode_mode_mapgen : datum_buildmode_mode
{
    // tg: code/modules/buildmode/submodes/mapgen.dm:8
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Left Mouse Button on turf/obj/mob\n[] -> Right Mouse Button on buildmode button", span_bold(I18n.T("Select corner")), span_bold(I18n.T("Select generator"))))));
    }

    // tg: code/modules/buildmode/submodes/mapgen.dm:14
    public override async DmTask change_settings(client c = null)
    {
        DmList gen_paths = subtypesof(typeof(datum_map_generator));
        DmList options = Dm.list();
        foreach (Type path in Dm.each<Type>(gen_paths))
        {
            if (Attribute.IsDefined(path, typeof(DmGeneratedOnlyAttribute), inherit: false))
            {
                Dm.Deferred("code/modules/buildmode/submodes/mapgen.dm:16", "mapgen: the map generators of mapGenerators/ are not translated (left out of the list)");
                continue;
            }
            options[Dm.str(Dm.initial(path, (datum_map_generator MP) => MP.buildmode_name))] = path;
        }
        object type = await tgui_input_list(c, I18n.T("Select Generator Type"), I18n.T("Type"), options);
        if (!Dm.truthy(type) || bm_gone())
            return;

        generator_path = options[type];
        deselect_region();
    }

    // tg: code/modules/buildmode/submodes/mapgen.dm:27
    public override async DmTask<object> handle_click(client c = null, object @params = null, object @object = null)
    {
        if (generator_path == null)
        {
            to_chat(c, span_warning(I18n.T("Select generator type first.")));
            deselect_region();
            return null;
        }
        return await base.handle_click(c, @params, @object);
    }

    // tg: code/modules/buildmode/submodes/mapgen.dm:34
    public override async DmTask handle_selected_area(client c = null, object @params = null)
    {
        DmList modifiers = params2list(@params);

        if (Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK)))
        {
            if (!region_allowed(c))
                return;
            var G = await Dm.new_async((Type)generator_path) as datum_map_generator;
            if (bm_stale())
                return;
            G.defineRegion(cornerA, cornerB, 1);
            highlight_region(G.map);
            object confirm = await tgui_alert(usr, I18n.T("Are you sure you want to run the map generator?"), I18n.T("Run generator"), Dm.list("Yes", "No"));
            if (bm_stale())
                return;
            if (Dm.eq(confirm, "Yes"))
                G.generate();
            log_admin(Dm.text("Build Mode: [] ran the map generator '[]' in the region from [] to []", key_name(c), G.buildmode_name, AREACOORD(cornerA), AREACOORD(cornerB)));
        }
    }
}

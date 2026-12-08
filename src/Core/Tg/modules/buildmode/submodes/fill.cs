// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/fill.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1041): the typed path must be a buildable atom type, and the region is held to BUILDMODE_REGION_MAX tiles
// (tg only asks for a confirmation above 150, FILL_WARNING_MIN); both the fill and its deletion refuse a larger one.

// tg: code/modules/buildmode/submodes/fill.dm:4
public partial class datum_buildmode_mode_fill : datum_buildmode_mode
{
    // tg: code/modules/buildmode/submodes/fill.dm:1
    private const int FILL_WARNING_MIN = 150;

    // tg: code/modules/buildmode/submodes/fill.dm:10
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Left Mouse Button on turf/obj/mob\n[] -> Left Mouse Button + Alt on turf/obj/mob\n[] -> Right Mouse Button on buildmode button",
                span_bold(I18n.T("Select corner")), span_bold(I18n.T("Delete region")), span_bold(I18n.T("Select object type"))))));
    }

    // tg: code/modules/buildmode/submodes/fill.dm:17
    public override async DmTask change_settings(client c = null)
    {
        object target_path = await tgui_input_text(c, I18n.T("Enter typepath:"), I18n.T("Typepath"), "/obj/structure/closet");
        if (target_path == null || bm_gone())
            return;
        objholder = text2path(Dm.str(target_path));
        if (!ispath(objholder))
        {
            objholder = await pick_closest_path(target_path);
            if (bm_gone())
                return;
            if (objholder == null)
            {
                await tgui_alert(usr, I18n.T("No path has been selected."));
                return;
            }
        }
        if (ispath(objholder, typeof(area)))
        {
            objholder = null;
            await tgui_alert(usr, I18n.T("Area paths are not supported for this mode, use the area edit mode instead."));
            return;
        }
        if (!buildable_type(objholder))
        {
            objholder = null;
            await tgui_alert(usr, I18n.T("That path is not allowed."));
            return;
        }
        if (bm_gone())
            return;
        BM.preview_selected_item((Type)objholder);
        deselect_region();
    }

    // tg: code/modules/buildmode/submodes/fill.dm:33
    public override async DmTask<object> handle_click(client c = null, object @params = null, object @object = null)
    {
        if (objholder == null)
        {
            to_chat(c, span_warning(I18n.T("Select an object type first.")));
            deselect_region();
            return null;
        }
        return await base.handle_click(c, @params, @object);
    }

    // tg: code/modules/buildmode/submodes/fill.dm:40
    public override async DmTask handle_selected_area(client c = null, object @params = null)
    {
        DmList modifiers = params2list(@params);

        if (Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK))) //rectangular
        {
            if (!region_allowed(c))
                return;
            if (Dm.truthy(LAZYACCESS(modifiers, ALT_CLICK)))
            {
                DmList deletion_area = block(get_turf(cornerA), get_turf(cornerB));
                foreach (turf T in Dm.each_cast<turf>(deletion_area))
                {
                    foreach (atom_movable AM in Dm.each_cast<atom_movable>(T.contents).ToList())
                        qdel(AM);
                    // extreme haircut
                    await T.ScrapeAway(INFINITY, CHANGETURF_DEFER_CHANGE);
                }
                foreach (turf T in Dm.each_cast<turf>(deletion_area))
                    ((turf)turf.dm_identity(T)).AfterChange(); // TURF-IDENTITY: tg's T names the cell, whose turf ScrapeAway replaced
                if (bm_gone())
                    return;
                log_admin(Dm.text("Build Mode: [] deleted turfs from [] through []", key_name(c), AREACOORD(cornerA), AREACOORD(cornerB)));
                // if there's an analogous proc for this on tg lmk
                // empty_region(block(get_turf(cornerA),get_turf(cornerB)))
            }
            else
            {
                float selection_size = abs(cornerA.x - cornerB.x) * abs(cornerA.y - cornerB.y);

                if (selection_size > FILL_WARNING_MIN) // Confirm fill if the number of tiles in the selection is greater than FILL_WARNING_MIN
                {
                    object choice = await tgui_alert(usr, I18n.T("Your selected area is [] tiles! Continue?", selection_size), I18n.T("Large Fill Confirmation"), Dm.list("Yes", "No"));
                    if (!Dm.eq(choice, "Yes") || bm_stale())
                        return;
                }

                foreach (turf cell in Dm.each_cast<turf>(block(get_turf(cornerA), get_turf(cornerB))))
                {
                    if (ispath(objholder, typeof(turf)))
                    {
                        turf T = await cell.ChangeTurf(objholder) as turf;
                        if (bm_gone())
                            return;
                        await T.setDir(BM.build_dir);
                    }
                    else if (ispath(objholder, typeof(obj_effect_turf_decal)))
                    {
                        var decal = (Type)objholder;
                        await cell.AddElement(typeof(datum_element_decal), Dm.initial(decal, (atom p) => p.icon), Dm.initial(decal, (atom p) => p.icon_state), BM.build_dir, null, null,
                            Dm.initial(decal, (atom p) => p.alpha), Dm.initial(decal, (atom p) => p.color), null, FALSE, null);
                        if (bm_gone())
                            return;
                    }
                    else
                    {
                        var A = await Dm.new_async((Type)objholder, cell) as atom;
                        if (bm_gone())
                            return;
                        await A.setDir(BM.build_dir);
                    }
                }
                log_admin(Dm.text("Build Mode: [] with path [], filled the region from [] through []", key_name(c), objholder, AREACOORD(cornerA), AREACOORD(cornerB)));
            }
        }
    }
}

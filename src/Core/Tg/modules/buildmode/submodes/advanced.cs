// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/advanced.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1041): the typed path must be a buildable atom type (buildable_type): tg takes any typepath text and `new`s it, which
// a path of a datum or a type that is only a stand-in would throw on.

// tg: code/modules/buildmode/submodes/advanced.dm:1
public partial class datum_buildmode_mode_advanced : datum_buildmode_mode
{
    // tg: code/modules/buildmode/submodes/advanced.dm:4
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Right Mouse Button on buildmode button\n[] -> Left Mouse Button + Alt on turf/obj\n[] -> Left Mouse Button on turf/obj\n[] -> Right Mouse Button\n\nUse the button in the upper left corner to change the direction of built objects.",
                span_bold(I18n.T("Set object type")), span_bold(I18n.T("Copy object type")), span_bold(I18n.T("Place objects")), span_bold(I18n.T("Delete objects"))))));
    }

    // tg: code/modules/buildmode/submodes/advanced.dm:14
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
                await tgui_alert(usr, I18n.T("No path was selected"));
                return;
            }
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
    }

    // tg: code/modules/buildmode/submodes/advanced.dm:28
    public override async DmTask<object> handle_click(client c = null, object @params = null, object @object = null)
    {
        DmList modifiers = params2list(@params);
        object left_click = LAZYACCESS(modifiers, LEFT_CLICK);
        object right_click = LAZYACCESS(modifiers, RIGHT_CLICK);
        object alt_click = LAZYACCESS(modifiers, ALT_CLICK);

        if (Dm.truthy(left_click) && Dm.truthy(alt_click))
        {
            if (istype(@object, typeof(turf)) || isobj(@object) || istype(@object, typeof(mob)))
            {
                var picked = (atom)@object;
                if (!buildable_type(picked.GetType()))
                {
                    to_chat(c, span_notice(I18n.T("[] is not something that can be built.", Dm.initial(picked, (atom p) => p.name))));
                    return null;
                }
                objholder = picked.GetType();
                to_chat(c, span_notice(I18n.T("[] ([]) selected.", Dm.initial(picked, (atom p) => p.name), picked.type)));
                BM.preview_selected_item((Type)objholder);
            }
            else
                to_chat(c, span_notice(I18n.T("[] is not a turf, object, or mob! Please select again.", Dm.initial(@object as atom, (atom p) => p.name))));
        }
        else if (Dm.truthy(left_click))
        {
            if (ispath(objholder, typeof(turf)))
            {
                turf T = get_turf(@object);
                log_admin(Dm.text("Build Mode: [] modified [] in [] to []", key_name(c), T, AREACOORD(@object as atom), objholder));
                T = await T.ChangeTurf(objholder) as turf;
                if (bm_gone())
                    return null;
                await T.setDir(BM.build_dir);
            }
            else if (ispath(objholder, typeof(obj_effect_turf_decal)))
            {
                turf T = get_turf(@object);
                var decal = (Type)objholder;
                await T.AddElement(typeof(datum_element_decal), Dm.initial(decal, (atom p) => p.icon), Dm.initial(decal, (atom p) => p.icon_state), BM.build_dir, null, null,
                    Dm.initial(decal, (atom p) => p.alpha), Dm.initial(decal, (atom p) => p.color), null, FALSE, null);
                if (bm_gone())
                    return null;
                log_admin(Dm.text("Build Mode: [] in [] added a [] decal with dir [] to []", key_name(c), AREACOORD(@object as atom), Dm.initial(decal, (atom p) => p.name), BM.build_dir, T));
            }
            else if (objholder != null)
            {
                var A = await Dm.new_async((Type)objholder, get_turf(@object)) as atom;
                if (bm_gone())
                    return null;
                await A.setDir(BM.build_dir);
                log_admin(Dm.text("Build Mode: [] modified []'s [] dir to []", key_name(c), A, COORD(A), BM.build_dir));
            }
            else
                to_chat(c, span_warning(I18n.T("Select object type first.")));
        }
        else if (Dm.truthy(right_click))
        {
            if (isobj(@object))
            {
                log_admin(Dm.text("Build Mode: [] deleted [] at []", key_name(c), @object, AREACOORD(@object as atom)));
                qdel(@object);
            }
        }
        return null;
    }
}

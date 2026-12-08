// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/map_template_loadverb.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Map Template - Place whole. Map Template - Upload is deferred: it takes a .dmm file from the admin's computer and the port's maps are
// converted ahead of time, so there is no safe path for a map the client sends (a file from outside is never loaded into the world).
// DEVIATION(DV1044): the green preview shows at most BUILDMODE_PREVIEW_MAX tiles; the template is picked from the server's own list and
// the admin's right is checked again after each prompt.

// tg: code/modules/admin/verbs/map_template_loadverb.dm:1  ADMIN_VERB(map_template_load, R_DEBUG, "Map Template - Place", ...)
public partial class datum_admin_verb_map_template_load : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object map = await tgui_input_list(user, "Choose a Map Template to place at your CURRENT LOCATION", "Place Map Template", sort_list(SSmapping.map_templates) as DmList);
        if (!Dm.truthy(map))
            return;
        var template = SSmapping.map_templates[map] as datum_map_template;
        if (template == null || !AdminVerbGuard.still_allowed(user, R_DEBUG))
            return;

        var T = get_turf(user.mob) as turf;
        if (T == null)
            return;

        object center;
        object centeralert = await tgui_alert(user, "Center Template.", "Template Centering", Dm.list("Yes", "No"));
        switch (Dm.str(centeralert))
        {
            case "Yes":
                center = TRUE;
                break;
            case "No":
                center = FALSE;
                break;
            default:
                return;
        }
        if (!AdminVerbGuard.still_allowed(user, R_DEBUG))
            return;

        DmList preview = Dm.list();
        foreach (turf place_on in Dm.each<turf>(template.get_affected_turfs(T, centered: center)))
        {
            if (preview.len >= datum_buildmode_mode.BUILDMODE_PREVIEW_MAX)
                break;
            image item = image(Dm.resource("icons/turf/overlays.dmi"), place_on, "greenOverlay");
            SET_PLANE(item, ABOVE_LIGHTING_PLANE, place_on);
            Dm.append(ref preview, item);
        }
        Dm.combine(user.images, preview);
        try
        {
            object confirm = await tgui_alert(user, "Confirm location.", "Template Confirm", Dm.list("Yes", "No"));
            if (Dm.eq(confirm, "Yes") && AdminVerbGuard.still_allowed(user, R_DEBUG))
            {
                if (Dm.truthy(await template.load(T, centered: center)))
                {
                    object affected = template.get_affected_turfs(T, centered: center);
                    foreach (object AT in Dm.each(affected))
                    {
                        foreach (obj_docking_port_mobile P in Dm.each<obj_docking_port_mobile>(((turf)AT).contents))
                        {
                            await template.post_load(P);
                            break;
                        }
                    }

                    message_admins(span_adminnotice(Dm.text("[] has placed a map template ([]) at []", key_name_admin(user), template.name, ADMIN_COORDJMP(T))));
                }
                else
                    to_chat(user, "Failed to place map", confidential: TRUE);
            }
        }
        finally
        {
            Dm.remove(user.images, preview);
        }
    }
}

// tg: code/modules/admin/verbs/map_template_loadverb.dm:41  ADMIN_VERB(map_template_upload, R_DEBUG, "Map Template - Upload", ...)
public partial class datum_admin_verb_map_template_upload : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        Dm.Deferred("code/modules/admin/verbs/map_template_loadverb.dm:41", "map_template_upload: a .dmm file picked on the admin's computer; the port loads only its own converted maps, never a client's file");
        to_chat(user, span_warning("Map Template - Upload is not available: the game loads only the maps it ships with, not a file from an admin's computer. Place one of the shipped templates with Map Template - Place."), confidential: TRUE);
        await DmTask.CompletedTask;
    }
}

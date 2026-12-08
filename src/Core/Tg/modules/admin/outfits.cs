// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/outfits.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the admins' custom outfits (the Outfit Manager and Editor, Select Equipment). Saving an outfit to a file and loading
// one from a file are not BYOND's file transfer here (DV1032): the load takes the json text pasted into a prompt, the save is deferred
// (datum_outfit.save_to_file).

public partial class datum_controller_global_vars
{
    ///Admin created outfits
    // tg: code/modules/admin/outfits.dm:1  GLOBAL_LIST_EMPTY(custom_outfits)
    public DmList custom_outfits;

    // tg: code/modules/admin/outfits.dm:1  (GLOBAL_MANAGED(custom_outfits, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalcustom_outfits()
    {
        custom_outfits = Dm.list();
        Dm.append(ref gvars_datum_init_order, "custom_outfits");
    }
}

public partial class datum_admins
{
    // tg: code/modules/admin/outfits.dm:4
    public virtual void save_outfit(mob admin = null, datum_outfit O = null)
    {
        O.save_to_file(admin);
        SStgui.update_user_uis(admin);
    }

    // tg: code/modules/admin/outfits.dm:8
    public virtual void delete_outfit(mob admin = null, datum_outfit O = null)
    {
        Dm.remove(GLOB.custom_outfits, O);
        qdel(O);
        to_chat(admin, span_notice("Outfit deleted."));
        SStgui.update_user_uis(admin);
    }

    // tg: code/modules/admin/outfits.dm:14
    public virtual async DmTask load_outfit(mob admin = null)
    {
        // DEVIATION: input("Pick outfit json file:") as null|file is a file upload from the admin's computer; the client has none, so the
        // outfit's json text is pasted into a prompt instead
        object filedata = await tgui_input_text(admin, "Paste the outfit's json text:", "Load outfit", multiline: TRUE, encode: FALSE);
        if (!Dm.truthy(filedata))
            return;
        DmList json = null;
        try
        {
            json = json_decode(filedata) as DmList;
        }
        catch (Exception)
        {
            json = null;
        }
        if (!Dm.truthy(json))
        {
            to_chat(admin, span_warning("JSON decode error."));
            return;
        }
        Type otype = json["outfit_type"] is string otype_text ? text2path(otype_text) : null;
        if (!ispath(otype, typeof(datum_outfit)))
        {
            to_chat(admin, span_warning("Malformed/Outdated file."));
            return;
        }
        var O = Dm.@new(otype) as datum_outfit;
        if (!Dm.truthy(O.load_from(json)))
        {
            to_chat(admin, span_warning("Malformed/Outdated file."));
            return;
        }
        Dm.append(ref GLOB.custom_outfits, O);
        SStgui.update_user_uis(admin);
    }
}

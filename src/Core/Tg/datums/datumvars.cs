// Translated from tgstation (snapshot 1d99bd7f): code/datums/datumvars.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. VV's HTML is data for the client's View Variables window (DV912):
// vv_get_var returns a row, VV_DROPDOWN_OPTION adds a (href key, name) pair.

public partial class datum_controller_global_vars
{
    /// Items in this list will not show up in VV
    // tg: code/datums/datumvars.dm:4  GLOBAL_LIST_INIT(vv_var_blacklist, list(...))
    public DmList vv_var_blacklist;

    // tg: code/datums/datumvars.dm:4  (GLOBAL_MANAGED(vv_var_blacklist, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalvv_var_blacklist()
    {
        vv_var_blacklist = Dm.list(
            Dm.kv("faction", TRUE));
        Dm.append(ref gvars_datum_init_order, "vv_var_blacklist");
    }
}

public partial class datum
{
    // tg: code/datums/datumvars.dm:7
    public virtual object can_vv_get(object var_name = null)
    {
        if (Dm.eq(var_name, "vars"))
            return FALSE;
        if (Dm.@in(var_name, GLOB.vv_var_blacklist))
            return FALSE;
        return TRUE;
    }

    /// Called when a var is edited with the new value to change to
    // tg: code/datums/datumvars.dm:15
    public virtual async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        if (Dm.eq(var_name, "vars"))
            return FALSE;
        Dm.set_var(this, Dm.str(var_name), var_value); // vars[var_name] = var_value
        datum_flags = Dm.bitor(datum_flags, DF_VAR_EDITED);
        return TRUE;
    }

    // tg: code/datums/datumvars.dm:22
    public virtual object vv_get_var(object var_name = null)
    {
        switch (var_name)
        {
            case "vars":
                return debug_variable(var_name, Dm.list(), 0, this);
        }
        return debug_variable(var_name, Dm.get_var(this, Dm.str(var_name)), 0, this);
    }

    // tg: code/datums/datumvars.dm:1
    public virtual object CanProcCall(object procname = null) => TRUE;

    // tg: code/datums/datumvars.dm:28
    public virtual object can_vv_mark() => TRUE;

    /**
     * Gets all the dropdown options in the vv menu.
     * When overriding, make sure to call . = ..() first and append to the result, that way parent items are always at the top and child items are further down.
     * Add separators by doing VV_DROPDOWN_OPTION("", "---")
     */
    // tg: code/datums/datumvars.dm:37
    [ShouldCallParent]
    public virtual object vv_get_dropdown()
    {
        DmList dot = Dm.list();
        VV_DROPDOWN_OPTION(dot, VV_HK_CALLPROC, "Call Proc");
        VV_DROPDOWN_OPTION(dot, VV_HK_MARK, "Mark Object");
        VV_DROPDOWN_OPTION(dot, VV_HK_TAG, "Tag Datum");
        VV_DROPDOWN_OPTION(dot, VV_HK_DELETE, "Delete");
        VV_DROPDOWN_OPTION(dot, VV_HK_EXPOSE, "Show VV To Player");
        VV_DROPDOWN_OPTION(dot, VV_HK_ADDCOMPONENT, "Add Component/Element");
        VV_DROPDOWN_OPTION(dot, VV_HK_REMOVECOMPONENT, "Remove Component/Element");
        VV_DROPDOWN_OPTION(dot, VV_HK_MASS_REMOVECOMPONENT, "Mass Remove Component/Element");
        VV_DROPDOWN_OPTION(dot, VV_HK_MODIFY_TRAITS, "Modify Traits");
        return dot;
    }

    /**
     * This proc is only called if everything topic-wise is verified. The only verifications that should happen here is things like permission checks!
     * href_list is a reference, modifying it in these procs WILL change the rest of the proc in topic.dm of admin/view_variables!
     * This proc is for "high level" actions like admin heal/set species/etc/etc. The low level debugging things should go in admin/view_variables/topic_basic.dm in case this runtimes.
     */
    // tg: code/datums/datumvars.dm:56
    public virtual async DmTask<object> vv_do_topic(DmList href_list = null)
    {
        if (usr == null || usr.client == null || usr.client.holder == null || !Dm.truthy(check_rights(R_VAREDIT)))
            return FALSE; //This is VV, not to be called by anything else.
        object signal_result = !Dm.truthy(_listen_lookup?[COMSIG_VV_TOPIC]) ? NONE : _SendSignal(COMSIG_VV_TOPIC, Dm.list(this, usr, href_list));
        if (Dm.truthy(Dm.bitand(signal_result, COMPONENT_VV_HANDLED)))
            return FALSE;
        if (Dm.truthy(href_list[VV_HK_MODIFY_TRAITS]))
            admin_deferred("code/datums/datumvars.dm:62", "Modify Traits: the trait editor window (datum/admins/modify_traits) comes with the admin tools' later slices (D362)");
        if (Dm.truthy(href_list[VV_HK_DEBUG_APPEARANCE])) // On base datum as it is shared by atoms and mutable_appearance/image VVs
            Dm.NotTranslated("code/datums/datumvars.dm:64", "the appearance debugger: BYOND's appearances and planes (rules 13)");
        await DmTask.CompletedTask;
        return TRUE;
    }

    // tg: code/datums/datumvars.dm:68
    public virtual object vv_get_header()
    {
        DmList dot = Dm.list();
        if (Dm.has_var(this, "name") && !isatom(this))
            dot.Add(Dm.text("[]", Dm.get_var(this, "name")));
        return dot;
    }
}

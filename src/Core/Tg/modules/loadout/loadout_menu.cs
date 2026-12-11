// Translated from tgstation (snapshot 1d99bd7f): code/modules/loadout/loadout_menu.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the loadout's middleware of the preferences menu; the var block is generated (D111). The preview it turns and
// dresses is the char_preview map view (DV210).

// tg: code/modules/loadout/loadout_menu.dm:1
public partial class datum_preference_middleware_loadout : datum_preference_middleware
{
    // tg: code/modules/loadout/loadout_menu.dm:13
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref menu);
        return base.Destroy(force);
    }

    // tg: code/modules/loadout/loadout_menu.dm:17
    public virtual object action_select_item(DmList @params = null, mob user = null)
    {
        Type path_to_use = text2path(Dm.str(@params?["path"]));
        if (GLOB.all_loadout_datums[path_to_use] is not datum_loadout_item interacted_item)
        {
            stack_trace(Dm.text("Failed to locate desired loadout item (path: []) in the global list of loadout datums!", @params?["path"]), "code/modules/loadout/loadout_menu.dm", 22);
            return TRUE; // update
        }

        if (Dm.truthy(@params["deselect"]))
            deselect_item(interacted_item);
        else if (!Dm.truthy(interacted_item.is_disabled()))
            select_item(interacted_item);
        return TRUE;
    }

    // tg: code/modules/loadout/loadout_menu.dm:31
    public virtual object action_clear_all(DmList @params = null, mob user = null)
    {
        preferences.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_loadout)], null);
        return TRUE;
    }

    // tg: code/modules/loadout/loadout_menu.dm:36
    public virtual async DmTask<object> action_toggle_job_outfit(DmList @params = null, mob user = null)
    {
        preferences.character_preview_view.show_job_clothes = Dm.truthy(preferences.character_preview_view.show_job_clothes) ? FALSE : TRUE;
        await preferences.character_preview_view.update_body();
        return TRUE;
    }

    // tg: code/modules/loadout/loadout_menu.dm:42
    public virtual async DmTask<object> action_rotate_model_dir(DmList @params = null, mob user = null)
    {
        object sw = @params?["dir"];
        if (Dm.eq(sw, "left"))
            await preferences.character_preview_view.setDir(turn(preferences.character_preview_view.dir, -90));
        else if (Dm.eq(sw, "right"))
            await preferences.character_preview_view.setDir(turn(preferences.character_preview_view.dir, 90));
        // DEVIATION(DV210): tg returns nothing, its ByondUi map pane turning by itself; the client's 2D preview is redrawn with the
        // window's update, so the turn asks for one
        return TRUE;
    }

    // tg: code/modules/loadout/loadout_menu.dm:50
    public virtual async DmTask<object> action_pass_to_loadout_item(DmList @params = null, mob user = null)
    {
        Type path_to_use = text2path(Dm.str(@params?["path"]));
        if (GLOB.all_loadout_datums[path_to_use] is not datum_loadout_item interacted_item) // no you cannot href exploit to spawn with a pulse rifle
        {
            stack_trace(Dm.text("Failed to locate desired loadout item (path: []) in the global list of loadout datums!", @params?["path"]), "code/modules/loadout/loadout_menu.dm", 54);
            return TRUE; // update
        }

        if (Dm.truthy(await interacted_item.handle_loadout_action(this, user, @params["subaction"], @params)))
        {
            await preferences.character_preview_view.update_body();
            return TRUE;
        }

        return FALSE;
    }

    /// Select [path] item to [category_slot] slot.
    // tg: code/modules/loadout/loadout_menu.dm:64
    public virtual void select_item(datum_loadout_item selected_item = null)
    {
        DmList loadout = preferences.read_preference(typeof(datum_preference_loadout)) as DmList;
        DmList loadout_datums = loadout_list_to_datums(loadout);
        foreach (datum_loadout_item item in Dm.each<datum_loadout_item>(loadout_datums))
        {
            if (item.category != selected_item.category)
                continue;
            if (!Dm.truthy(item.category.handle_duplicate_entires(this, item, selected_item, loadout_datums)))
                return;
        }

        LAZYSET(ref loadout, selected_item.item_path, Dm.list());
        preferences.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_loadout)], loadout);
    }

    /// Deselect [deselected_item].
    // tg: code/modules/loadout/loadout_menu.dm:77
    public virtual void deselect_item(datum_loadout_item deselected_item = null)
    {
        DmList loadout = preferences.read_preference(typeof(datum_preference_loadout)) as DmList;
        LAZYREMOVE(ref loadout, deselected_item.item_path);
        preferences.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_loadout)], loadout);
    }

    // tg: code/modules/loadout/loadout_menu.dm:82
    public virtual void register_greyscale_menu(datum_greyscale_modify_menu open_menu = null)
    {
        this.menu = open_menu;
        RegisterSignal(menu, COMSIG_QDELETING, nameof(cleanup_greyscale_menu));
    }

    // tg: code/modules/loadout/loadout_menu.dm:86
    public virtual void cleanup_greyscale_menu(params object[] __extra)
    {
        menu = null;
    }

    // tg: code/modules/loadout/loadout_menu.dm:90
    public virtual object force_close_greyscale_menu(DmList @params = null, mob user = null)
    {
        menu?.ui_close();
        return null;
    }

    // tg: code/modules/loadout/loadout_menu.dm:93
    public override DmList get_ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["job_clothes"] = preferences.character_preview_view?.show_job_clothes;
        return data;
    }

    // tg: code/modules/loadout/loadout_menu.dm:98
    public override DmList get_ui_static_data(mob user = null)
    {
        DmList data = Dm.list();
        data["loadout_preview_view"] = preferences.character_preview_view?.assigned_map;
        return data;
    }

    // tg: code/modules/loadout/loadout_menu.dm:103
    public override DmList get_constant_data()
    {
        DmList data = Dm.list();
        DmList loadout_tabs = Dm.list();
        foreach (datum_loadout_category category in Dm.each<datum_loadout_category>(GLOB.all_loadout_categories))
        {
            DmList cat_data = Dm.list(
                Dm.kv("name", category.category_name),
                Dm.kv("category_icon", category.category_ui_icon),
                Dm.kv("category_info", category.category_info),
                Dm.kv("contents", category.items_to_ui_data()));
            UNTYPED_LIST_ADD(ref loadout_tabs, cat_data);
        }

        data["loadout_tabs"] = loadout_tabs;
        return data;
    }
}

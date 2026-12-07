// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/buildmode.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The buttons are screen objects of the admin's client, drawn by the client's HUD at their screen_loc, so the mode and direction
// lists are the same grids of buttons as tg's; the grid's offsets are given in pixels (the client's screen_loc has whole tiles and pixels).
// proccall and map_export (the submodes that are not translated) are left out of the mode grid.
// DEVIATION(DV1013): a build mode of a client that no longer has R_BUILD (a deadmin, a reloaded rank) ends at its next click, and
// togglebuildmode does nothing for a mob whose client has not R_BUILD (tg gives build mode to any mob the View Variables dropdown names).

// tg: code/modules/buildmode/buildmode.dm:6
public partial class datum_buildmode : datum
{
    private const int BM_SWITCHSTATE_NONE = 0;
    private const int BM_SWITCHSTATE_MODE = 1;
    private const int BM_SWITCHSTATE_DIR = 2;

    // tg: code/modules/buildmode/buildmode.dm:28
    [DmParams("c")]
    public override DmTask New(params object[] __extra)
    {
        client c = Dm.arg<client>(__extra, 0);
        mode = Dm.@new<datum_buildmode_mode_basic>(this);
        holder = c;
        buttons = Dm.list();
        li_cb = Dm.@new<datum_callback>(this, nameof(post_login));
        Dm.append(holder.persistent_client.post_login_callbacks, li_cb);
        holder.show_popup_menus = FALSE;
        create_buttons();
        Dm.combine(holder.screen, buttons);
        holder.click_intercept = this;
        mode.enter_mode(this);
        return DmTask.CompletedTask;
    }

    // tg: code/modules/buildmode/buildmode.dm:40
    public virtual void quit()
    {
        mode.exit_mode(this);
        Dm.remove(holder.screen, buttons);
        holder.click_intercept = null;
        holder.show_popup_menus = TRUE;
        qdel(this);
    }

    // tg: code/modules/buildmode/buildmode.dm:47
    public override object Destroy(float? force = null)
    {
        close_switchstates();
        close_preview();
        if (holder?.persistent_client != null)
            Dm.remove(holder.persistent_client.post_login_callbacks, li_cb);
        li_cb = null;
        // the mode takes its selection images off the client, so it goes before the client reference does
        QDEL_NULL(ref mode);
        holder = null;
        modebutton = null;
        dirbutton = null;
        QDEL_LIST(buttons);
        QDEL_LIST(modeswitch_buttons);
        QDEL_LIST(dirswitch_buttons);
        return base.Destroy(force);
    }

    /// <summary>
    /// Whether the client still may build: it is an admin with R_BUILD. Build mode ends when it is not (the client's mob no longer has the
    /// buttons or the click hook), and every click of the mode and its buttons asks first.
    /// </summary>
    public virtual bool still_allowed()
    {
        if (holder == null)
            return false;
        if (holder.holder != null && Dm.truthy(check_rights_for(holder, R_BUILD)))
            return true;
        quit();
        return false;
    }

    // tg: code/modules/buildmode/buildmode.dm:61
    public virtual void post_login()
    {
        // since these will get wiped upon login
        Dm.combine(holder.screen, buttons);
        // re-open the according switch mode
        switch ((int)switch_state)
        {
            case BM_SWITCHSTATE_MODE:
                open_modeswitch();
                break;
            case BM_SWITCHSTATE_DIR:
                open_dirswitch();
                break;
        }
    }

    // tg: code/modules/buildmode/buildmode.dm:71
    public virtual void create_buttons()
    {
        // keep a reference so we can update it upon mode switch
        modebutton = Dm.@new<atom_movable_screen_buildmode_mode>(this);
        Dm.append(buttons, modebutton);
        Dm.append(buttons, Dm.@new<atom_movable_screen_buildmode_help>(this));
        // keep a reference so we can update it upon dir switch
        dirbutton = Dm.@new<atom_movable_screen_buildmode_bdir>(this);
        Dm.append(buttons, dirbutton);
        Dm.append(buttons, Dm.@new<atom_movable_screen_buildmode_quit>(this));
        // build the lists of switching buttons
        build_options_grid(subtypesof(typeof(datum_buildmode_mode)), modeswitch_buttons, typeof(atom_movable_screen_buildmode_modeswitch));
        build_options_grid(GLOB.alldirs, dirswitch_buttons, typeof(atom_movable_screen_buildmode_dirswitch));
    }

    // this creates a nice offset grid for choosing between buildmode options,
    // because going "click click click ah hell" sucks.
    // tg: code/modules/buildmode/buildmode.dm:86
    public virtual void build_options_grid(DmList elements = null, DmList buttonslist = null, object buttontype = null)
    {
        float pos_idx = 0;
        foreach (object thing in Dm.each(elements))
        {
            // the submodes that are not translated (proccall, map_export) have no button
            if (thing is Type mode_type && Attribute.IsDefined(mode_type, typeof(DmGeneratedOnlyAttribute), inherit: false))
            {
                string file = (Dm.str(DmTypes.PathOf(mode_type)) ?? "").Split('/')[^1];
                Dm.Deferred(Dm.text("code/modules/buildmode/submodes/[].dm:2", file), Dm.text("build mode's [] submode is not translated (no button)", file));
                continue;
            }
            float x = pos_idx % switch_width;
            float y = FLOOR(pos_idx / switch_width, 1);
            atom_movable_screen_buildmode B = Dm.@new((Type)buttontype, this, thing) as atom_movable_screen_buildmode;
            // extra .5 for a nice offset look: tg's "NORTH-[(1 + 0.5 + y*1.5)],WEST+[0.5 + x*1.5]", in pixels (a tile is 32)
            B.screen_loc = Dm.text("NORTH:[],WEST:[]", -(1 + 0.5f + y * 1.5f) * 32, (0.5f + x * 1.5f) * 32);
            Dm.append(buttonslist, B);
            pos_idx++;
        }
    }

    // tg: code/modules/buildmode/buildmode.dm:97
    public virtual void close_switchstates()
    {
        switch ((int)switch_state)
        {
            case BM_SWITCHSTATE_MODE:
                close_modeswitch();
                break;
            case BM_SWITCHSTATE_DIR:
                close_dirswitch();
                break;
        }
    }

    // tg: code/modules/buildmode/buildmode.dm:104
    public virtual void toggle_modeswitch()
    {
        if (switch_state == BM_SWITCHSTATE_MODE)
            close_modeswitch();
        else
        {
            close_switchstates();
            open_modeswitch();
        }
    }

    // tg: code/modules/buildmode/buildmode.dm:111
    public virtual void open_modeswitch()
    {
        switch_state = BM_SWITCHSTATE_MODE;
        Dm.combine(holder.screen, modeswitch_buttons);
    }

    // tg: code/modules/buildmode/buildmode.dm:115
    public virtual void close_modeswitch()
    {
        switch_state = BM_SWITCHSTATE_NONE;
        Dm.remove(holder.screen, modeswitch_buttons);
    }

    // tg: code/modules/buildmode/buildmode.dm:119
    public virtual void toggle_dirswitch()
    {
        if (switch_state == BM_SWITCHSTATE_DIR)
            close_dirswitch();
        else
        {
            close_switchstates();
            open_dirswitch();
        }
    }

    // tg: code/modules/buildmode/buildmode.dm:126
    public virtual void open_dirswitch()
    {
        switch_state = BM_SWITCHSTATE_DIR;
        Dm.combine(holder.screen, dirswitch_buttons);
    }

    // tg: code/modules/buildmode/buildmode.dm:130
    public virtual void close_dirswitch()
    {
        switch_state = BM_SWITCHSTATE_NONE;
        Dm.remove(holder.screen, dirswitch_buttons);
    }

    // typepath: the type of the item to show (the submodes hold what they build as a typepath, tg's initial() reads it as an instance)
    // tg: code/modules/buildmode/buildmode.dm:134
    public virtual void preview_selected_item(Type typepath = null)
    {
        if (holder == null) // the admin quit while a prompt was open
            return;
        close_preview();
        preview = Dm.@new<atom_movable_screen_buildmode_preview_item>(this);
        preview.name = Dm.str(Dm.initial(typepath, (atom p) => p.name));

        // Scale the preview if it's bigger than one tile
        mutable_appearance preview_overlay = get_small_overlay(Dm.@new<mutable_appearance>(typepath)) as mutable_appearance;
        Dm.combine(ref preview_overlay.appearance_flags, TILE_BOUND);
        preview_overlay.layer = FLOAT_LAYER;
        preview_overlay.plane = FLOAT_PLANE;
        preview.add_overlay(preview_overlay);

        Dm.append(holder.screen, preview);
    }

    // tg: code/modules/buildmode/buildmode.dm:148
    public virtual void close_preview()
    {
        if (preview == null)
            return;
        if (holder != null)
            Dm.remove(holder.screen, preview);
        QDEL_NULL(ref preview);
    }

    // tg: code/modules/buildmode/buildmode.dm:154
    public virtual void change_mode(object newmode = null)
    {
        mode.exit_mode(this);
        QDEL_NULL(ref mode);
        close_switchstates();
        close_preview();
        mode = Dm.@new((Type)newmode, this) as datum_buildmode_mode;
        mode.enter_mode(this);
        modebutton.update_appearance();
    }

    // tg: code/modules/buildmode/buildmode.dm:163
    public virtual object change_dir(object newdir = null)
    {
        build_dir = Dm.num(newdir);
        close_dirswitch();
        dirbutton.update_appearance();
        return 1;
    }

    // tg: code/modules/buildmode/buildmode.dm:169
    public virtual async DmTask<object> InterceptClickOn(mob user = null, object @params = null, atom @object = null)
    {
        if (!still_allowed())
            return TRUE; // no doing underlying actions
        // a screen object that has no Click of its own (tg gives it to ClickOn) is the HUD, not a place to build
        if (@object != null && !(@object is atom_movable_screen) && get_turf(@object) != null)
            await mode.handle_click(user.client, @params, @object);
        return TRUE; // no doing underlying actions
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/buildmode/buildmode.dm:173  GAME_VERB_GLOBAL_PROC(togglebuildmode, "Toggle Build Mode", "", "Event"): the verb proc, which
    // runs the body with the mob (the admin verb and the pod launcher pass it; the verb's own argument is the mob of VERB_ARG_TYPE_MOB)
    public static void togglebuildmode(params object[] __extra)
    {
        __gvb_togglebuildmode(Dm.list(Dm.kv("M", Dm.arg<mob>(__extra, 0) ?? usr)));
    }

    // tg: code/modules/buildmode/buildmode.dm:174  the verb's body
    public static void __gvb_togglebuildmode(DmList structured_args = null)
    {
        mob M = structured_args["M"] as mob;

        if (M?.client != null)
        {
            if (M.client.click_intercept is datum_buildmode B)
            {
                B.quit();
                log_admin(Dm.text("[] has left build mode.", key_name(M)));
            }
            else
            {
                if (M.client.holder == null || !Dm.truthy(check_rights_for(M.client, R_BUILD)))
                {
                    to_chat(usr ?? M, span_warning(I18n.T("Build mode needs the build right.")));
                    return;
                }
                Dm.@new<datum_buildmode>(M.client);
                message_admins(Dm.text("[] has entered build mode.", key_name_admin(M)));
                log_admin(Dm.text("[] has entered build mode.", key_name(M)));
            }
        }
    }
}

// tg: code/modules/admin/admin_verbs.dm:509  ADMIN_VERB(build_mode_self, R_BUILD, "Toggle Build Mode Self", "Toggle build mode for yourself.", ADMIN_CATEGORY_EVENTS)
public partial class datum_admin_verb_build_mode_self : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        togglebuildmode(user.mob); // why is this a global proc???
        // BLACKBOX_LOG_ADMIN_VERB("Toggle Build Mode"): the blackbox (not translated)
        await DmTask.CompletedTask;
    }
}

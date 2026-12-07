// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/bm_mode.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The submodes' base: the click hook and the two-corner region selection that fill, area edit and the map generator share.
// DEVIATION(DV1013): the region a mode works on is bounded (BUILDMODE_REGION_MAX tiles, tg has only a confirmation above 150) and the
// highlight shows at most BUILDMODE_PREVIEW_MAX tiles (the client holds a few hundred private images).

// tg: code/modules/buildmode/bm_mode.dm:7
public partial class datum_buildmode_mode : datum
{
    /// <summary>The most tiles of a selected region a mode works on (the server runs a click in one tick).</summary>
    public const int BUILDMODE_REGION_MAX = 2500;

    /// <summary>The most red tiles a highlighted region shows (the client's private image limit is 512, the corners and the area image keep the rest).</summary>
    public const int BUILDMODE_PREVIEW_MAX = 400;

    /// Corner A area section for buildmode
    // tg: code/modules/buildmode/bm_mode.dm:2
    public const string AREASELECT_CORNERA = "corner A";

    /// Corner B area selection for buildmode
    // tg: code/modules/buildmode/bm_mode.dm:4
    public const string AREASELECT_CORNERB = "corner B";

    /// <summary>
    /// Whether <paramref name="path"/> is a type the typed or clicked path of advanced and fill mode may build: an atom (not an area or a screen
    /// object) that is a type of the port (a type that exists only as the types tool's generated stand-in has no translated code).
    /// </summary>
    public static bool buildable_type(object path)
    {
        return path is Type t && ispath(t, typeof(atom)) && !ispath(t, typeof(area)) && !ispath(t, typeof(atom_movable_screen)) && !t.IsAbstract
            && !Attribute.IsDefined(t, typeof(DmGeneratedOnlyAttribute), inherit: false);
    }

    // tg: code/modules/buildmode/bm_mode.dm:17
    [DmParams("BM")]
    public override DmTask New(params object[] __extra)
    {
        BM = Dm.arg<datum_buildmode>(__extra, 0);
        preview = Dm.list();
        return base.New();
    }

    // tg: code/modules/buildmode/bm_mode.dm:22
    public override object Destroy(float? force = null)
    {
        cornerA = null;
        cornerB = null;
        // tg deletes the images, which takes them off the client; here they are taken off the list first
        if (BM?.holder != null && preview != null)
            Dm.remove(BM.holder.images, preview);
        preview?.Cut();
        preview = null;
        return base.Destroy(force);
    }

    // tg: code/modules/buildmode/bm_mode.dm:29
    public virtual void enter_mode(datum_buildmode BM = null)
    {
    }

    // tg: code/modules/buildmode/bm_mode.dm:32
    public virtual void exit_mode(datum_buildmode BM = null)
    {
    }

    // tg: code/modules/buildmode/bm_mode.dm:35
    public virtual object get_button_iconstate()
    {
        return Dm.text("buildmode_[]", key);
    }

    // tg: code/modules/buildmode/bm_mode.dm:38
    public virtual void show_help(client c = null)
    {
        throw Dm.CRASH("No help defined, yell at a coder", "code/modules/buildmode/bm_mode.dm", 39);
    }

    // tg: code/modules/buildmode/bm_mode.dm:41
    public virtual async DmTask change_settings(client c = null)
    {
        to_chat(c, span_warning(I18n.T("There is no configuration available for this mode")));
        await DmTask.CompletedTask;
    }

    // tg: code/modules/buildmode/bm_mode.dm:45
    public virtual void Reset()
    {
        deselect_region();
    }

    // tg: code/modules/buildmode/bm_mode.dm:48
    public virtual object select_tile(turf T = null, object corner_to_select = null)
    {
        string overlaystate = null;
        Dm.remove(BM.holder.images, preview);
        switch (Dm.str(corner_to_select))
        {
            case AREASELECT_CORNERA:
                overlaystate = "greenOverlay";
                break;
            case AREASELECT_CORNERB:
                overlaystate = "blueOverlay";
                break;
        }

        image I = image(Dm.resource("icons/turf/overlays.dmi"), T, overlaystate);
        SET_PLANE(I, ABOVE_LIGHTING_PLANE, T);
        Dm.append(preview, I);
        Dm.combine(BM.holder.images, preview);
        return T;
    }

    // tg: code/modules/buildmode/bm_mode.dm:63
    public virtual void highlight_region(object region = null)
    {
        Dm.remove(BM.holder.images, preview);
        foreach (turf member in Dm.each_cast<turf>(region))
        {
            if (preview.len >= BUILDMODE_PREVIEW_MAX)
                break;
            image I = image(Dm.resource("icons/turf/overlays.dmi"), member, "redOverlay");
            SET_PLANE(I, ABOVE_LIGHTING_PLANE, member);
            Dm.append(preview, I);
        }
        Dm.combine(BM.holder.images, preview);
    }

    // tg: code/modules/buildmode/bm_mode.dm:71
    public virtual void deselect_region()
    {
        if (preview == null)
            return;
        if (BM?.holder != null)
            Dm.remove(BM.holder.images, preview);
        preview.Cut();
        cornerA = null;
        cornerB = null;
    }

    /// <summary>Whether this mode or its build mode was deleted meanwhile (a mode's prompt can be answered after the admin quit).</summary>
    protected bool bm_gone()
    {
        return QDELETED(this) || BM == null || QDELETED(BM);
    }

    /// <summary>Whether a mode that waited on a prompt must stop: it or its build mode is gone, or the builder lost the build right meanwhile.</summary>
    protected bool bm_stale()
    {
        return bm_gone() || !BM.still_allowed();
    }

    /// <summary>How many tiles block(cornerA, cornerB) holds (the box is taken over x, y and z).</summary>
    public virtual float region_size()
    {
        if (cornerA == null || cornerB == null)
            return 0;
        return (abs(cornerA.x - cornerB.x) + 1) * (abs(cornerA.y - cornerB.y) + 1) * (abs(cornerA.z - cornerB.z) + 1);
    }

    /// <summary>Whether the selected region is within BUILDMODE_REGION_MAX; says so to the builder and drops the selection when it is not.</summary>
    public virtual bool region_allowed(client c)
    {
        if (cornerA == null || cornerB == null)
            return false;
        float size = region_size();
        if (size <= BUILDMODE_REGION_MAX)
            return true;
        to_chat(c, span_warning(I18n.T("That region is [] tiles, more than build mode works on at once ([]).", size, BUILDMODE_REGION_MAX)));
        deselect_region();
        return false;
    }

    // tg: code/modules/buildmode/bm_mode.dm:77
    public virtual async DmTask<object> handle_click(client c = null, object @params = null, object @object = null)
    {
        DmList modifiers = params2list(@params);
        if (Dm.truthy(use_corner_selection))
        {
            if (Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK)))
            {
                if (cornerA == null)
                {
                    cornerA = select_tile(get_turf(@object), AREASELECT_CORNERA) as turf;
                    return null;
                }
                if (cornerA != null && cornerB == null)
                {
                    cornerB = select_tile(get_turf(@object), AREASELECT_CORNERB) as turf;
                    to_chat(c, span_boldwarning(I18n.T("Region selected, if you're happy with your selection left click again, otherwise right click.")));
                    return null;
                }
                await handle_selected_area(c, @params);
                deselect_region();
            }
            else
            {
                to_chat(c, span_notice(I18n.T("Region selection canceled!")));
                deselect_region();
            }
        }
        return null;
    }

    // tg: code/modules/buildmode/bm_mode.dm:95
    public virtual async DmTask handle_selected_area(client c = null, object @params = null)
    {
        await DmTask.CompletedTask;
    }
}

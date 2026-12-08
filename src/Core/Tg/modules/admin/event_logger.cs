// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/event_logger.dm, code/__DEFINES/event_logger.dm, code/modules/admin/admin_verbs.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the global logger, the EVLOG_* macros (static procs of GlobalProcs: they cost a flag test while nothing records), the
// datum's enable and disable, the window's datum and the verb. The highlights an admin picks in the window are images on the tiles of the
// admin's own client (client.images), as tg's. DEVIATION(DV1045): the window's data holds the newest events of each track, at most
// EVLOG_MAX_EVENTS and EVLOG_MAX_VALUES (an estimate of the wire's value count: paths and AI track info are big), the selected track first and
// the other tracks an equal share each, and only the selected track and the newest events of the others carry their track info (the older
// events are dropped from the window, not from the logger, which stops recording at EVLOG_RECORD_CAP events: tg's list
// grows without a bound), a line is drawn as tile images along it without the clipped last segment, and the events a window selects
// are at most EVLOG_MAX_SELECTED.

public partial class datum_controller_global_vars
{
    // tg: code/modules/admin/event_logger.dm:2  GLOBAL_DATUM_INIT(event_logger, /datum/event_logger, new())
    public datum_event_logger event_logger;

    // tg: code/modules/admin/event_logger.dm:2
    public virtual void InitGlobalevent_logger()
    {
        event_logger = Dm.@new<datum_event_logger>();
        Dm.append(ref gvars_datum_init_order, "event_logger");
    }
}

public static partial class GlobalProcs
{
    /// Whether the logger records now and the datum is logged (the condition of every EVLOG_* macro). Callers whose arguments cost something to build
    /// (text, lists, turfs) test it first, as tg's macros evaluate their arguments only inside the if.
    // tg: code/__DEFINES/event_logger.dm:3
    public static bool EVLOG_ON(datum d) => d != null && GLOB.event_logger != null && Dm.truthy(GLOB.event_logger.running) && Dm.truthy(Dm.bitand(d.datum_flags, DF_EVLOGGING));

    // tg: code/__DEFINES/event_logger.dm:3  EVLOG_TEXT
    public static void EVLOG_TEXT(datum d, string category, object info)
    {
        if (EVLOG_ON(d))
            GLOB.event_logger.log_event_text(d, category, info);
    }

    // tg: code/__DEFINES/event_logger.dm:9  EVLOG_LOCATION
    public static void EVLOG_LOCATION(datum d, string category, object info, turf where)
    {
        if (EVLOG_ON(d))
            GLOB.event_logger.log_event_location(d, category, info, where);
    }

    // tg: code/__DEFINES/event_logger.dm:15  EVLOG_TURFS
    public static void EVLOG_TURFS(datum d, string category, object info, DmList turfs)
    {
        if (EVLOG_ON(d))
            GLOB.event_logger.log_event_turfs(d, category, info, turfs);
    }

    // tg: code/__DEFINES/event_logger.dm:21  EVLOG_LINES
    public static void EVLOG_LINES(datum d, string category, object info, turf turf_a, turf turf_b)
    {
        if (EVLOG_ON(d))
            GLOB.event_logger.log_event_lines(d, category, info, turf_a, turf_b);
    }

    // tg: code/__DEFINES/event_logger.dm:27  EVLOG_PATH
    public static void EVLOG_PATH(datum d, string category, object info, DmList turfs)
    {
        if (EVLOG_ON(d))
            GLOB.event_logger.log_event_path(d, category, info, turfs);
    }

    // tg: code/__DEFINES/event_logger.dm:33  EVLOG_MAPTEXT
    public static void EVLOG_MAPTEXT(datum d, string category, object info, turf where, object text)
    {
        if (EVLOG_ON(d))
            GLOB.event_logger.log_event_maptext(d, category, info, where, text);
    }

    // tg: code/__DEFINES/event_logger.dm:39  EVLOG_TRACK_INFO_ENTRY
    public static void EVLOG_TRACK_INFO_ENTRY(DmList list, string category, object key, object value)
        => Dm.append(ref list, Dm.list(Dm.list(Dm.kv("category", category), Dm.kv("title", key), Dm.kv("entry", value))));

    // tg: code/__DEFINES/event_logger.dm:42  IS_EVLOGGING
    public static bool IS_EVLOGGING() => GLOB.event_logger != null && Dm.truthy(GLOB.event_logger.running);
}

public partial class datum
{
    /// Enables event logging for a datum. If display_on is supplied then it will report the events as if theyre happening on that datum
    // tg: code/modules/admin/event_logger.dm:5
    public virtual void enable_evlogging(datum display_on = null)
    {
        if (display_on != null)
            GLOB.event_logger.display_map[REF(this)] = REF(display_on);
        if (Dm.truthy(Dm.bitand(datum_flags, DF_EVLOGGING)))
            return;
        Dm.combine(ref datum_flags, DF_EVLOGGING);
        if (Dm.truthy(_listen_lookup?[COMSIG_EVLOGGING_ENABLED]))
            _SendSignal(COMSIG_EVLOGGING_ENABLED, Dm.list(this));
    }

    /// Disables event logging for a datum. If display_on was supplied during enable_evlogging, it will also remove the display mapping.
    // tg: code/modules/admin/event_logger.dm:14
    public virtual void disable_evlogging()
    {
        Dm.remove(ref GLOB.event_logger.display_map, REF(this));
        if (!Dm.truthy(Dm.bitand(datum_flags, DF_EVLOGGING)))
            return;
        Dm.mask(ref datum_flags, Dm.bitnot(DF_EVLOGGING));
        if (Dm.truthy(_listen_lookup?[COMSIG_EVLOGGING_DISABLED]))
            _SendSignal(COMSIG_EVLOGGING_DISABLED, Dm.list(this));
    }
}

// tg: code/modules/admin/event_logger.dm:24
public partial class datum_event_logger_track : datum
{
    // tg: code/modules/admin/event_logger.dm:34
    [DmParams("track_ref", "track_name", "info_data")]
    public override async DmTask New(params object[] __extra)
    {
        @ref = Dm.arg<object>(__extra, 0);
        name = Dm.arg<object>(__extra, 1);
        info = Dm.arg<DmList>(__extra, 2) ?? Dm.list();
    }

    // tg: code/modules/admin/event_logger.dm:39
    public override object Destroy(float? force = null)
    {
        events = null;
        info = null;
        return base.Destroy(force);
    }
}

// tg: code/modules/admin/event_logger.dm:44
public partial class datum_event_logger : datum
{
    /// The most events the window is sent.
    private const int EVLOG_MAX_EVENTS = 1500;

    /// The most values the window's data takes (an estimate: the wire's cap is 65536 for the whole window).
    private const int EVLOG_MAX_VALUES = 40000;

    /// How many of the newest events of a track that is not selected carry their track info.
    private const int EVLOG_INFO_EVENTS = 3;

    /// The logger stops recording at this many events.
    private const int EVLOG_RECORD_CAP = 20000;

    /// The most events one selection in the window shows.
    private const int EVLOG_MAX_SELECTED = 100;

    /// The most images the highlights put on the admin's client.
    private const int EVLOG_MAX_IMAGES = 200;

    /// The most categories and tracks the logger keeps.
    private const int EVLOG_MAX_KEYS = 200;

    // tg: code/modules/admin/event_logger.dm:74
    public override object Destroy(float? force = null)
    {
        _clear_all_overlays();
        foreach (object key in Dm.each(tracks).ToList())
            qdel(tracks[key]);
        tracks = null;
        categories = null;
        user_overlays = null;
        display_map = null;
        return base.Destroy(force);
    }

    // tg: code/modules/admin/event_logger.dm:82
    public virtual void start()
    {
        if (Dm.truthy(running))
            return;
        running = TRUE;
        if (time_start == null)
            time_start = world.time;
    }

    // tg: code/modules/admin/event_logger.dm:89
    public virtual void stop()
    {
        running = FALSE;
    }

    /// Enter pick-target mode: the next atom the user clicks gets DF_EVLOGGING set.
    // tg: code/modules/admin/event_logger.dm:93
    public virtual void toggle_pick_target(mob user = null)
    {
        if (awaiting_pick_user != null)
            _end_pick_target();
        else
        {
            awaiting_pick_user = user;
            RegisterSignal(user, COMSIG_MOB_CLICKON, nameof(on_pick_target_click));
        }
    }

    /// Signal handler: fired when the user clicks something while in pick-target mode.
    // tg: code/modules/admin/event_logger.dm:101
    [SignalHandler]
    public virtual object on_pick_target_click(mob source = null, atom clicked = null, DmList modifiers = null)
    {
        // the click is the picker's, as at the window's acts: rights are checked again here
        if (Dm.truthy(check_rights_for(source?.client, R_DEBUG)))
            clicked?.enable_evlogging();
        _end_pick_target();
        return NONE;
    }

    /// Ends pick-target mode, unregistering the click signal and clearing the awaiting_pick_user var.
    // tg: code/modules/admin/event_logger.dm:107
    public virtual void _end_pick_target()
    {
        if (awaiting_pick_user == null)
            return;
        UnregisterSignal(awaiting_pick_user, COMSIG_MOB_CLICKON);
        awaiting_pick_user = null;
    }

    /// Ensures a track exists for ref_string. Safe to call multiple times.
    // tg: code/modules/admin/event_logger.dm:114
    public virtual void add_track(object ref_string = null, object track_name = null, DmList info_data = null)
    {
        if (Dm.truthy(tracks[ref_string]))
            return;
        tracks[ref_string] = Dm.@new<datum_event_logger_track>(ref_string, track_name, info_data);
    }

    /// Internal: Sets the event up, making a track if necesary. Also turns the instance into a REF() at this point
    // tg: code/modules/admin/event_logger.dm:120
    public virtual void _add_event(datum source = null, DmList event_data = null)
    {
        if (!Dm.truthy(running))
            return;
        // the recording stops at the cap (the port bounds the logger's memory)
        if (next_event_id >= EVLOG_RECORD_CAP)
            return;
        // Resolve display routing: if source has a display_on target, log under that datum's track instead
        datum display_target = null;
        object display_ref = display_map[REF(source)];
        if (Dm.truthy(display_ref))
        {
            display_target = Dm.locate_ref(display_ref) as datum;
            if (display_target == null) // display_on was deleted, remove the stale entry.
                Dm.remove(ref display_map, REF(source));
        }

        datum track_datum = display_target ?? source;
        string ref_string = Dm.str(REF(track_datum));
        if (!Dm.truthy(tracks[ref_string]))
        {
            if (length(tracks) >= EVLOG_MAX_KEYS)
                return;
            string track_name;
            if (track_datum is atom resolved_atom)
                track_name = Dm.str(Dm.text("[] [] []", ref_string, resolved_atom, track_datum.type));
            else
                track_name = Dm.str(Dm.text("[] []", ref_string, track_datum.type));
            add_track(ref_string, track_name, null);
        }
        var track = tracks[ref_string] as datum_event_logger_track;
        event_data["id"] = ++next_event_id;
        event_data["tick"] = world.time;
        object category = event_data["category"];
        if (category != null && categories[category] == null)
        {
            if (length(categories) >= EVLOG_MAX_KEYS)
                return;
            categories[category] = TRUE;

            float selected_index = (length(category_colors) + 1) % (length(category_palette) + 1);

            category_colors[category] = category_palette[selected_index];
        }
        Dm.append(ref track.events, Dm.list(event_data));
        events_by_id[Dm.text("[]", event_data["id"])] = event_data;
        if (Dm.truthy(source._listen_lookup?[COMSIG_EVLOG_EVENT_ADDED]))
            source._SendSignal(COMSIG_EVLOG_EVENT_ADDED, Dm.list(source, track, event_data));
        if (display_target != null && Dm.truthy(display_target._listen_lookup?[COMSIG_EVLOG_EVENT_ADDED]))
            display_target._SendSignal(COMSIG_EVLOG_EVENT_ADDED, Dm.list(display_target, track, event_data));
    }

    /// Log a plain text event. Has no world-visuals, just puts text into the menu
    // tg: code/modules/admin/event_logger.dm:155
    public virtual void log_event_text(datum source = null, object category = null, object info_string = null)
    {
        _add_event(source, Dm.list(
            Dm.kv("log_type", EVLOG_TYPE_TEXT),
            Dm.kv("category", category),
            Dm.kv("info", info_string)));
    }

    /// Log a location event (highlights a single tile).
    // tg: code/modules/admin/event_logger.dm:163
    public virtual void log_event_location(datum source = null, object category = null, object info_string = null, turf T = null)
    {
        _add_event(source, Dm.list(
            Dm.kv("log_type", EVLOG_TYPE_LOCATION),
            Dm.kv("category", category),
            Dm.kv("info", info_string),
            Dm.kv("x", T.x),
            Dm.kv("y", T.y),
            Dm.kv("z", T.z)));
    }

    /// Log a turfs event (highlights a set of tiles).
    // tg: code/modules/admin/event_logger.dm:174
    public virtual void log_event_turfs(datum source = null, object category = null, object info_string = null, DmList turfs = null)
    {
        _add_event(source, Dm.list(
            Dm.kv("log_type", EVLOG_TYPE_TURFS),
            Dm.kv("category", category),
            Dm.kv("info", info_string),
            Dm.kv("coords", coords_of(turfs))));
    }

    /// Log a line event (draws a line between 2 turfs).
    // tg: code/modules/admin/event_logger.dm:185
    public virtual void log_event_lines(datum source = null, object category = null, object info_string = null, turf A = null, turf B = null)
    {
        _add_event(source, Dm.list(
            Dm.kv("log_type", EVLOG_TYPE_LINES),
            Dm.kv("category", category),
            Dm.kv("info", info_string),
            Dm.kv("x1", A.x),
            Dm.kv("y1", A.y),
            Dm.kv("z1", A.z),
            Dm.kv("x2", B.x),
            Dm.kv("y2", B.y),
            Dm.kv("z2", B.z)));
    }

    /// Log a path event (renders directional arrows + start/end markers for a list of turfs in order from start to finish).
    // tg: code/modules/admin/event_logger.dm:200
    public virtual void log_event_path(datum source = null, object category = null, object info_string = null, DmList turfs = null)
    {
        _add_event(source, Dm.list(
            Dm.kv("log_type", EVLOG_TYPE_PATH),
            Dm.kv("category", category),
            Dm.kv("info", info_string),
            Dm.kv("coords", coords_of(turfs))));
    }

    /// Log a maptext event (renders a floating text label at the turf when selected). text_string is the string to display at the turf.
    // tg: code/modules/admin/event_logger.dm:211
    public virtual void log_event_maptext(datum source = null, object category = null, object info_string = null, turf T = null, object text_string = null)
    {
        _add_event(source, Dm.list(
            Dm.kv("log_type", EVLOG_TYPE_MAPTEXT),
            Dm.kv("category", category),
            Dm.kv("info", info_string),
            Dm.kv("x", T.x),
            Dm.kv("y", T.y),
            Dm.kv("z", T.z),
            Dm.kv("text", text_string)));
    }

    // the coordinates of a list of turfs (tg builds the same list in log_event_turfs and log_event_path)
    private static DmList coords_of(DmList turfs)
    {
        DmList coords = Dm.list();
        // an entry that is not a turf (a container the mob was inside) has no coordinates
        foreach (object entry in Dm.each(turfs))
            if (entry is turf T)
                Dm.append(ref coords, Dm.list(Dm.list(Dm.kv("x", T.x), Dm.kv("y", T.y), Dm.kv("z", T.z))));
        return coords;
    }

    /// Remove all overlays for a specific user.
    // tg: code/modules/admin/event_logger.dm:224
    public virtual void _clear_user_overlays(mob user = null)
    {
        if (!Dm.truthy(user_overlays[user]))
            return;
        if (user.client != null)
            Dm.remove(user.client.images, user_overlays[user]);
        Dm.remove(ref user_overlays, user);
    }

    /// Remove all overlays for all users.
    // tg: code/modules/admin/event_logger.dm:232
    public virtual void _clear_all_overlays()
    {
        foreach (mob user in Dm.each_cast<mob>(user_overlays).ToList())
            _clear_user_overlays(user);
    }

    /// Push world-space highlight overlays to the user's client for the given events.
    // tg: code/modules/admin/event_logger.dm:238
    public virtual void _apply_event_overlays(mob user = null, DmList events_to_show = null)
    {
        _clear_user_overlays(user);
        if (user.client == null || !Dm.truthy(length(events_to_show)))
            return;

        DmList images = Dm.list();

        foreach (DmList evt in Dm.each_cast<DmList>(events_to_show))
        {
            if (length(images) >= EVLOG_MAX_IMAGES)
                break;
            object color = get_category_color(evt["category"]);
            object log_type = evt["log_type"];

            if (Dm.eq(log_type, EVLOG_TYPE_LOCATION))
            {
                turf found_turf = locate(Dm.num(evt["x"]), Dm.num(evt["y"]), Dm.num(evt["z"]));
                if (found_turf != null)
                    Dm.append(ref images, _make_tile_image(found_turf, "box_overlay", color, 0.3f));
            }
            else if (Dm.eq(log_type, EVLOG_TYPE_TURFS))
            {
                foreach (DmList coord in Dm.each_cast<DmList>(evt["coords"] as DmList))
                {
                    turf found_turf = locate(Dm.num(coord["x"]), Dm.num(coord["y"]), Dm.num(coord["z"]));
                    if (found_turf != null)
                        Dm.append(ref images, _make_tile_image(found_turf, "box_overlay", color, 0.3f));
                }
            }
            else if (Dm.eq(log_type, EVLOG_TYPE_LINES))
            {
                turf turf_A = locate(Dm.num(evt["x1"]), Dm.num(evt["y1"]), Dm.num(evt["z1"]));
                turf turf_B = locate(Dm.num(evt["x2"]), Dm.num(evt["y2"]), Dm.num(evt["z2"]));
                if (turf_A != null && turf_B != null && turf_A != turf_B)
                    Dm.append(ref images, _make_line_images(turf_A, turf_B, color));
            }
            //Use SSpathfinder to render the full path
            else if (Dm.eq(log_type, EVLOG_TYPE_PATH))
            {
                DmList path_turfs = Dm.list();
                foreach (DmList coord in Dm.each_cast<DmList>(evt["coords"] as DmList))
                {
                    turf found_turf = locate(Dm.num(coord["x"]), Dm.num(coord["y"]), Dm.num(coord["z"]));
                    if (found_turf != null)
                        Dm.append(ref path_turfs, found_turf);
                }
                Dm.append(ref images, SSpathfinder.render_path_images_full(path_turfs));
            }
            //Draw maptext on a turf which lets us show important events in-world
            else if (Dm.eq(log_type, EVLOG_TYPE_MAPTEXT))
            {
                turf found_turf = locate(Dm.num(evt["x"]), Dm.num(evt["y"]), Dm.num(evt["z"]));
                if (found_turf != null)
                {
                    image img = Dm.image(Dm.resource("icons/turf/debug.dmi"), found_turf, "circle", PATH_DEBUG_LAYER);
                    SET_PLANE_EXPLICIT(img, BALLOON_CHAT_PLANE, found_turf);
                    img.color = color;
                    img.maptext = MAPTEXT(evt["text"]);
                    img.maptext_width = 200;
                    img.maptext_height = 64;
                    img.maptext_x = 0;
                    img.maptext_y = 32;
                    Dm.append(ref images, img);
                }
            }
        }

        // a client takes at most 512 images, and the atmos display shares them
        if (length(images) > EVLOG_MAX_IMAGES)
            images.Cut(EVLOG_MAX_IMAGES + 1);
        if (Dm.truthy(length(images)))
        {
            user_overlays[user] = images;
            Dm.append(user.client.images, images);
        }
    }

    ///Draw a line of images similar to beams but client-side.
    // tg: code/modules/admin/event_logger.dm:303
    public virtual DmList _make_line_images(turf turf_A = null, turf turf_B = null, object color = null)
    {
        DmList images = Dm.list();
        string beam_icon = "icons/turf/debug.dmi";
        string beam_icon_state = "beam";

        float origin_px = Dm.num(turf_A.pixel_x) + Dm.num(turf_A.pixel_w);
        float origin_py = Dm.num(turf_A.pixel_y) + Dm.num(turf_A.pixel_z);
        float target_px = Dm.num(turf_B.pixel_x) + Dm.num(turf_B.pixel_w);
        float target_py = Dm.num(turf_B.pixel_y) + Dm.num(turf_B.pixel_z);

        float Angle = Dm.num(get_angle_raw(turf_A.x, turf_A.y, origin_px, origin_py, turf_B.x, turf_B.y, target_px, target_py));
        matrix rot_matrix = new matrix();
        rot_matrix.Turn(Angle);

        float DX = (ICON_SIZE_X * turf_B.x + target_px) - (ICON_SIZE_X * turf_A.x + origin_px);
        float DY = (ICON_SIZE_Y * turf_B.y + target_py) - (ICON_SIZE_Y * turf_A.y + origin_py);
        float line_length = Dm.round((float)Math.Sqrt(DX * DX + DY * DY));

        // a bound on the segments of one line (a line across the whole map is under 2000 tiles of 32 pixels)
        for (float N = 0, count = 0; N <= line_length - 1 && count < 512; N += 32, count++)
        {
            float Pixel_x;
            float Pixel_y;
            if (DX == 0)
                Pixel_x = 0;
            else
                Pixel_x = Dm.round(Dm.sin(Angle) + ICON_SIZE_X * Dm.sin(Angle) * (N + 16) / 32);
            if (DY == 0)
                Pixel_y = 0;
            else
                Pixel_y = Dm.round(Dm.cos(Angle) + ICON_SIZE_Y * Dm.cos(Angle) * (N + 16) / 32);

            float final_x = turf_A.x;
            float final_y = turf_A.y;
            if (Math.Abs(Pixel_x) > ICON_SIZE_X)
            {
                final_x += Pixel_x > 0 ? Dm.round(Pixel_x / ICON_SIZE_X) : (float)Math.Ceiling(Pixel_x / ICON_SIZE_X);
                Pixel_x %= ICON_SIZE_X;
            }
            if (Math.Abs(Pixel_y) > ICON_SIZE_Y)
            {
                final_y += Pixel_y > 0 ? Dm.round(Pixel_y / ICON_SIZE_Y) : (float)Math.Ceiling(Pixel_y / ICON_SIZE_Y);
                Pixel_y %= ICON_SIZE_Y;
            }

            turf seg_turf = locate(final_x, final_y, turf_A.z);
            if (seg_turf == null)
                continue;

            image img = Dm.image(Dm.resource(beam_icon), seg_turf, beam_icon_state, PATH_DEBUG_LAYER);
            SET_PLANE_EXPLICIT(img, BALLOON_CHAT_PLANE, seg_turf);
            // tg crops the icon of the terminal segment (N + 32 > line_length) with DrawBox: the port draws it whole (file header)
            img.color = color;
            img.transform = rot_matrix;
            img.pixel_x = origin_px + Pixel_x;
            img.pixel_y = origin_py + Pixel_y;
            Dm.append(ref images, img);
        }

        return images;
    }

    /// Creates a single coloured tile overlay image.
    // tg: code/modules/admin/event_logger.dm:362
    public virtual image _make_tile_image(turf selected_turf = null, object icon_state = null, object color = null, float alpha_fraction = 0)
    {
        image img = Dm.image(Dm.resource("icons/turf/debug.dmi"), selected_turf, icon_state, PATH_DEBUG_LAYER);
        SET_PLANE_EXPLICIT(img, BALLOON_CHAT_PLANE, selected_turf);
        img.color = color;
        img.alpha = Dm.round(alpha_fraction * 255);
        return img;
    }

    /// Returns the hex color string for a category, or white if unknown.
    // tg: code/modules/admin/event_logger.dm:370
    public virtual object get_category_color(object category = null)
    {
        return (category != null ? category_colors[category] : null) ?? "#ffffff";
    }

    /// Clears all tracks, categories and overlays.
    // tg: code/modules/admin/event_logger.dm:375
    public virtual void clear()
    {
        _clear_all_overlays();
        foreach (object key in Dm.each(tracks).ToList())
            qdel(tracks[key]);
        tracks = Dm.list();
        events_by_id = Dm.list();
        categories = Dm.list();
        category_colors = Dm.list();
        next_event_id = 0;
        selected_ref = null;
        time_start = null;
        running = FALSE;
    }

    // tg: code/modules/admin/event_logger.dm:393
    public override async DmTask<object> ui_assets(mob user = null)
    {
        // list(get_asset_datum(/datum/asset/simple/chat_dark)): the chat's stylesheet, which the client window does not use
        await DmTask.CompletedTask;
        return Dm.list();
    }

    // tg: code/modules/admin/event_logger.dm:398
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "EventLogger", "Event Logger");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/event_logger.dm:404
    public override void ui_close(mob user = null)
    {
        base.ui_close(user);
        _clear_user_overlays(user);
        if (awaiting_pick_user == user)
            _end_pick_target();
    }

    // tg: code/modules/admin/event_logger.dm:410
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_DEBUG);
    }

    // tg: code/modules/admin/event_logger.dm:413
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();

        data["running"] = running;
        data["time_start"] = time_start;
        data["time_current"] = world.time;
        data["selected_ref"] = selected_ref;
        data["awaiting_pick"] = awaiting_pick_user != null ? TRUE : FALSE;

        // Categories
        DmList cats = Dm.list(); //meow
        foreach (object cat in Dm.each(categories))
            Dm.append(ref cats, Dm.list(Dm.list(Dm.kv("name", cat), Dm.kv("enabled", categories[cat]))));
        data["categories"] = cats;

        // Tracks: the selected one first, then the others; each is trimmed to the budget of values (DEVIATION, file header)
        DmList track_list = Dm.list();
        float value_budget = EVLOG_MAX_VALUES;
        float event_budget = EVLOG_MAX_EVENTS;
        var ordered = new System.Collections.Generic.List<datum_event_logger_track>();
        if (selected_ref != null && tracks[selected_ref] is datum_event_logger_track selected_track)
            ordered.Add(selected_track);
        foreach (object key in Dm.each(tracks))
            if (tracks[key] is datum_event_logger_track other && !ordered.Contains(other))
                ordered.Add(other);

        for (int index = 0; index < ordered.Count; index++)
        {
            var track = ordered[index];
            bool is_selected = index == 0 && selected_ref != null && Dm.eq(track.@ref, selected_ref);

            // Converts track info to a list for tgui
            DmList info_pairs = Dm.list();
            foreach (object title in Dm.each(track.info))
                Dm.append(ref info_pairs, Dm.list(Dm.list(Dm.kv("title", title), Dm.kv("entry", track.info[title]))));

            // the selected track takes up to two thirds of what is left, each other one an equal share of the rest
            float tracks_left = ordered.Count - index;
            float share = is_selected ? value_budget * 2 / 3 : value_budget / tracks_left;
            var picked = new System.Collections.Generic.List<DmList>();
            float count = length(track.events);
            for (float i = count; i >= 1 && event_budget > 0; i--)
            {
                var evt = (DmList)track.events[i];
                bool keep_info = is_selected || picked.Count < EVLOG_INFO_EVENTS;
                float cost = evlog_event_cost(evt, keep_info);
                if (cost > share)
                    break;
                share -= cost;
                value_budget -= cost;
                event_budget--;
                picked.Add(keep_info ? evt : evlog_without_info(evt));
            }

            DmList shown = Dm.list();
            for (int i = picked.Count - 1; i >= 0; i--)
                Dm.append(ref shown, Dm.list(picked[i]));

            Dm.append(ref track_list, Dm.list(Dm.list(
                Dm.kv("name", track.name),
                Dm.kv("ref", track.@ref),
                Dm.kv("events", shown),
                Dm.kv("info", info_pairs))));
        }
        data["tracks"] = track_list;

        await DmTask.CompletedTask;
        return data;
    }

    // the values an event takes in the window's data: its own fields, the coordinates of a path, the entries of its track info; a text counts
    // by its length, as the window's data is also capped in bytes (1 MiB for 65536 values: 16 bytes a value)
    private static float evlog_event_cost(DmList evt, bool with_info)
    {
        float cost = 12 + evlog_text_cost(evt["info"]);
        if (evt["coords"] is DmList coords)
            cost += 5 * length(coords);
        if (with_info && evt["track_info"] is DmList track_info)
        {
            foreach (DmList entry in Dm.each_cast<DmList>(track_info))
                cost += 5 + evlog_text_cost(entry["entry"]);
        }
        return cost;
    }

    private static float evlog_text_cost(object text) => text is string s ? Math.Min(s.Length, 4096) / 16f : 0;

    // the event as the window gets it for a track it does not show: a copy without the snapshot of the AI's state
    private static DmList evlog_without_info(DmList evt)
    {
        if (evt["track_info"] == null)
            return evt;
        DmList copy = evt.Copy();
        Dm.remove(ref copy, "track_info");
        return copy;
    }

    // tg: code/modules/admin/event_logger.dm:449
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        mob user = ui.user;
        // the state checks the rights when the window updates, not when an act comes in after a deadmin
        if (!Dm.truthy(check_rights_for(user.client, R_DEBUG)))
            return null;

        switch (Dm.str(action))
        {
            case "toggle_running": //Start or stop the logger
                if (Dm.truthy(running))
                    stop();
                else
                    start();
                return TRUE;

            case "toggle_category": //Enable categories
            {
                object cat = @params["name"];
                if (cat is string && categories[cat] != null)
                    categories[cat] = Dm.truthy(categories[cat]) ? FALSE : TRUE;
                return TRUE;
            }

            case "select_track": //Select a track on the timeline
                // a ref the window knows (an unknown text would only be echoed back)
                selected_ref = @params["ref"] is string selected && tracks[selected] != null ? selected : null;
                return TRUE;

            case "select_events": ///We selected events on the timeline, clear old overlays, add new ones.
            {
                var ids = @params["ids"] as DmList;
                if (ids == null || !Dm.truthy(length(ids)))
                {
                    _clear_user_overlays(user);
                    return TRUE;
                }

                DmList matched = Dm.list();
                float taken = 0;
                foreach (object id in Dm.each(ids))
                {
                    if (taken++ >= EVLOG_MAX_SELECTED)
                        break;
                    if (id is not (string or float or int))
                        continue;
                    var evt = events_by_id[Dm.text("[]", id)] as DmList;
                    if (evt != null)
                        Dm.append(ref matched, Dm.list(evt));
                }

                _apply_event_overlays(user, matched);
                return TRUE;
            }

            case "clear":
                clear();
                return TRUE;

            case "start_pick_target":
                toggle_pick_target(user);
                return TRUE;

            case "disable_evlogging":
            {
                object track_ref = @params["ref"];
                // only a ref of a track: locate() takes any text, a tag included
                if (track_ref is not string || tracks[track_ref] == null)
                    return FALSE;
                var target = Dm.locate_ref(track_ref) as datum;
                if (target == null)
                    return FALSE;
                if (!Dm.eq(await tgui_alert(user, Dm.text("Stop tracking []?", target), "Confirm", Dm.list("Stop Tracking", "Cancel")), "Stop Tracking"))
                    return FALSE;
                if (!Dm.truthy(check_rights_for(user.client, R_DEBUG)))
                    return FALSE;
                target.disable_evlogging();
                return TRUE;
            }

            case "remove_track": // Removes a track and all its events from the logger entirely, and stops tracking the datum
            {
                object track_ref = @params["ref"];
                var track = track_ref is string ? tracks[track_ref] as datum_event_logger_track : null;
                if (track == null)
                    return FALSE;
                // Remove all events from events_by_id
                foreach (DmList evt in Dm.each_cast<DmList>(track.events))
                    Dm.remove(ref events_by_id, Dm.text("[]", evt["id"]));
                // Disable evlogging on the datum if it still exists
                var target = Dm.locate_ref(track_ref) as datum;
                target?.disable_evlogging();
                // Clear overlays and deselect if this was the selected track
                _clear_user_overlays(user);
                if (Dm.eq(selected_ref, track_ref))
                    selected_ref = null;
                qdel(track);
                Dm.remove(ref tracks, track_ref);
                return TRUE;
            }

            case "teleport_to_event":
            {
                object target_id = @params["id"];
                if (target_id is not (string or float or int))
                    return FALSE;
                var found_evt = events_by_id[Dm.text("[]", target_id)] as DmList;
                if (found_evt == null)
                    return FALSE;
                object dest_x;
                object dest_y;
                object dest_z;
                object kind = found_evt["log_type"];
                if (Dm.eq(kind, EVLOG_TYPE_LOCATION) || Dm.eq(kind, EVLOG_TYPE_MAPTEXT))
                {
                    dest_x = found_evt["x"];
                    dest_y = found_evt["y"];
                    dest_z = found_evt["z"];
                }
                else if (Dm.eq(kind, EVLOG_TYPE_TURFS) || Dm.eq(kind, EVLOG_TYPE_PATH))
                {
                    var coords = found_evt["coords"] as DmList;
                    if (!Dm.truthy(length(coords)))
                        return FALSE;
                    var first = coords[1] as DmList;
                    dest_x = first["x"];
                    dest_y = first["y"];
                    dest_z = first["z"];
                }
                else if (Dm.eq(kind, EVLOG_TYPE_LINES))
                {
                    dest_x = found_evt["x1"];
                    dest_y = found_evt["y1"];
                    dest_z = found_evt["z1"];
                }
                else
                    return FALSE;
                turf dest = locate(Dm.num(dest_x), Dm.num(dest_y), Dm.num(dest_z));
                if (dest == null)
                    return FALSE;
                await user.forceMove(dest);
                return TRUE;
            }
        }
        return null;
    }
}

// tg: code/modules/admin/admin_verbs.dm:776  ADMIN_VERB(open_event_logger, R_DEBUG, "Open Event Logger", "Open the event logger interface.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_open_event_logger : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await GLOB.event_logger.ui_interact(user.mob);
    }
}

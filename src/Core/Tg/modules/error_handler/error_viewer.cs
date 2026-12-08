// Translated from tgstation (snapshot 1d99bd7f): code/modules/error_handler/error_viewer.dm, code/modules/error_handler/error_handler.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Collections.Generic;
using System.Globalization;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The viewer's three datums (error_cache, error_source, error_entry) and the counters of world/Error (error_handler.dm:1-2). BYOND hands
// world/Error an /exception; here the world's runtime sink (World.ReportRuntime, the waiting model's isolation boundary) hands a .NET
// exception, and RuntimeLog turns it into a record of the same file, line, name and description lines. The datums are built from the
// records when an admin opens the viewer, not when the runtime happens, so a runtime never allocates a datum inside the tick.
// DEVIATION(DV1042): the viewer keeps the newest RuntimeLog.MaxRecords runtimes (tg keeps all and warns above 50000), and at most
// RuntimeLog.MaxPerSource of each source (tg's error_cooldown skips the rest and counts them as skipped runtimes).
// The error_handler.dm world/Error branches for BYOND's own failures (recursion, out of resources) have no counterpart.

/// <summary>One runtime the world reported: what tg's <c>world/Error</c> gets (the exception and its description lines) and the <c>usr</c> then.</summary>
public sealed record RuntimeRecord(exception E, string[] Lines, string Timestamp, WeakReference<mob> Usr, bool Skipped);

/// <summary>The runtimes of one world, for the runtime viewer (View Runtimes).</summary>
public static class RuntimeLog
{
    /// <summary>The newest records kept.</summary>
    public const int MaxRecords = 2000;

    /// <summary>How many records of one source (file and line) are kept before the rest only count as skipped.</summary>
    public const int MaxPerSource = 50;

    private const int MaxLines = 12;

    /// <summary>Makes the world's runtimes reach the log, ahead of the host's own handling.</summary>
    public static void Install(World world)
    {
        Action<Exception> host = world.RuntimeErrorSink;
        world.RuntimeErrorSink = e =>
        {
            try { Record(world, e); }
            catch (Exception) { /* the log is a convenience: never let it fail the runtime's own report */ }
            host?.Invoke(e);
        };
    }

    // tg: code/modules/error_handler/error_handler.dm:10  world/Error
    internal static void Record(World world, Exception e)
    {
        TgState state = TgState.Of(world);
        state.total_runtimes++;
        exception exc = ToException(e, out string[] lines);
        string source = exc.file + ":" + exc.line.ToString(CultureInfo.InvariantCulture);
        int seen = state.runtime_source_counts.TryGetValue(source, out int n) ? n + 1 : 1;
        state.runtime_source_counts[source] = seen;
        if (seen > MaxPerSource)
        {
            state.total_runtimes_skipped++;
            return;
        }
        mob usr = world.usr as mob;
        state.runtime_records.Add(new RuntimeRecord(exc, lines, Dm.text("[]", round_timestamp()),
            usr == null ? null : new WeakReference<mob>(usr), false));
        if (state.runtime_records.Count > MaxRecords)
        {
            state.runtime_records.RemoveAt(0);
            state.runtime_records_evicted++;
        }
    }

    // the BYOND /exception of a .NET exception: name its message, file and line the first frame with a source file, desc the frames
    private static exception ToException(Exception e, out string[] lines)
    {
        var frames = new List<string>();
        string file = e.GetType().Name;
        float line = 0;
        bool located = false;
        if (e is DmRuntimeException { DmFile: not null } dm)
        {
            file = dm.DmFile;
            line = dm.DmLine;
            located = true;
        }
        foreach (string raw in (e.StackTrace ?? "").Split('\n'))
        {
            string frame = raw.Trim();
            if (!frame.StartsWith("at ", StringComparison.Ordinal) || frame.Contains("DmTaskAwaiter", StringComparison.Ordinal) || frame.Contains(" System.", StringComparison.Ordinal))
                continue;
            int src = frame.IndexOf(" in ", StringComparison.Ordinal);
            if (src > 0)
            {
                string path = frame[(src + 4)..];
                int repo = path.IndexOf("/src/", StringComparison.Ordinal);
                if (repo < 0)
                    repo = path.IndexOf("\\src\\", StringComparison.Ordinal);
                if (repo >= 0)
                    path = path[(repo + 1)..];
                path = path.Replace('\\', '/');
                int colon = path.LastIndexOf(":line ", StringComparison.Ordinal);
                if (!located && colon > 0 && path.StartsWith("src/Core/Tg/", StringComparison.Ordinal) && int.TryParse(path.AsSpan(colon + 6), NumberStyles.Integer, CultureInfo.InvariantCulture, out int l))
                {
                    file = path[..colon];
                    line = l;
                    located = true;
                }
                frame = frame[..src] + " in " + path.Replace(":line ", ":", StringComparison.Ordinal);
            }
            frames.Add(frame);
            if (frames.Count == MaxLines)
                break;
        }
        lines = frames.ToArray();
        return new exception { name = e.GetType().Name + ": " + e.Message, file = file, line = line, desc = string.Join("\n", lines) };
    }
}

public sealed partial class TgState
{
    // tg: code/modules/error_handler/error_handler.dm:1  GLOBAL_VAR_INIT(total_runtimes, GLOB.total_runtimes || 0)
    [NotHashed] internal int total_runtimes;

    // tg: code/modules/error_handler/error_handler.dm:2  GLOBAL_VAR_INIT(total_runtimes_skipped, 0)
    [NotHashed] internal int total_runtimes_skipped;

    [NotHashed] internal readonly List<RuntimeRecord> runtime_records = new();

    /// <summary>How many records RuntimeLog dropped from the front of <see cref="runtime_records"/>.</summary>
    [NotHashed] internal int runtime_records_evicted;

    [NotHashed] internal readonly Dictionary<string, int> runtime_source_counts = new();
}

// tg: code/modules/error_handler/error_viewer.dm:10  GLOBAL_DATUM_INIT(error_cache, /datum/error_viewer/error_cache, new)
public partial class datum_controller_global_vars : datum_controller
{
    // tg: code/modules/error_handler/error_viewer.dm:10
    public datum_error_viewer_error_cache error_cache;

    // tg: code/modules/error_handler/error_viewer.dm:10  (GLOBAL_MANAGED(error_cache, new /datum/error_viewer/error_cache), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalerror_cache()
    {
        error_cache = Dm.@new<datum_error_viewer_error_cache>();
        Dm.append(ref gvars_datum_init_order, "error_cache");
    }
}

// tg: code/modules/error_handler/error_viewer.dm:25
public partial class datum_error_viewer : datum
{
    /// The name with its wall-clock timestamp: kept out of the state hash, which holds the name without it.
    [NotHashed] internal string label;

    // tg: code/modules/error_handler/error_viewer.dm:28
    public virtual void browse_to(client user = null, object html = null)
    {
        var browser = Dm.@new<datum_browser>(user.mob, "error_viewer", null, 600, 400);
        browser.set_content(html);
        browser.set_head_content("""
	<style>
	.runtime
	{
		background-color: #171717;
		border: solid 1px #202020;
		font-family: "Courier New";
		padding-left: 10px;
		color: #CCCCCC;
	}
	.runtime_line
	{
		margin-bottom: 10px;
		display: inline-block;
	}
	</style>
	""");
        browser.open();
    }

    // tg: code/modules/error_handler/error_viewer.dm:51
    public virtual string build_header(datum_error_viewer back_to = null, object linear = null)
    {
        // Common starter HTML for show_to
        string dot = "";
        if (back_to != null)
            dot += back_to.make_link("<b>&lt;&lt;&lt;</b>", null, linear);
        dot += Dm.text("[]<br><br>", make_link("Refresh"));
        return dot;
    }

    // tg: code/modules/error_handler/error_viewer.dm:60
    public virtual void show_to(client user = null, datum_error_viewer back_to = null, object linear = null)
    {
        // Specific to each child type
    }

    // tg: code/modules/error_handler/error_viewer.dm:64
    public virtual string make_link(object linktext = null, datum_error_viewer back_to = null, object linear = null)
    {
        string back_to_param = "";
        if (!Dm.truthy(linktext))
            linktext = label ?? name;

        if (back_to != null)
            back_to_param = Dm.text(";viewruntime_backto=[]", REF(back_to));

        if (Dm.truthy(linear))
            back_to_param += ";viewruntime_linear=1";

        return Dm.text("<a href='byond://?_src_=holder;[];viewruntime=[][]'>[]</a>", HrefToken(), REF(this), back_to_param, linktext);
    }
}

// tg: code/modules/error_handler/error_viewer.dm:77
public partial class datum_error_viewer_error_cache : datum_error_viewer
{
    /// How many records were ever turned into entries before the first one still held (counts the records RuntimeLog evicted).
    [NotHashed] private int first_record;

    // tg: code/modules/error_handler/error_viewer.dm:82  the sources and entries come from the world's runtime records (DEVIATION(DV1042));
    // only the records new since the last call become datums, and the entries of evicted records are dropped, so open links stay valid
    private void sync_from_records()
    {
        TgState state = TgState.Current;
        RuntimeRecord[] records = state.runtime_records.ToArray();
        int evicted = state.runtime_records_evicted;
        while (errors.Count > 0 && first_record < evicted)
        {
            var entry = errors[1] as datum_error_viewer_error_entry;
            errors.Cut(1, 2);
            if (entry?.error_source != null)
            {
                Dm.remove(entry.error_source.errors, entry);
                if (entry.error_source.errors.Count == 0)
                {
                    foreach (object key in Dm.each(error_sources))
                    {
                        if (error_sources[key] == entry.error_source)
                        {
                            error_sources.Remove(key);
                            break;
                        }
                    }
                }
            }
            first_record++;
        }
        if (errors.Count == 0)
            first_record = Math.Max(first_record, evicted);
        for (int i = first_record + errors.Count - evicted; i < records.Length; i++)
            log_error(records[i].E, records[i].Lines, records[i].Usr, records[i].Timestamp);
    }

    // tg: code/modules/error_handler/error_viewer.dm:82
    public override void show_to(client user = null, datum_error_viewer back_to = null, object linear = null)
    {
        sync_from_records();
        string html = build_header();
        html += Dm.text("<b>[]</b> runtimes, <b>[]</b> skipped<br><br>", TgState.Current.total_runtimes, TgState.Current.total_runtimes_skipped);
        if (!Dm.truthy(linear))
        {
            html += Dm.text("organized | []<hr>", make_link("linear", null, 1));
            foreach (object erroruid in Dm.each(error_sources))
            {
                var error_source = error_sources[erroruid] as datum_error_viewer_error_source;
                html += Dm.text("[]<br>", error_source.make_link(null, this));
            }
        }
        else
        {
            html += Dm.text("[] | linear<hr>", make_link("organized", null));
            foreach (datum_error_viewer_error_entry error_entry in Dm.each<datum_error_viewer_error_entry>(errors))
                html += Dm.text("[]<br>", error_entry.make_link(null, this, 1));
        }

        browse_to(user, html);
    }

    // tg: code/modules/error_handler/error_viewer.dm:103
    public virtual void log_error(exception e = null, DmList desclines = null, WeakReference<mob> usr_ref = null, string timestamp = null)
    {
        if (e == null)
            return; // Abnormal exception, don't even bother

        string erroruid = Dm.text("[][]", e.file, e.line);
        var error_source = error_sources[erroruid] as datum_error_viewer_error_source;
        if (error_source == null)
        {
            error_source = Dm.@new<datum_error_viewer_error_source>(e, timestamp);
            error_sources[erroruid] = error_source;
        }

        var error_entry = Dm.@new<datum_error_viewer_error_entry>(e, desclines, 0, usr_ref, timestamp);
        error_entry.error_source = error_source;
        Dm.append(errors, error_entry);
        Dm.append(error_source.errors, error_entry);
    }

    // the same, from a record's description lines
    internal void log_error(exception e, string[] desclines, WeakReference<mob> usr_ref, string timestamp)
        => log_error(e, Dm.list(desclines), usr_ref, timestamp);
}

// tg: code/modules/error_handler/error_viewer.dm:129
public partial class datum_error_viewer_error_source : datum_error_viewer
{
    // tg: code/modules/error_handler/error_viewer.dm:132
    public override async DmTask New(params object[] __extra)
    {
        var e = Dm.arg(__extra, 0) as exception;
        string timestamp = Dm.arg(__extra, 1) as string ?? Dm.str(server_timestamp());
        if (e == null)
        {
            name = Dm.text("\\[[]] Uncaught exceptions", "");
            label = Dm.text("\\[[]] Uncaught exceptions", timestamp);
            return;
        }

        name = Dm.text("<b>\\[[]]</b> Runtime in <b>[]</b>, line <b>[]</b>: <b>[]</b>", "", e.file, e.line, html_encode(e.name));
        label = Dm.text("<b>\\[[]]</b> Runtime in <b>[]</b>, line <b>[]</b>: <b>[]</b>", timestamp, e.file, e.line, html_encode(e.name));
        await DmTask.CompletedTask;
    }

    // tg: code/modules/error_handler/error_viewer.dm:139
    public override void show_to(client user = null, datum_error_viewer back_to = null, object linear = null)
    {
        back_to ??= GLOB.error_cache;

        string html = build_header(back_to);
        foreach (datum_error_viewer_error_entry error_entry in Dm.each<datum_error_viewer_error_entry>(errors))
            html += Dm.text("[]<br>", error_entry.make_link(null, this));

        browse_to(user, html);
    }
}

// tg: code/modules/error_handler/error_viewer.dm:150
public partial class datum_error_viewer_error_entry : datum_error_viewer
{
    /// Who was <c>usr</c> when it happened (tg keeps a REF, which a viewer dropped by garbage collection no longer finds).
    private WeakReference<mob> usr_mob;

    // tg: code/modules/error_handler/error_viewer.dm:157
    public override async DmTask New(params object[] __extra)
    {
        var e = Dm.arg(__extra, 0) as exception;
        var desclines = Dm.arg(__extra, 1) as DmList;
        float skip_count = Dm.num(Dm.arg(__extra, 2));
        usr_mob = Dm.arg(__extra, 3) as WeakReference<mob>;
        string timestamp = Dm.arg(__extra, 4) as string ?? Dm.str(server_timestamp());
        if (e == null)
        {
            name = Dm.text("<b>\\[[]]</b> Uncaught exception: <b>[]</b>", "", html_encode(null));
            label = Dm.text("<b>\\[[]]</b> Uncaught exception: <b>[]</b>", timestamp, html_encode(null));
            return;
        }

        if (Dm.truthy(skip_count))
        {
            name = Dm.text("\\[[]] Skipped [] runtimes in [],[].", "", skip_count, e.file, e.line);
            label = Dm.text("\\[[]] Skipped [] runtimes in [],[].", timestamp, skip_count, e.file, e.line);
            is_skip_count = TRUE;
            return;
        }

        name = Dm.text("<b>\\[[]]</b> Runtime in <b>[]</b>, line <b>[]</b>: <b>[]</b>", "", e.file, e.line, html_encode(e.name));
        label = Dm.text("<b>\\[[]]</b> Runtime in <b>[]</b>, line <b>[]</b>: <b>[]</b>", timestamp, e.file, e.line, html_encode(e.name));
        exc = e;
        if (desclines != null)
        {
            foreach (object line in Dm.each(desclines))
            {
                // There's probably a better way to do this than non-breaking spaces...
                desc += Dm.text("<span class='runtime_line'>[]</span><br>", html_encode(line));
            }
        }

        if (usr_mob != null && usr_mob.TryGetTarget(out mob who))
        {
            usr_ref = Dm.text("[]", REF(who));
            usr_loc = get_turf(who) as turf;
        }
        await DmTask.CompletedTask;
    }

    // tg: code/modules/error_handler/error_viewer.dm:176
    public override void show_to(client user = null, datum_error_viewer back_to = null, object linear = null)
    {
        back_to ??= error_source;

        string html = build_header(back_to, linear);
        html += Dm.text("[]<div class='runtime'>[]</div>", label ?? name, desc);
        if (Dm.truthy(usr_ref))
        {
            html += Dm.text("<br><b>usr</b>: <a href='byond://?_src_=vars;[];Vars=[]'>VV</a>", HrefToken(), usr_ref);
            html += Dm.text(" <a href='byond://?_src_=holder;[];adminplayeropts=[]'>PP</a>", HrefToken(), usr_ref);
            html += Dm.text(" <a href='byond://?_src_=holder;[];adminplayerobservefollow=[]'>Follow</a>", HrefToken(), usr_ref);
            if (usr_loc != null)
            {
                html += Dm.text("<br><b>usr.loc</b>: <a href='byond://?_src_=vars;[];Vars=[]'>VV</a>", HrefToken(), REF(usr_loc));
                html += Dm.text(" <a href='byond://?_src_=holder;[];adminplayerobservecoodjump=1;X=[];Y=[];Z=[]'>JMP</a>", HrefToken(), usr_loc.x, usr_loc.y, usr_loc.z);
            }
        }

        browse_to(user, html);
    }

    // tg: code/modules/error_handler/error_viewer.dm:193
    public override string make_link(object linktext = null, datum_error_viewer back_to = null, object linear = null)
        => Dm.truthy(is_skip_count) ? name : base.make_link(linktext, back_to, linear);
}

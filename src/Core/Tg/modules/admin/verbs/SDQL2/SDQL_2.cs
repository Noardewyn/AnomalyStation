// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/SDQL2/SDQL_2.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file, with the stat panel's SDQL2 tab (generate_stat and the three /obj/effect/statclick types). The chat line that starts a
// query also carries the tab's halt, run, delete and view actions as links, which open the same procs.
// The query is the admin's own: its text and the objects it prints are html-encoded for the admins' chat and the result window.
//
// DEVIATION(DV1054): tg's CHECK_TICK reads the real tick usage, and the port's is virtual (DV33), so it never yields. The query counts its own
// work (a unit per object looked at, more per object a call, an update or a delete is run on) and yields a tick every
// SDQL2_WORK_PER_TICK units (ten times as many for a high priority query), the way tg yields when the tick is used up. The waiting loop
// of SDQL2_query sleeps a tick between looks at its queries. A query whose admin left or lost the debug right is halted at its next yield
// (tg lets it go on). A runtime in the query leaves it in the error state with the runtime reported to the admin (tg leaves a thread dead in the
// middle of a state and SDQL2_query waits for it for ever). The query text is bounded, a query nested deeper than the stack allows is a
// parse error or, when it is only too deep to print, an error that deletes the queries made, the queries kept (autogc off, halted, errored)
// are bounded, and the printed result is bounded.

public sealed partial class TgState
{
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:316  /datum/sdql2_query var/static/id_assign = 1
    internal float datum_sdql2_query__id_assign = 1;

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:521  Run()'s var/static/result_offset = 0
    internal float datum_sdql2_query__result_offset;
}

public partial class datum_controller_global_vars
{
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:308  GLOBAL_LIST_INIT(sdql2_queries, GLOB.sdql2_queries || list())
    public DmList sdql2_queries;

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:308
    public virtual void InitGlobalsdql2_queries()
    {
        sdql2_queries = Dm.truthy(sdql2_queries) ? sdql2_queries : Dm.list();
        Dm.append(ref gvars_datum_init_order, "sdql2_queries");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:309  GLOBAL_DATUM_INIT(sdql2_vv_statobj, /obj/effect/statclick/sdql2_vv_all, new(null, "VIEW VARIABLES (all)", null))
    public obj_effect_statclick_sdql2_vv_all sdql2_vv_statobj;

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:309
    public virtual void InitGlobalsdql2_vv_statobj()
    {
        sdql2_vv_statobj = Dm.@new<obj_effect_statclick_sdql2_vv_all>(null, "VIEW VARIABLES (all)", null);
        Dm.append(ref gvars_datum_init_order, "sdql2_vv_statobj");
    }
}

// tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:198  ADMIN_VERB(sdql2_query, R_DEBUG, "SDQL2 Query", "Run a SDQL2 query.", ADMIN_CATEGORY_DEBUG)
public partial class datum_admin_verb_sdql2_query : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_sdql2_query), "/datum/admin_verb/sdql2_query/proc/__avd_do_verb", "query_text", VERB_ARG_TYPE_MESSAGE, null, VERB_ARG_SOURCE_INPUT);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // the text prompt html-encodes what the admin types (its quotes and < >): the query is the typed text
        string query_text = html_decode(Dm.str(structured_args["query_text"]));
        object prompt = await tgui_alert(user, "Run SDQL2 Query?", "SDQL2", Dm.list("Yes", "Cancel"));
        if (!Dm.eq(prompt, "Yes") || !Dm.truthy(check_rights_for(user, R_DEBUG)))
            return;
        DmList results = await Dm.world.SDQL2_query(query_text, key_name_admin(user), Dm.text("[]", key_name(user))) as DmList;
        if (Dm.eq(Dm.length(results), 3))
        {
            for (float I = 1; I <= 3; I++)
                to_chat(user, span_admin(Dm.str(results[I])), confidential: TRUE);
        }
        // SSblackbox.record_feedback("nested tally", "SDQL query", 1, list(user.ckey, query_text)): the blackbox is not translated
    }
}

public partial class datum_sdql2_query : datum
{
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:93  the states and options (#defines of the file, 11.4)
    public const float SDQL2_STATE_ERROR = 0;
    public const float SDQL2_STATE_IDLE = 1;
    public const float SDQL2_STATE_PRESEARCH = 2;
    public const float SDQL2_STATE_SEARCHING = 3;
    public const float SDQL2_STATE_EXECUTING = 4;
    public const float SDQL2_STATE_SWITCHING = 5;
    public const float SDQL2_STATE_HALTING = 6;

    public const float SDQL2_OPTION_SELECT_OUTPUT_SKIP_NULLS = 1 << 0;
    public const float SDQL2_OPTION_BLOCKING_CALLS = 1 << 1;
    public const float SDQL2_OPTION_HIGH_PRIORITY = 1 << 2; //High priority SDQL query, allow using almost all of the tick.
    public const float SDQL2_OPTION_DO_NOT_AUTOGC = 1 << 3;
    public const float SDQL2_OPTION_SEQUENTIAL = 1 << 4;

    public const float SDQL2_OPTIONS_DEFAULT = SDQL2_OPTION_SELECT_OUTPUT_SKIP_NULLS;

    /// The work a query does in a tick before it yields, and a high priority query's.
    public const float SDQL2_WORK_PER_TICK = 1000;
    public const float SDQL2_WORK_PER_TICK_HIGH = 10000;

    /// The work of running a call, an update or a delete on one object (the objects they look at cost one unit).
    public const float SDQL2_WORK_PER_ACTION = 25;

    /// The longest query text and the most queries a world keeps (the queries kept with autogc off, the halted and the errored).
    public const int MAX_QUERY_LENGTH = 16384;
    public const int MAX_KEPT_QUERIES = 100;

    /// The most objects the printed result lists, the most entries of a printed list and the deepest list printed.
    public const int MAX_PRINTED_OBJECTS = 10000;
    private const int MAX_PRINTED_LIST_ENTRIES = 1000;
    private const int MAX_PRINTED_DEPTH = 8;

    /// The most characters the printed result of one query holds, nested lists and values included.
    public const int MAX_OUTPUT_CHARS = 1000000;

    // the vars that are a number or a list in tg (the generated block types them as the list)
    public object obj_count_all;
    public object obj_count_eligible;

    // the work done since the last yield
    private float sdql2_work;

    // the ckey of the admin whose mob made the query (null for the proc call handler's)
    private string owner_ckey;

    private bool SDQL2_IS_RUNNING() => state == SDQL2_STATE_EXECUTING || state == SDQL2_STATE_SEARCHING || state == SDQL2_STATE_SWITCHING || state == SDQL2_STATE_PRESEARCH;

    // SDQL2_HALT_CHECK: true (after leaving the halting state) when the query is not running any more
    private bool SDQL2_HALT_CHECK()
    {
        if (!SDQL2_IS_RUNNING())
        {
            state = SDQL2_STATE_HALTING;
            return true;
        }
        return false;
    }

    // SDQL2_STAGE_SWITCH_CHECK: true when the stage ends the run (halted); any other state but switching is fatal
    private bool SDQL2_STAGE_SWITCH_CHECK()
    {
        if (state != SDQL2_STATE_SWITCHING)
        {
            if (state == SDQL2_STATE_HALTING)
            {
                state = SDQL2_STATE_IDLE;
                return true;
            }
            state = SDQL2_STATE_ERROR;
            throw Dm.CRASH("SDQL2 fatal error", "code/modules/admin/verbs/SDQL2/SDQL_2.dm", 90);
        }
        return false;
    }

    // SDQL2_TICK_CHECK (see the file's header): yields the tick when the work of this tick is used up
    private async DmTask SDQL2_TICK_CHECK(float work = 1)
    {
        sdql2_work += work;
        if (sdql2_work < (Dm.truthy(Dm.bitand(options, SDQL2_OPTION_HIGH_PRIORITY)) ? SDQL2_WORK_PER_TICK_HIGH : SDQL2_WORK_PER_TICK))
            return;
        sdql2_work = 0;
        // the admin who made the query, found by ckey: aghosting or possessing changes the admin's mob, not the admin
        if (SDQL2_IS_RUNNING() && owner_ckey != null && !(GLOB.directory[owner_ckey] is client admin && Dm.truthy(check_rights_for(admin, R_DEBUG))))
        {
            message_admins(Dm.text("SDQL query #[] was halted: its admin [] has left or lost the debug right.", id, owner_ckey));
            state = SDQL2_STATE_HALTING;
        }
        await sleep(world.tick_lag);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:342
    [DmParams("tree", "SU", "admin_interact", "_options", "finished_qdel")]
    public override async DmTask New(params object[] __extra)
    {
        DmList tree = Dm.arg(__extra, 0) as DmList;
        object SU = Dm.arg(__extra, 1) ?? FALSE;
        object admin_interact = Dm.arg(__extra, 2) ?? TRUE;
        object _options = Dm.arg(__extra, 3) ?? SDQL2_OPTIONS_DEFAULT;
        object finished_qdel = Dm.arg(__extra, 4) ?? FALSE;
        if (Dm.truthy(IsAdminAdvancedProcCall()) || !Dm.truthy(LAZYLEN(tree)))
        {
            qdel(this);
            return;
        }
        Dm.append(ref GLOB.sdql2_queries, this);
        owner_ckey = usr?.ckey;
        superuser = Dm.num(SU);
        allow_admin_interact = Dm.num(admin_interact);
        query_tree = tree;
        options = Dm.num(_options);
        id = TgState.Current.datum_sdql2_query__id_assign++;
        qdel_on_finish = Dm.num(finished_qdel);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:354
    public override object Destroy(float? force = null)
    {
        state = SDQL2_STATE_HALTING;
        query_tree = null;
        obj_count_all = null;
        obj_count_eligible = null;
        obj_count_finished = null;
        select_text = null;
        select_refs = null;
        Dm.remove(ref GLOB.sdql2_queries, this);
        return base.Destroy(force);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:365
    public virtual object get_query_text()
    {
        DmList @out = Dm.list();
        recursive_list_print(@out, query_tree);
        return @out.Join("");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:406
    public virtual object text_state()
    {
        if (state == SDQL2_STATE_ERROR)
            return "###ERROR";
        if (state == SDQL2_STATE_IDLE)
            return "####IDLE";
        if (state == SDQL2_STATE_PRESEARCH)
            return "PRESEARCH";
        if (state == SDQL2_STATE_SEARCHING)
            return "SEARCHING";
        if (state == SDQL2_STATE_EXECUTING)
            return "EXECUTING";
        if (state == SDQL2_STATE_SWITCHING)
            return "SWITCHING";
        if (state == SDQL2_STATE_HALTING)
            return "##HALTING";
        return null;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:423
    public virtual object generate_stat()
    {
        if (!Dm.truthy(allow_admin_interact))
            return null;
        if (delete_click == null)
            delete_click = Dm.@new<obj_effect_statclick_SDQL2_delete>(null, "INITIALIZING", this);
        if (action_click == null)
            action_click = Dm.@new<obj_effect_statclick_SDQL2_action>(null, "INITIALIZNG", this);
        DmList L = Dm.list();
        L.Add(Dm.list(Dm.list(Dm.text("[] ", id), delete_click.update(Dm.text("DELETE QUERY | STATE : [] | ALL/ELIG/FIN []/[]/[] - []", text_state(),
            CountText(obj_count_all), CountText(obj_count_eligible), CountText(obj_count_finished), get_query_text())).name, REF(delete_click))));
        L.Add(Dm.list(Dm.list(" ", action_click.update(SDQL2_IS_RUNNING() ? "HALT" : "RUN").name, REF(action_click))));
        return L;
    }

    // generate_stat's [islist(x)? length(x) : (isnull(x)? "0" : x)]
    private static object CountText(object count) => count is DmList list ? list.len : count ?? "0";

    /// The admin links of the query's chat line, the stat panel's SDQL2 actions in chat (Topic's sdql2 key).
    public virtual string admin_links()
    {
        if (usr?.client == null) // the links are the admin's: a userless query has none to give them to
            return "";
        string href = Dm.text("byond://?_src_=holder;[];sdql2_query=[];sdql2=", HrefToken(), REF(this));
        return Dm.text("<a href='[]halt'>HALT</a> <a href='[]run'>RUN</a> <a href='[]delete'>DELETE</a> <a href='[]vv'>VIEW ALL</a>", href, href, href, href);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:438
    public virtual void delete_click__proc()
    {
        admin_del(usr);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:441
    public virtual void action_click__proc()
    {
        if (SDQL2_IS_RUNNING())
            admin_halt(usr);
        else
            admin_run(usr);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:447
    public virtual void admin_halt(object user = null)
    {
        user ??= usr;
        if (!SDQL2_IS_RUNNING())
            return;
        string msg = Dm.text("[] has halted query #[]", key_name(user), id);
        message_admins(msg);
        log_admin(msg);
        state = SDQL2_STATE_HALTING;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:455
    public virtual void admin_run(mob user = null)
    {
        user ??= usr;
        if (SDQL2_IS_RUNNING())
            return;
        string msg = Dm.text("[] has (re)started query #[]", key_name(user), id);
        message_admins(msg);
        log_admin(msg);
        show_next_to_key = user.ckey;
        ARun();
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:464
    public virtual void admin_del(object user = null)
    {
        user ??= usr;
        string msg = Dm.text("[] has stopped + deleted query #[]", key_name(user), id);
        message_admins(msg);
        log_admin(msg);
        qdel(this);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:470
    public virtual void set_option(object name = null, object value = null)
    {
        switch (Dm.str(name))
        {
            case "select":
                switch (Dm.str(value))
                {
                    case "force_nulls":
                        options = Dm.num(Dm.bitand(options, Dm.bitnot(SDQL2_OPTION_SELECT_OUTPUT_SKIP_NULLS)));
                        break;
                }
                break;
            case "proccall":
                switch (Dm.str(value))
                {
                    case "blocking":
                        options = Dm.num(Dm.bitor(options, SDQL2_OPTION_BLOCKING_CALLS));
                        break;
                }
                break;
            case "priority":
                switch (Dm.str(value))
                {
                    case "high":
                        options = Dm.num(Dm.bitor(options, SDQL2_OPTION_HIGH_PRIORITY));
                        break;
                }
                break;
            case "autogc":
                switch (Dm.str(value))
                {
                    case "keep_alive":
                        options = Dm.num(Dm.bitor(options, SDQL2_OPTION_DO_NOT_AUTOGC));
                        break;
                }
                break;
            case "sequential":
                switch (Dm.str(value))
                {
                    case "true":
                        options = Dm.num(Dm.bitor(options, SDQL2_OPTION_SEQUENTIAL));
                        break;
                }
                break;
        }
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:493
    public virtual void ARun()
    {
        Waiting.Detach(Run());
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:496  (a runtime of the run leaves the query in the error state, see the file's header)
    public virtual async DmTask<object> Run()
    {
        try
        {
            return await run_stages();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            state = SDQL2_STATE_ERROR;
            World.Current.ReportRuntime(e);
            mob owner = usr;
            if (owner != null)
                to_chat(owner, span_danger(Dm.text("SDQL2: query #[] errored: []", id, html_encode(e.Message))), confidential: TRUE);
            return FALSE;
        }
    }

    private async DmTask<object> run_stages()
    {
        object dot = null;
        if (SDQL2_IS_RUNNING())
            return FALSE;
        if (Dm.truthy(query_tree["options"]))
        {
            DmList query_options = query_tree["options"] as DmList;
            foreach (object name in Dm.each(query_options))
            {
                object value = query_options[name];
                set_option(name, value);
            }
        }
        select_refs = Dm.list();
        select_text = null;
        obj_count_all = 0;
        obj_count_eligible = 0;
        obj_count_finished = 0;
        sdql2_work = 0;
        start_time = REALTIMEOFDAY();

        state = SDQL2_STATE_PRESEARCH;
        DmList search_tree = PreSearch() as DmList;
        if (SDQL2_STAGE_SWITCH_CHECK())
            return FALSE;

        state = SDQL2_STATE_SEARCHING;
        object found = await Search(search_tree);
        if (SDQL2_STAGE_SWITCH_CHECK())
            return FALSE;

        state = SDQL2_STATE_EXECUTING;
        await Execute(found as DmList);
        if (SDQL2_STAGE_SWITCH_CHECK())
            return FALSE;

        end_time = REALTIMEOFDAY();
        state = SDQL2_STATE_IDLE;
        finished = TRUE;
        dot = TRUE;
        if (Dm.truthy(show_next_to_key))
        {
            client C = GLOB.directory[show_next_to_key] as client;
            if (C != null)
            {
                mob showmob = C.mob;
                to_chat(showmob, Dm.text("<span class='admin'>SDQL query results: []<br>" +
                    "SDQL query completed: [] objects selected by path, and " +
                    "[]<br>" +
                    "SDQL query took [] to complete.</span>",
                    html_encode(get_query_text()),
                    obj_count_all is DmList all_list ? all_list.Count : obj_count_all,
                    Dm.truthy(where_switched) ? Dm.text("[] objects executed on after WHERE keyword selection.", obj_count_eligible is DmList eligible_list ? eligible_list.Count : obj_count_eligible) : "",
                    DisplayTimeText(Dm.num(end_time) - Dm.num(start_time))), confidential: TRUE);
                if (Dm.truthy(Dm.length(select_text)))
                {
                    object text = select_text is DmList text_list ? text_list.Join("") : select_text;
                    float result_offset = TgState.Current.datum_sdql2_query__result_offset++ % 10; // bounded (tg counts on: one more window each time)
                    ClientSeam.Browse(showmob, Dm.text("<!DOCTYPE html><html><head><meta http-equiv='Content-Type' content='text/html; charset=UTF-8'><meta http-equiv='X-UA-Compatible' content='IE=edge'></head><body>[]</body></html>", text), Dm.text("window=SDQL-result-[]", result_offset)); // HTML_SKELETON(text)
                }
            }
        }
        show_next_to_key = null;
        if (Dm.truthy(qdel_on_finish))
            qdel(this);
        return dot;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:542
    public virtual object PreSearch()
    {
        object dot = null;
        if (SDQL2_HALT_CHECK())
            return FALSE;
        switch (Dm.str(query_tree[1f]))
        {
            case "explain":
                SDQL_testout(query_tree["explain"] as DmList);
                state = SDQL2_STATE_HALTING;
                return null;
            case "call":
                dot = query_tree["on"];
                break;
            case "select":
            case "delete":
            case "update":
                dot = query_tree[query_tree[1f]];
                break;
        }
        state = SDQL2_STATE_SWITCHING;
        return dot;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:555
    public virtual async DmTask<object> Search(DmList tree = null)
    {
        if (SDQL2_HALT_CHECK())
            return FALSE;
        object type = tree[1f];
        DmList from = tree[2f] as DmList;
        object objs = await SDQL_from_objs(from);
        await SDQL2_TICK_CHECK();
        if (SDQL2_HALT_CHECK())
            return FALSE;
        objs = await SDQL_get_all(type, objs);
        await SDQL2_TICK_CHECK();
        if (SDQL2_HALT_CHECK())
            return FALSE;
        DmList objs_list = objs as DmList;

        // 1 and 2 are type and FROM.
        float i = 3;
        while (i <= tree.len)
        {
            object key = tree[i++];
            DmList expression = tree[i++] as DmList;
            switch (Dm.str(key))
            {
                case "map":
                    for (float j = 1; j <= objs_list.len; j++)
                    {
                        object x = objs_list[j];
                        objs_list[j] = await SDQL_expression(x, expression);
                        await SDQL2_TICK_CHECK();
                        if (SDQL2_HALT_CHECK())
                            return FALSE;
                    }
                    break;

                case "where":
                    where_switched = TRUE;
                    DmList @out = Dm.list();
                    obj_count_eligible = @out;
                    foreach (object x in Dm.each(objs_list))
                    {
                        if (Dm.truthy(await SDQL_expression(x, expression)))
                            Dm.append(@out, x);
                        await SDQL2_TICK_CHECK();
                        if (SDQL2_HALT_CHECK())
                            return FALSE;
                    }
                    objs_list = @out;
                    break;
            }
        }
        if (obj_count_eligible is DmList)
            obj_count_eligible = objs_list.len;
        else
            obj_count_eligible = obj_count_all;
        state = SDQL2_STATE_SWITCHING;
        return objs_list;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:596
    public virtual async DmTask<object> SDQL_from_objs(DmList tree = null)
    {
        if (Dm.truthy(IsAdminAdvancedProcCall()))
        {
            if (Dm.@in("world", tree))
            {
                string text = Dm.text("[] attempted to grab world with a procedure call to a SDQL datum.", key_name(usr));
                message_admins(text);
                log_admin(text);
                return null;
            }
        }
        if (Dm.@in("world", tree))
            return Dm.world;
        return await SDQL_expression(Dm.world, tree);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:607
    public virtual async DmTask<object> SDQL_get_all(object type = null, object location = null)
    {
        DmList @out = Dm.list();
        obj_count_all = @out;

        // If only a single object got returned, wrap it into a list so the for loops run on it.
        if (location is not DmList && location is not DmWorld)
            location = Dm.list(new object[] { location });

        if (Dm.eq(type, "*"))
        {
            foreach (object i in Dm.each(location))
            {
                if (sdql_isdatum(i) && i is datum d && (Dm.truthy(d.can_vv_get()) || Dm.truthy(superuser)))
                    Dm.append(@out, d);
                await SDQL2_TICK_CHECK();
                if (SDQL2_HALT_CHECK())
                    return FALSE;
            }
            return @out;
        }
        if (type is string type_text)
            type = text2path(type_text);
        DmList typecache = typecacheof(type) as DmList;

        bool completed;
        if (Dm.ispath(type, typeof(mob)))
            completed = await get_all_of<mob>(location, typecache, @out, false);
        else if (Dm.ispath(type, typeof(turf)))
            completed = await get_all_of<turf>(location, typecache, @out, false);
        else if (Dm.ispath(type, typeof(obj)))
            completed = await get_all_of<obj>(location, typecache, @out, false);
        else if (Dm.ispath(type, typeof(area)))
            completed = await get_all_of<area>(location, typecache, @out, false);
        else if (Dm.ispath(type, typeof(atom)))
            completed = await get_all_of<atom>(location, typecache, @out, false);
        else if (Dm.ispath(type, typeof(datum)))
            completed = await get_all_of<datum>(location, typecache, @out, location is DmWorld); //snowflake for byond shortcut
        else
            completed = true;
        if (!completed)
            return FALSE;
        obj_count_all = @out.len;
        return @out;
    }

    // the loop of one branch of SDQL_get_all: the objects of the type in the location (every datum of the world, atoms not among them, when
    // it is the world's)
    private async DmTask<bool> get_all_of<T>(object location, DmList typecache, DmList @out, bool world_datums) where T : datum
    {
        // for(var/datum/d) is a loop over the world's datums that are no atoms (the byond trick the comment of tg names)
        DmEach<T> objects = world_datums ? Dm.each<T>() : Dm.each<T>(location);
        foreach (T d in objects)
        {
            if (Dm.truthy(typecache[d.type]) && sdql_isdatum(d) && (Dm.truthy(d.can_vv_get()) || Dm.truthy(superuser)))
                Dm.append(@out, d);
            await SDQL2_TICK_CHECK();
            if (SDQL2_HALT_CHECK())
                return false;
        }
        return true;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:678
    public virtual async DmTask<object> Execute(DmList found = null)
    {
        if (SDQL2_HALT_CHECK())
            return FALSE;
        select_refs = Dm.list();
        select_text = Dm.list();
        switch (Dm.str(query_tree[1f]))
        {
            case "call":
                foreach (object i in Dm.each(found))
                {
                    if (!sdql_isdatum(i))
                        continue;
                    await Dm.world.SDQL_var(i, (query_tree["call"] as DmList)[1f] as DmList, null, i, superuser, this);
                    obj_count_finished = Dm.num(obj_count_finished) + 1;
                    await SDQL2_TICK_CHECK(SDQL2_WORK_PER_ACTION);
                    if (SDQL2_HALT_CHECK())
                        return FALSE;
                }
                break;

            case "delete":
                foreach (datum d in Dm.each<datum>(found))
                {
                    if (!sdql_isdatum(d))
                        continue;
                    qdel(d);
                    obj_count_finished = Dm.num(obj_count_finished) + 1;
                    await SDQL2_TICK_CHECK(SDQL2_WORK_PER_ACTION);
                    if (SDQL2_HALT_CHECK())
                        return FALSE;
                }
                break;

            case "select":
            {
                DmList text_list = Dm.list();
                float print_nulls = Dm.truthy(Dm.bitand(options, SDQL2_OPTION_SELECT_OUTPUT_SKIP_NULLS)) ? FALSE : TRUE;
                obj_count_finished = select_refs;
                float printed = 0;
                output_left = MAX_OUTPUT_CHARS;
                foreach (object i in Dm.each(found))
                {
                    if (printed++ < MAX_PRINTED_OBJECTS)
                        SDQL_print(i, text_list, print_nulls);
                    else if (printed == MAX_PRINTED_OBJECTS + 1)
                        print_text(text_list, "... and more objects, not listed<br>");
                    if (sdql_isdatum(i) || i is DmList) // the ref of a number or a text is no object's
                        select_refs[REF(i)] = TRUE;
                    await SDQL2_TICK_CHECK();
                    if (SDQL2_HALT_CHECK())
                        return FALSE;
                }
                select_text = text_list;
                break;
            }

            case "update":
                if (query_tree.Find("set") != 0)
                {
                    DmList set_list = query_tree["set"] as DmList;
                    foreach (object d in Dm.each(found))
                    {
                        if (!sdql_isdatum(d))
                            continue;
                        await SDQL_internal_vv(d, set_list);
                        obj_count_finished = Dm.num(obj_count_finished) + 1;
                        await SDQL2_TICK_CHECK(SDQL2_WORK_PER_ACTION);
                        if (SDQL2_HALT_CHECK())
                            return FALSE;
                    }
                }
                break;
        }
        if (obj_count_finished is DmList finished_list)
            obj_count_finished = finished_list.Count;
        state = SDQL2_STATE_SWITCHING;
        return null;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:724
    public virtual void SDQL_print(object @object = null, DmList text_list = null, float? print_nulls = null)
    {
        SDQL_print(@object, text_list, print_nulls, 0);
    }

    // the characters the printed result of the query may still add (every object, list and value of the select draws on it)
    private int output_left = MAX_OUTPUT_CHARS;

    private void print_text(DmList text_list, string text)
    {
        if (output_left <= 0)
            return;
        output_left -= text.Length;
        Dm.append(text_list, text);
        if (output_left <= 0)
            Dm.append(text_list, "<br>... output truncated<br>");
    }

    // the depth bounds what a list that holds itself would print
    private void SDQL_print(object @object, DmList text_list, float? print_nulls, int depth)
    {
        print_nulls ??= TRUE;
        text_list ??= Dm.list(); // tg's recursion on a list's values passes none: its text is lost
        if (datum_sdql2_query.sdql_isdatum(@object))
        {
            print_text(text_list, Dm.text("<A href='byond://?_src_=vars;[];Vars=[]'>[]</A> : []", HrefToken(TRUE), REF(@object), REF(@object), html_encode(Dm.str(@object))));
            if (@object is atom A)
            {
                atom T = A.loc;
                area a = null;
                if (isturf(A))
                {
                    a = A.loc as area;
                    T = A; //this should prevent the "inside" part
                    print_text(text_list, Dm.text(" <font color='gray'>at</font> []", ADMIN_COORDJMP(A)));
                }
                else if (T is turf)
                {
                    print_text(text_list, Dm.text(" <font color='gray'>at</font> [] []", html_encode(Dm.str(T)), ADMIN_COORDJMP(T)));
                    a = T.loc as area;
                }
                else
                {
                    turf final = get_turf(T); //Recursive, hopefully?
                    if (final != null)
                    {
                        print_text(text_list, Dm.text(" <font color='gray'>at</font> [] []", html_encode(Dm.str(final)), ADMIN_COORDJMP(final)));
                        a = final.loc as area;
                    }
                    else
                        print_text(text_list, " <font color='gray'>at</font> nonexistent location");
                }
                if (a != null)
                {
                    print_text(text_list, Dm.text(" <font color='gray'>in</font> area []", html_encode(Dm.str(a))));
                    if (T.loc != a)
                        print_text(text_list, Dm.text(" <font color='gray'>inside</font> []", html_encode(Dm.str(T))));
                }
            }
            print_text(text_list, "<br>");
        }
        else if (@object is DmList L)
        {
            bool first = true;
            print_text(text_list, "[");
            if (depth >= MAX_PRINTED_DEPTH)
                print_text(text_list, "...");
            else
            {
                float shown = 0;
                foreach (object x in Dm.each(L))
                {
                    if (output_left <= 0)
                        break;
                    if (shown++ >= MAX_PRINTED_LIST_ENTRIES)
                    {
                        print_text(text_list, Dm.text(", ... and [] more", L.len - MAX_PRINTED_LIST_ENTRIES));
                        break;
                    }
                    if (!first)
                        print_text(text_list, ", ");
                    first = false;
                    SDQL_print(x, text_list, print_nulls, depth + 1);
                    if (x != null && !Dm.isnum(x) && L[x] != null)
                    {
                        print_text(text_list, " -> ");
                        SDQL_print(L[x], text_list, print_nulls, depth + 1);
                    }
                }
            }
            print_text(text_list, "]<br>");
        }
        else
        {
            if (@object == null)
            {
                if (Dm.truthy(print_nulls))
                    print_text(text_list, "NULL<br>");
            }
            else
                print_text(text_list, Dm.text("[]<br>", html_encode(Dm.str(@object))));
        }
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:770
    public override object CanProcCall(object procname = null)
    {
        if (!Dm.truthy(allow_admin_interact))
            return FALSE;
        return base.CanProcCall(procname);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:775
    public override async DmTask<object> vv_edit_var(object var_name = null, object var_value = null)
    {
        if (!Dm.truthy(allow_admin_interact))
            return FALSE;
        if (Dm.eq(var_name, nameof(superuser)) || Dm.eq(var_name, nameof(allow_admin_interact)) || Dm.eq(var_name, nameof(query_tree)))
            return FALSE;
        return await base.vv_edit_var(var_name, var_value);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:782
    public virtual async DmTask SDQL_internal_vv(object d = null, DmList set_list = null)
    {
        foreach (DmList sets in Dm.each<DmList>(set_list))
        {
            datum temp = d as datum;
            float i = 0;
            foreach (object v in Dm.each(sets))
            {
                if (Dm.eq(v, "#null"))
                {
                    await SDQL_expression(d, set_list[sets] as DmList);
                    break;
                }
                i++;
                if (i == sets.len)
                {
                    if (Dm.truthy(superuser))
                    {
                        if (sdql_has_var(temp, v))
                            Dm.set_var(temp, Dm.str(v), await SDQL_expression(d, set_list[sets] as DmList));
                    }
                    else if (sdql_var_name(v))
                        await temp.vv_edit_var(v, await SDQL_expression(d, set_list[sets] as DmList));
                    else
                        to_chat(usr, span_danger(Dm.text("SDQL2: [] is no variable name.", html_encode(Dm.str(v)))), confidential: TRUE);
                    break;
                }
                if (sdql_has_var(temp, v) && (Dm.get_var(temp, Dm.str(v)) is datum or client))
                    temp = Dm.get_var(temp, Dm.str(v)) as datum;
                else
                    break;
            }
        }
    }

    /// tg's isdatum: a client is no datum in tg (it is a datum in the port), so a query never selects, edits, calls or deletes one.
    public static bool sdql_isdatum(object thing) => thing is datum && thing is not client;

    /// Whether a name is one an SDQL query may read or write as a variable: a DM name that is not one of the port's own members.
    public static bool sdql_var_name(object name) => name is string text && AdminProcs.IsValidName(text) && !text.StartsWith("dm_", StringComparison.Ordinal) && !text.Contains("__", StringComparison.Ordinal);

    /// <c>name in thing.vars</c> for a name sdql_var_name accepts.
    public static bool sdql_has_var(object thing, object name) => thing != null && sdql_var_name(name) && Dm.has_var(thing, Dm.str(name));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:803
    public virtual async DmTask<object> SDQL_function_blocking(object @object = null, object procname = null, DmList arguments = null, object source = null)
    {
        DmList new_args = Dm.list();
        foreach (object arg in Dm.each(arguments))
        {
            object value = await SDQL_expression(source, arg as DmList);
            new_args.len += 1;
            new_args[new_args.len] = value;
        }
        // the superuser calls the proc directly: the plain name is the one checked and the one the binder resolves, as in WrapAdminProcCall
        string plain = AdminProcs.NameOf(Dm.str(procname));
        if (Dm.truthy(superuser) && !AdminProcs.IsValidName(plain))
            throw new DmRuntimeException(Dm.text("SDQL2: [] is no proc name", procname));
        if (Dm.eq(@object, GLOB)) // Global proc.
        {
            if (Dm.truthy(superuser))
            {
                // call("/proc/[procname]")(arglist(new_args)), narrowed to the procs of tg as WrapAdminProcCall is
                if (!AdminProcs.Exists(null, plain))
                    throw new DmRuntimeException(Dm.text("SDQL2: /proc/[] does not exist", plain));
                return await Dm.Call(null, "/proc/" + plain, Dm.arglist(new_args));
            }
            return await WrapAdminProcCall(GLOBAL_PROC, procname, new_args);
        }
        if (Dm.truthy(superuser))
        {
            if (Dm.truthy(@object) && plain == "Del") // WrapAdminProcCall refuses it for everyone
            {
                to_chat(usr, "Calling Del() is not allowed", confidential: TRUE);
                return null;
            }
            if (!AdminProcs.Exists(@object, plain))
                throw new DmRuntimeException(Dm.text("SDQL2: [] has no proc named []", (@object as datum)?.type, plain));
            return await Dm.Call(@object, plain, Dm.arglist(new_args));
        }
        return await WrapAdminProcCall(@object, procname, new_args);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:811  (set waitfor = FALSE: the call goes on without the query)
    public virtual object SDQL_function_async(object @object = null, object procname = null, DmList arguments = null, object source = null)
    {
        return Waiting.Detach(SDQL_function_blocking(@object, procname, arguments, source));
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:815
    public virtual async DmTask<object> SDQL_expression(object @object = null, DmList expression = null, float? start = null)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        start ??= 1;
        object result = 0f;
        object val;

        for (float i = start.Value; i <= expression.len; i++)
        {
            string op = "";

            if (i > start)
            {
                op = Dm.str(expression[i]);
                i++;
            }

            (object val, float i) ret = await SDQL_value(@object, expression, i);
            val = ret.val;
            i = ret.i;

            if (op != "")
            {
                switch (op.ToLowerInvariant()) // tg compares the text as typed: its grammar's AND and OR are only matched in lower case
                {
                    case "+":
                        result = Dm.add(result, val);
                        break;
                    case "-":
                        result = Dm.sub(result, val);
                        break;
                    case "*":
                        result = Dm.mul(result, val);
                        break;
                    case "/":
                        result = Dm.div(result, val);
                        break;
                    case "&":
                        result = Dm.bitand(result, val);
                        break;
                    case "|":
                        result = Dm.bitor(result, val);
                        break;
                    case "^":
                        result = Dm.bitxor(result, val);
                        break;
                    case "%":
                        result = Dm.mod(result, val);
                        break;
                    case "=":
                    case "==":
                        result = Dm.num(Dm.eq(result, val));
                        break;
                    case "!=":
                    case "<>":
                        result = Dm.num(!Dm.eq(result, val));
                        break;
                    case "<":
                        result = Dm.num(Dm.lt(result, val));
                        break;
                    case "<=":
                        result = Dm.num(Dm.le(result, val));
                        break;
                    case ">":
                        result = Dm.num(Dm.gt(result, val));
                        break;
                    case ">=":
                        result = Dm.num(Dm.ge(result, val));
                        break;
                    case "and":
                    case "&&":
                        result = Dm.truthy(result) ? val : result;
                        break;
                    case "or":
                    case "||":
                        result = Dm.truthy(result) ? result : val;
                        break;
                    default:
                        to_chat(usr, span_danger(Dm.text("SDQL2: Unknown op []", html_encode(op))), confidential: TRUE);
                        result = null;
                        break;
                }
            }
            else
                result = val;
        }

        return result;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:872  (the DM list("val" = val, "i" = i) is the pair)
    public virtual async DmTask<(object val, float i)> SDQL_value(object @object = null, DmList expression = null, float? start = null)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        float i = start ?? 1;
        object val = null;

        if (i > expression.len)
            return (null, i);

        object element = expression[i];

        if (element is DmList sub_expression)
            val = await SDQL_expression(@object, sub_expression);

        else if (Dm.eq(element, "TRUE"))
            val = TRUE;

        else if (Dm.eq(element, "FALSE"))
            val = FALSE;

        else if (Dm.eq(element, "!"))
        {
            (object val, float i) ret = await SDQL_value(@object, expression, i + 1);
            val = Dm.not(ret.val);
            i = ret.i;
        }

        else if (Dm.eq(element, "~"))
        {
            (object val, float i) ret = await SDQL_value(@object, expression, i + 1);
            val = Dm.bitnot(Dm.num(ret.val));
            i = ret.i;
        }

        else if (Dm.eq(element, "-"))
        {
            (object val, float i) ret = await SDQL_value(@object, expression, i + 1);
            val = Dm.neg(ret.val);
            i = ret.i;
        }

        else if (Dm.eq(element, "null"))
            val = null;

        else if (Dm.isnum(element))
            val = element;

        else if (Dm.ispath(element))
            val = element;

        else if (element is string element_text && element_text.Length > 0 && (element_text[0] == '\'' || element_text[0] == '"'))
            val = copytext_char(element_text, 2, -1);

        else if (Dm.eq(element, "["))
        {
            DmList expressions_list = expression[++i] as DmList;
            DmList list_val = Dm.list();
            foreach (DmList expression_list in Dm.each<DmList>(expressions_list))
            {
                object result = await SDQL_expression(@object, expression_list);
                object assoc = null;
                if (expressions_list[expression_list] != null)
                    assoc = await SDQL_expression(@object, expressions_list[expression_list] as DmList);
                if (assoc != null)
                {
                    // Need to insert the key like this to prevent duplicate keys fucking up.
                    DmList dummy = Dm.list();
                    dummy[result] = assoc;
                    result = dummy;
                }
                Dm.append(list_val, result);
            }
            val = list_val;
        }

        else if (Dm.eq(element, "@["))
        {
            DmList search_tree = expression[++i] as DmList;
            bool already_searching = state == SDQL2_STATE_SEARCHING; //In case we nest, don't want to break out of the searching state until we're all done.

            if (!already_searching)
                state = SDQL2_STATE_SEARCHING;

            val = await Search(search_tree);
            if (SDQL2_STAGE_SWITCH_CHECK())
                return (null, expression.len + 1); // halted: tg returns FALSE here, and the loops above end at their next halt check

            if (!already_searching)
                state = SDQL2_STATE_EXECUTING;
            else
                state = SDQL2_STATE_SEARCHING;
        }

        else
        {
            val = await Dm.world.SDQL_var(@object, expression, i, @object, superuser, this);
            i = expression.len;
        }

        return (val, i);
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:209
    public static async DmTask<object> SDQL2_query(this DmWorld world, object query_text = null, object log_entry1 = null, object log_entry2 = null, float? silent = null)
    {
        silent ??= FALSE;
        // before the text is logged or announced
        if (Dm.length(query_text) > datum_sdql2_query.MAX_QUERY_LENGTH)
        {
            to_chat(usr, span_danger(Dm.text("SDQL2: the query is longer than [] characters.", datum_sdql2_query.MAX_QUERY_LENGTH)), confidential: TRUE);
            return null;
        }
        string query_log = Dm.text("executed SDQL query(s): \"[]\".", html_encode(query_text));
        if (!Dm.truthy(silent))
            message_admins(Dm.text("[] []", log_entry1, query_log));
        query_log = Dm.text("[] []", log_entry2, query_log);
        if (usr != null)
            usr.log_message(query_log, LOG_ADMIN);
        else
            log_admin(query_log);
        notice(query_log);

        float start_time_total = REALTIMEOFDAY();
        bool sequential = false;

        if (!Dm.truthy(Dm.length(query_text)))
            return null;
        if (Dm.length(GLOB.sdql2_queries) >= datum_sdql2_query.MAX_KEPT_QUERIES)
        {
            to_chat(usr, span_danger("SDQL2: too many queries are kept. Delete some through the list of the queries first."), confidential: TRUE);
            return null;
        }
        DmList query_list = SDQL2_tokenize(query_text);
        if (!Dm.truthy(Dm.length(query_list)))
            return null;
        DmList querys = SDQL_parse(query_list);
        if (!Dm.truthy(Dm.length(querys)))
            return null;
        // the cap holds for the queries of this text too: none is made when they would pass it
        if (Dm.length(GLOB.sdql2_queries) + querys.len > datum_sdql2_query.MAX_KEPT_QUERIES)
        {
            to_chat(usr, span_danger(Dm.text("SDQL2: the text has too many queries: at most [] are kept.", datum_sdql2_query.MAX_KEPT_QUERIES)), confidential: TRUE);
            return null;
        }
        DmList running = Dm.list();
        DmList waiting_queue = Dm.list(); //Sequential queries queue.

        foreach (DmList query_tree in Dm.each<DmList>(querys))
        {
            datum_sdql2_query query;
            query = Dm.@new<datum_sdql2_query>(query_tree);
            if (QDELETED(query))
                continue;
            if (usr != null)
                query.show_next_to_key = usr.ckey;
            Dm.append(waiting_queue, query);
            if (Dm.truthy(Dm.bitand(query.options, datum_sdql2_query.SDQL2_OPTION_SEQUENTIAL)))
                sequential = true;
        }

        // the queries' text is printed when they start: a tree too deep to print is an error, and the queries made are deleted
        try
        {
            foreach (datum_sdql2_query query in Dm.each<datum_sdql2_query>(waiting_queue))
                query.get_query_text();
        }
        catch (InsufficientExecutionStackException)
        {
            to_chat(usr, span_danger("SDQL2: the query is nested too deeply to be printed. Nothing was run."), confidential: TRUE);
            foreach (datum_sdql2_query query in Dm.each<datum_sdql2_query>(waiting_queue))
                qdel(query);
            return null;
        }

        if (sequential) //Start first one
        {
            var query = popleft(waiting_queue) as datum_sdql2_query;
            Dm.append(running, query);
            sdql2_query_start_message(query);
            query.ARun();
        }
        else //Start all
        {
            foreach (datum_sdql2_query query in Dm.each<datum_sdql2_query>(waiting_queue))
            {
                Dm.append(running, query);
                sdql2_query_start_message(query);
                query.ARun();
            }
        }

        bool finished;
        float objs_all = 0;
        float objs_eligible = 0;
        bool selectors_used = false;
        DmList combined_refs = Dm.list();
        bool waited = false;
        do
        {
            // CHECK_TICK of tg's loop: the port's never yields (DV33), so the loop waits a tick for the queries that run
            if (waited)
                await sleep(world.tick_lag);
            finished = true;
            foreach (datum_sdql2_query query in Dm.each<datum_sdql2_query>(running))
            {
                if (QDELETED(query))
                {
                    Dm.remove(running, query);
                    continue;
                }
                else if (query.state != datum_sdql2_query.SDQL2_STATE_IDLE)
                {
                    finished = false;
                    if (query.state == datum_sdql2_query.SDQL2_STATE_ERROR)
                    {
                        if (usr != null)
                            to_chat(usr, span_admin(Dm.text("SDQL query [] errored. It will NOT be automatically garbage collected. Please remove manually.", html_encode(query.get_query_text()))), confidential: TRUE);
                        Dm.remove(running, query);
                    }
                }
                else
                {
                    if (Dm.truthy(query.finished))
                    {
                        objs_all += query.obj_count_all is DmList all_list ? all_list.len : Dm.num(query.obj_count_all);
                        objs_eligible += query.obj_count_eligible is DmList eligible_list ? eligible_list.len : Dm.num(query.obj_count_eligible);
                        selectors_used |= Dm.truthy(query.where_switched);
                        combined_refs = Dm.bitor(combined_refs, query.select_refs) as DmList;
                        Dm.remove(running, query);
                        if (!Dm.truthy(Dm.bitand(query.options, datum_sdql2_query.SDQL2_OPTION_DO_NOT_AUTOGC)))
                            _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), 50 > GC_FILTER_QUEUE ? WEAKREF(query) : query), 50, file: "code/modules/admin/verbs/SDQL2/SDQL_2.dm", line: 285); // QDEL_IN(query, 50)
                        if (sequential && waiting_queue.len > 0)
                        {
                            finished = false;
                            var next_query = popleft(waiting_queue) as datum_sdql2_query;
                            Dm.append(running, next_query);
                            sdql2_query_start_message(next_query);
                            next_query.ARun();
                        }
                    }
                    else
                    {
                        if (usr != null)
                            to_chat(usr, span_admin(Dm.text("SDQL query [] was halted. It will NOT be automatically garbage collected. Please remove manually.", html_encode(query.get_query_text()))), confidential: TRUE);
                        Dm.remove(running, query);
                    }
                }
            }
            waited = true;
        }
        while (!finished);

        float end_time_total = REALTIMEOFDAY() - start_time_total;
        return Dm.add(Dm.list(
            Dm.text("SDQL query combined results: []", html_encode(query_text)),
            Dm.text("SDQL query completed: [] objects selected by path, and [] objects executed on after WHERE filtering/MAPping if applicable.", objs_all, selectors_used ? objs_eligible : objs_all),
            Dm.text("SDQL combined querys took [] to complete.", DisplayTimeText(end_time_total))), combined_refs);
    }

    // the "Starting query" line of SDQL2_query (tg: SDQL_2.dm:236), with the admin links the port adds
    private static void sdql2_query_start_message(datum_sdql2_query query)
    {
        string msg = Dm.text("Starting query #[] - [].", query.id, html_encode(query.get_query_text()));
        if (usr != null)
            to_chat(usr, span_admin(msg + " " + query.admin_links()), confidential: TRUE);
        log_admin(msg);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:370
    public static object recursive_list_print(DmList output = null, DmList input = null, datum_callback datum_handler = null, datum_callback atom_handler = null)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        output ??= Dm.list();
        Dm.append(output, "[ ");
        for (float i = 1; i <= input.len; i++)
        {
            bool final = i == input.len;
            object key = input[i];

            //print the key
            if (key is DmList key_list)
                recursive_list_print(output, key_list, datum_handler, atom_handler);
            else if (datum_sdql2_query.sdql_isdatum(key) && (datum_handler != null || (isatom(key) && atom_handler != null)))
            {
                if (isatom(key) && atom_handler != null)
                    Dm.append(output, Waiting.NoSleep(atom_handler.Invoke(key)));
                else
                    Dm.append(output, Waiting.NoSleep(datum_handler.Invoke(key)));
            }
            else
                Dm.append(output, Dm.text("[]", key));

            //print the value
            bool is_value = !Dm.isnum(key) && input[key] != null;
            if (is_value)
            {
                object value = input[key];
                if (value is DmList value_list)
                    recursive_list_print(output, value_list, datum_handler, atom_handler);
                else if (datum_sdql2_query.sdql_isdatum(value) && (datum_handler != null || (isatom(value) && atom_handler != null)))
                {
                    if (isatom(value) && atom_handler != null)
                        Dm.append(output, Waiting.NoSleep(atom_handler.Invoke(value)));
                    else
                        Dm.append(output, Waiting.NoSleep(datum_handler.Invoke(value)));
                }
                else
                    Dm.append(output, Dm.text(" = []", value));
            }

            if (!final)
                Dm.append(output, " , ");
        }

        Dm.append(output, " ]");
        return null;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:951
    public static DmList SDQL_parse(DmList query_list = null)
    {
        var parser = Dm.@new<datum_sdql_parser>(query_list);
        DmList querys = Dm.list();
        DmList query_tree = Dm.list();
        float pos = 1;
        float querys_pos = 1;
        bool do_parse = false;

        foreach (object val in Dm.each(query_list))
        {
            if (Dm.eq(val, ";"))
                do_parse = true;
            else if (pos >= query_list.len)
            {
                Dm.append(query_tree, val);
                do_parse = true;
            }

            if (do_parse)
            {
                parser.query = query_tree;
                DmList parsed_tree = parser.parse() as DmList;
                if (parsed_tree.len > 0)
                {
                    querys.len = querys_pos;
                    querys[querys_pos] = parsed_tree;
                    querys_pos++;
                }
                else //There was an error so don't run anything, and tell the user which query has errored.
                {
                    to_chat(usr, span_danger(Dm.text("Parsing error on []query. Nothing was executed.", ordinal(querys_pos))), confidential: TRUE);
                    return Dm.list();
                }
                query_tree = Dm.list();
                do_parse = false;
            }
            else
                Dm.append(query_tree, val);
            pos++;
        }

        qdel(parser);
        return querys;
    }

    // the number and the ending the \th text macro of DM puts after it ("1st ", "2nd ", "3rd ", "4th ", "11th ")
    private static string ordinal(float number)
    {
        int n = (int)number;
        string ending = n % 100 is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return n + ending + " ";
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:986
    public static void SDQL_testout(DmList query_tree = null, float? indent = null)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        indent ??= 0;
        const string whitespace = "&nbsp;&nbsp;&nbsp; ";
        string spaces = "";
        if (indent > 0)
        {
            for (float i = 1; i <= indent; i++)
                spaces += whitespace;
        }

        foreach (object item in Dm.each(query_tree))
        {
            if (item is DmList item_list)
            {
                to_chat(usr, Dm.text("[](", spaces), confidential: TRUE);
                SDQL_testout(item_list, indent + 1);
                to_chat(usr, Dm.text("[])", spaces), confidential: TRUE);
            }

            else
                to_chat(usr, Dm.text("[][]", spaces, html_encode(Dm.str(item))), confidential: TRUE);

            if (!Dm.isnum(item) && Dm.truthy(query_tree[item]))
            {
                if (query_tree[item] is DmList assoc_list)
                {
                    to_chat(usr, Dm.text("[][](", spaces, whitespace), confidential: TRUE);
                    SDQL_testout(assoc_list, indent + 2);
                    to_chat(usr, Dm.text("[][])", spaces, whitespace), confidential: TRUE);
                }

                else
                    to_chat(usr, Dm.text("[][][]", spaces, whitespace, html_encode(Dm.str(query_tree[item]))), confidential: TRUE);
            }
        }
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:1013  Staying as a world proc as this is called too often for changes to offset the potential IsAdminAdvancedProcCall checking overhead.
    public static async DmTask<object> SDQL_var(this DmWorld world, object @object = null, DmList expression = null, float? start = null, object source = null, object superuser = null, datum_sdql2_query query = null)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        start ??= 1;
        float s = start.Value;
        object v = null;
        bool @long = s < expression.len;
        datum D = datum_sdql2_query.sdql_isdatum(@object) ? @object as datum : null;
        object element = expression[s];
        string name = element as string;
        object next = @long ? expression[s + 1] : null;

        if (@object is DmWorld && (!@long || Dm.eq(next, ".")) && !(name != null && SDQL_EXCLUDE.Contains(name)) && copytext(element, 1, 3) != "SS") //3 == length("SS") + 1
        {
            to_chat(usr, span_danger("World variables are not allowed to be accessed. Use global."), confidential: TRUE);
            return null;
        }

        else if (Dm.eq(element, "{") && @long)
        {
            if (LOWER_TEXT(copytext(next, 1, 3)) != "0x") //3 == length("0x") + 1
            {
                to_chat(usr, span_danger(Dm.text("Invalid pointer syntax: []", html_encode(Dm.str(next)))), confidential: TRUE);
                return null;
            }
            datum located = Dm.locate_ref("[" + Dm.str(next) + "]") as datum;
            if (located is client)
                located = null;
            if (located == null)
            {
                to_chat(usr, span_danger(Dm.text("Invalid pointer: [] - null or not datum", html_encode(Dm.str(next)))), confidential: TRUE);
                return null;
            }
            if (!Dm.truthy(located.can_vv_mark()))
            {
                to_chat(usr, span_danger(Dm.text("Pointer [] cannot be marked", html_encode(Dm.str(next)))), confidential: TRUE);
                return null;
            }
            v = located;
            s++;
            @long = s < expression.len;
            next = @long ? expression[s + 1] : null; // tg reads expression[start + 1] afresh at each use
        }
        else if (Dm.eq(element, "(") && @long)
        {
            v = await query.SDQL_expression(source, next as DmList);
            s++;
            @long = s < expression.len;
            next = @long ? expression[s + 1] : null;
        }
        else if (D != null && (!@long || Dm.eq(next, ".")) && datum_sdql2_query.sdql_has_var(D, element))
        {
            if (Dm.truthy(D.can_vv_get(name)) || (Dm.truthy(superuser) && name != "vars"))
                v = Dm.get_var(D, name);
            else
                v = "SECRET";
        }
        else if (D != null && @long && Dm.eq(next, ":") && datum_sdql2_query.sdql_var_name(element) && AdminProcs.HasCall(D, name))
            v = element;
        else if (!@long || Dm.eq(next, "."))
        {
            switch (name)
            {
                case "usr":
                    v = usr;
                    break;
                case "src":
                    v = source;
                    break;
                case "marked":
                    if (usr?.client?.holder != null && usr.client.holder.marked_datum != null)
                        v = usr.client.holder.marked_datum;
                    else
                        return null;
                    break;
                case "world":
                    v = Dm.world;
                    break;
                case "global":
                    v = GLOB;
                    break;
                case "MC":
                    v = Master;
                    break;
                case "FS":
                    v = Failsafe;
                    break;
                case "CFG":
                    v = config;
                    break;
                default:
                    if (copytext(element, 1, 3) == "SS") //Subsystem //3 == length("SS") + 1
                    {
                        string SSname = copytext_char(element, 3);
                        datum_controller_subsystem SSmatch = null;
                        if (SSname.Length > 0)
                        {
                            foreach (datum_controller_subsystem SS in Dm.each_cast<datum_controller_subsystem>(Master.subsystems))
                            {
                                if (Dm.text("[]", SS.type).EndsWith(SSname, StringComparison.Ordinal))
                                {
                                    SSmatch = SS;
                                    break;
                                }
                            }
                        }
                        if (SSmatch == null)
                            return null;
                        v = SSmatch;
                    }
                    else
                        return null;
                    break;
            }
        }
        else if (Dm.eq(@object, GLOB)) // Shitty ass hack kill me.
            v = element;
        if (@long)
        {
            if (Dm.eq(next, "."))
                return await world.SDQL_var(v, expression[s + 2] as DmList, null, source, superuser, query);
            else if (Dm.eq(next, ":"))
                return Dm.truthy(Dm.bitand(query.options, datum_sdql2_query.SDQL2_OPTION_BLOCKING_CALLS))
                    ? query.SDQL_function_async(@object, v, expression[s + 2] as DmList, source)
                    : await query.SDQL_function_blocking(@object, v, expression[s + 2] as DmList, source);
            else if (Dm.eq(next, "[") && v is DmList L)
            {
                object index = await query.SDQL_expression(source, expression[s + 2] as DmList);
                if (Dm.isnum(index) && (!Dm.eq(Dm.num(index), (float)Math.Floor(Dm.num(index))) || L.len < Dm.num(index) || Dm.num(index) < 1))
                {
                    to_chat(usr, span_danger(Dm.text("Invalid list index: []", index)), confidential: TRUE);
                    return null;
                }
                return L[index];
            }
        }
        return v;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:1015  SDQL_var's var/static/list/exclude
    private static readonly FrozenSet<string> SDQL_EXCLUDE = new[] { "usr", "src", "marked", "global", "MC", "FS", "CFG" }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> SDQL_WHITESPACE = new[] { " ", "\n", "\t" }.ToFrozenSet(StringComparer.Ordinal);
    private static readonly FrozenSet<string> SDQL_SINGLE = new[] { "(", ")", ",", "+", "-", ".", "[", "]", "{", "}", ";", ":" }.ToFrozenSet(StringComparer.Ordinal);

    // what may follow a character that begins a two character token (tg's "multi" list): the empty text is the end of the query
    private static string[] sdql_multi(string ch) => ch switch
    {
        "=" => new[] { "", "=" },
        "<" => new[] { "", "=", ">" },
        ">" => new[] { "", "=" },
        "!" => new[] { "", "=" },
        "@" => new[] { "[" },
        _ => null,
    };

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:1103
    public static DmList SDQL2_tokenize(object query_text = null)
    {
        string text = Dm.str(query_text);
        string word = "";
        DmList query_list = Dm.list();
        int len = text.Length;
        string @char = "";

        // query_text[i]: the character at the 1-based position, the empty text past the end
        string at(int pos)
        {
            if (pos < 1 || pos > len)
                return "";
            return char.IsHighSurrogate(text[pos - 1]) && pos < len ? text.Substring(pos - 1, 2) : text.Substring(pos - 1, 1);
        }

        for (int i = 1; i <= len; i += @char.Length)
        {
            @char = at(i);

            if (SDQL_WHITESPACE.Contains(@char))
            {
                if (word != "")
                {
                    Dm.append(query_list, word);
                    word = "";
                }
            }

            else if (SDQL_SINGLE.Contains(@char))
            {
                if (word != "")
                {
                    Dm.append(query_list, word);
                    word = "";
                }

                Dm.append(query_list, @char);
            }

            else if (sdql_multi(@char) is string[] following)
            {
                if (word != "")
                {
                    Dm.append(query_list, word);
                    word = "";
                }

                string char2 = at(i + @char.Length);

                if (Array.IndexOf(following, char2) >= 0)
                {
                    Dm.append(query_list, @char + char2);
                    i++;
                }

                else
                    Dm.append(query_list, @char);
            }

            else if (@char == "'")
            {
                if (word != "")
                {
                    to_chat(usr, span_danger(Dm.text("SDQL2: You have an error in your SDQL syntax, unexpected ' in query: \"<font color=gray>[]</font>\" following \"<font color=gray>[]</font>\". Please check your syntax, and try again.", html_encode(text), html_encode(word))), confidential: TRUE);
                    return null;
                }

                word = "'";

                for (i += @char.Length; i <= len; i += @char.Length)
                {
                    @char = at(i);

                    if (@char == "'")
                    {
                        if (at(i + @char.Length) == "'")
                        {
                            word += "'";
                            i += at(i + @char.Length).Length;
                        }

                        else
                            break;
                    }

                    else
                        word += @char;
                }

                if (i > len)
                {
                    to_chat(usr, span_danger(Dm.text("SDQL2: You have an error in your SDQL syntax, unmatched ' in query: \"<font color=gray>[]</font>\". Please check your syntax, and try again.", html_encode(text))), confidential: TRUE);
                    return null;
                }

                Dm.append(query_list, word + "'");
                word = "";
            }

            else if (@char == "\"")
            {
                if (word != "")
                {
                    to_chat(usr, span_danger(Dm.text("SDQL2: You have an error in your SDQL syntax, unexpected \" in query: \"<font color=gray>[]</font>\" following \"<font color=gray>[]</font>\". Please check your syntax, and try again.", html_encode(text), html_encode(word))), confidential: TRUE);
                    return null;
                }

                word = "\"";

                for (i += @char.Length; i <= len; i += @char.Length)
                {
                    @char = at(i);

                    if (@char == "\"")
                    {
                        if ((i + @char.Length <= len) && at(i + @char.Length) == "'") // tg compares with ' here (its escape of " is not the one of ')
                        {
                            word += "\"";
                            i += at(i + @char.Length).Length;
                        }

                        else
                            break;
                    }

                    else
                        word += @char;
                }

                if (i > len)
                {
                    to_chat(usr, span_danger(Dm.text("SDQL2: You have an error in your SDQL syntax, unmatched \" in query: \"<font color=gray>[]</font>\". Please check your syntax, and try again.", html_encode(text))), confidential: TRUE);
                    return null;
                }

                Dm.append(query_list, word + "\"");
                word = "";
            }

            else
                word += @char;
        }

        if (word != "")
            Dm.append(query_list, word);
        return query_list;
    }
}

// tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:1211
public partial class obj_effect_statclick_SDQL2_delete : obj_effect_statclick
{
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:1211
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (usr.client?.holder == null)
        {
            message_admins(Dm.text("[] non-holder clicked on a statclick! ([])", key_name_admin(usr), this));
            usr.log_message(Dm.text("non-holder clicked on a statclick! ([])", this), LOG_ADMIN);
            return null;
        }
        var Q = target as datum_sdql2_query;
        Q.delete_click__proc();
        await DmTask.CompletedTask;
        return null;
    }
}

// tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:1219
public partial class obj_effect_statclick_SDQL2_action : obj_effect_statclick
{
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:1219
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (usr.client?.holder == null)
        {
            message_admins(Dm.text("[] non-holder clicked on a statclick! ([])", key_name_admin(usr), this));
            usr.log_message(Dm.text("non-holder clicked on a statclick! ([])", this), LOG_ADMIN);
            return null;
        }
        var Q = target as datum_sdql2_query;
        Q.action_click__proc();
        await DmTask.CompletedTask;
        return null;
    }
}

// tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:1227
public partial class obj_effect_statclick_sdql2_vv_all : obj_effect_statclick
{
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:1230
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (usr.client?.holder == null)
        {
            message_admins(Dm.text("[] non-holder clicked on a statclick! ([])", key_name_admin(usr), this));
            usr.log_message(Dm.text("non-holder clicked on a statclick! ([])", this), LOG_ADMIN);
            return null;
        }
        await usr.client.debug_variables(GLOB.sdql2_queries);
        return null;
    }
}

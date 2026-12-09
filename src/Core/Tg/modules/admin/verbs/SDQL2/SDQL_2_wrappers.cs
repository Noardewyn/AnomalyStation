// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1055): the wrappers of BYOND's client interface have no counterpart in the port and leave a deferral: _link,
// _output, _winset and _winget (a client's browser, output controls and skin), _animate_filter (filters as animate targets) and the
// walk wrappers (BYOND's background movement loops). _new makes only datums (tg's `new type` makes any value type); its type is
// a path or the text of one. A wrapper is reached only as a proc of tg: the SDQL query and Advanced ProcCall resolve names against tg's own
// procs (AdminProcs), so these are the functions SDQL expressions have.

public static partial class GlobalProcs
{
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:3
    public static object _abs(object A = null) => Dm.abs(Dm.num(A));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:6
    public static void _animate(atom target = null, object set_vars = null, float? time = null, float? loop = null, object easing = null, object flags = null)
    {
        time ??= 10;
        loop ??= 1;
        easing ??= LINEAR_EASING;
        if (target != null)
            animate(target, Dm.named("appearance", set_vars), Dm.named("time", time), Dm.named("loop", loop), Dm.named("easing", easing), Dm.named("flags", flags));
        else
            animate(Dm.named("appearance", set_vars), Dm.named("time", time), Dm.named("easing", easing), Dm.named("flags", flags));
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:12
    public static object _arccos(object A = null) => Dm.arccos(Dm.num(A));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:15
    public static object _arcsin(object A = null) => Dm.arcsin(Dm.num(A));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:18
    public static object _ascii2text(object A = null) => ascii2text(Dm.num(A));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:21
    public static object _block(object Start = null, object End = null) => block(Start as atom, End as atom);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:24
    public static object _ckey(object Key = null) => ckey(Key);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:27
    public static object _ckeyEx(object Key = null) => ckeyEx(Key);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:30
    public static object _copytext(object T = null, float? Start = null, float? End = null) => copytext(T, Start ?? 1, End ?? 0);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:33
    public static object _cos(object X = null) => Dm.cos(Dm.num(X));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:36
    public static object _findtext(object Haystack = null, object Needle = null, float? Start = null, float? End = null) => findtext(Haystack, Needle, Start ?? 1, End ?? 0);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:39
    public static object _findtextEx(object Haystack = null, object Needle = null, float? Start = null, float? End = null) => findtextEx(Haystack, Needle, Start ?? 1, End ?? 0);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:42
    public static void _flick(object Icon = null, object Object = null)
    {
        flick(Icon, Object);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:45
    public static object _get_dir(object Loc1 = null, object Loc2 = null) => get_dir(Loc1, Loc2);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:48
    public static object _get_dist(object Loc1 = null, object Loc2 = null) => get_dist(Loc1, Loc2);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:51
    public static object _get_step(object Ref = null, object Dir = null) => get_step(Ref, Dm.num(Dir));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:54
    public static object _hascall(object @object = null, object procname = null) => Dm.num(AdminProcs.HasCall(@object, Dm.str(procname))); // narrowed to the procs of tg, as the SDQL's own CALL

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:57
    public static object _hearers(object Depth = null, object Center = null) => hearers(Depth ?? world.view, Center ?? usr);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:60
    public static object _image(object icon = null, object loc = null, object icon_state = null, object layer = null, object dir = null) => image(icon, loc, icon_state, layer, dir);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:63
    public static object _istype(object @object = null, object type = null) => Dm.num(type is Type t && istype(@object, t));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:66
    public static object _ispath(object path = null, object type = null)
    {
        if (type == null)
            return Dm.num(ispath(path));
        return Dm.num(type is Type t && ispath(path, t));
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:71
    public static object _length(object E = null) => Dm.length(E);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:74
    public static void _link(object thing = null, object url = null)
    {
        admin_deferred("code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:75", "_link: BYOND's link() to a client's browser (the port has no client browser to send to)");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:77
    public static object _locate(object X = null, object Y = null, object Z = null)
    {
        if (Y == null) // Assuming that it's only a single-argument call.
        {
            // direct ref locate
            datum D = Dm.locate_ref(X) as datum;
            if (D is client)
                D = null; // no datum in tg
            // &&'s to last value
            return D != null && Dm.truthy(D.can_vv_mark()) ? D : null;
        }

        return locate(Dm.num(X), Dm.num(Y), Dm.num(Z));
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:86
    public static object _log(object X = null, object Y = null) => Y == null ? log(Dm.num(X)) : log(Dm.num(X), Dm.num(Y));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:89
    public static object _uppertext(object T = null) => uppertext(T);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:92
    public static object _LOWER_TEXT(object T = null) => LOWER_TEXT(T);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:95
    public static object _matrix(object a = null, object b = null, object c = null, object d = null, object e = null, object f = null)
        => b == null && c == null && d == null && e == null && f == null ? (a == null ? matrix() : matrix(a)) : matrix(Dm.num(a), Dm.num(b), Dm.num(c), Dm.num(d), Dm.num(e), Dm.num(f));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:98
    public static object _max(params object[] __extra) => max(__extra);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:101
    public static object _md5(object T = null) => md5(T);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:104
    public static object _min(params object[] __extra) => min(__extra);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:107
    public static async DmTask<object> _new(object type = null, DmList arguments = null)
    {
        Type path = type as Type ?? (type is string text ? text2path(text) : null);
        if (path == null || !typeof(datum).IsAssignableFrom(path) || typeof(client).IsAssignableFrom(path)) // a client is no datum in tg
            throw new DmRuntimeException(Dm.text("_new(): [] is not a path of a datum", type));
        datum result;

        if (!Dm.truthy(Dm.length(arguments)))
            result = await Dm.new_async(path) as datum;
        else
            result = await Dm.new_async(path, Dm.arglist(arguments)) as datum;

        if (result != null)
            result.datum_flags = Dm.bitor(result.datum_flags, DF_VAR_EDITED);
        return result;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:119
    public static object _num2text(object N = null, float? SigFig = null) => num2text(Dm.num(N), SigFig ?? 6);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:122
    public static object _text2num(object T = null) => text2num(T);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:125
    public static object _ohearers(object Dist = null, object Center = null) => ohearers(Dist, Center ?? usr);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:128
    public static object _orange(object Dist = null, object Center = null) => orange(Dist, Center ?? usr);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:131
    public static void _output(object thing = null, object msg = null, object control = null)
    {
        admin_deferred("code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:132", "_output: BYOND's output() to a client's skin control (the port has no skin controls)");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:134
    public static object _oview(object Dist = null, object Center = null) => oview(Dist, Center ?? usr);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:137
    public static object _oviewers(object Dist = null, object Center = null) => oviewers(Dist, Center ?? usr);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:140
    public static object _params2list(object Params = null) => params2list(Params);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:143
    public static object _pick(params object[] __extra) => pick(__extra);

    /// Allow me to explain
    /// for some reason, if pick() is passed arglist(args) directly and args contains only one list
    /// it considers it to be a list of lists
    /// this means something like _pick(list) would fail
    /// need to do this instead
    ///
    /// I hate this timeline
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:153
    public static object _pick_list(DmList pick_from = null) => pick(Dm.each(pick_from).Select(item => item).ToArray());

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:156
    public static object _prob(object P = null) => Dm.num(prob(Dm.num(P)));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:159
    public static object _rand(float? L = null, float? H = null) => rand(L ?? 0, H ?? 1);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:162
    public static object _range(object Dist = null, object Center = null) => range(Dist, Center ?? usr);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:165
    public static object _rect_turfs(float? H_Radius = null, float? V_Radius = null, atom Center = null) => RECT_TURFS(H_Radius ?? 0, V_Radius ?? 0, Center);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:168
    public static object _regex(object pattern = null, object flags = null) => regex(pattern, flags);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:171
    public static object _REGEX_QUOTE(object text = null) => REGEX_QUOTE(text);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:174
    public static object _REGEX_QUOTE_REPLACEMENT(object text = null) => REGEX_QUOTE_REPLACEMENT(text);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:177
    public static object _replacetext(object Haystack = null, object Needle = null, object Replacement = null, float? Start = null, float? End = null) => replacetext(Haystack, Needle, Replacement, Start ?? 1, End ?? 0);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:180
    public static object _replacetextEx(object Haystack = null, object Needle = null, object Replacement = null, float? Start = null, float? End = null) => replacetextEx(Haystack, Needle, Replacement, Start ?? 1, End ?? 0);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:183
    public static object _rgb(object R = null, object G = null, object B = null) => rgb(Dm.num(R), Dm.num(G), Dm.num(B));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:186
    public static object _rgba(object R = null, object G = null, object B = null, object A = null) => rgb(Dm.num(R), Dm.num(G), Dm.num(B), Dm.num(A));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:189
    public static object _roll(object dice = null) => roll(dice);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:192
    public static object _round(object A = null, float? B = null) => round(Dm.num(A), B ?? 1);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:195
    public static object _sin(object X = null) => Dm.sin(Dm.num(X));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:198
    public static object _list_add(DmList L = null, params object[] __extra)
    {
        if (__extra.Length < 1)
            return null;
        Dm.append(L, Dm.list(__extra));
        return null;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:203
    public static object _list_copy(DmList L = null, float? Start = null, float? End = null) => L.Copy(Start ?? 1, End ?? 0);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:206
    public static void _list_cut(DmList L = null, float? Start = null, float? End = null)
    {
        L.Cut(Start ?? 1, End ?? 0);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:209
    public static object _list_find(DmList L = null, object Elem = null, float? Start = null, float? End = null) => L.Find(Elem, Start ?? 1, End ?? 0);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:212
    public static object _list_insert(DmList L = null, object Index = null, object Item = null) => L.Insert(Dm.num(Index), Item);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:215
    public static object _list_join(DmList L = null, object Glue = null, float? Start = null, float? End = null) => L.Join(Dm.str(Glue), Start ?? 0, End ?? 1);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:218
    public static object _list_remove(DmList L = null, params object[] __extra)
    {
        if (__extra.Length < 1)
            return null;
        Dm.remove(L, Dm.list(__extra));
        return null;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:223
    public static void _list_set(DmList L = null, object key = null, object value = null)
    {
        L[key] = value;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:226
    public static object _list_get(DmList L = null, object key = null) => L[key];

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:229
    public static void _list_numerical_add(object L = null, object key = null, object num = null)
    {
        DmList list = L as DmList;
        list[key] = Dm.add(list[key], num);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:232
    public static void _list_swap(DmList L = null, object Index1 = null, object Index2 = null)
    {
        L.Swap(Dm.num(Index1), Dm.num(Index2));
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:235
    public static void _walk(object @ref = null, object dir = null, object lag = null)
    {
        admin_deferred("code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:236", "_walk: BYOND's background walk loop (the port has no walk())");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:238
    public static void _walk_towards(object @ref = null, object trg = null, object lag = null)
    {
        admin_deferred("code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:239", "_walk_towards: BYOND's background walk loop (the port has no walk())");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:241
    public static void _walk_to(object @ref = null, object trg = null, object min = null, object lag = null)
    {
        admin_deferred("code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:242", "_walk_to: BYOND's background walk loop (the port has no walk())");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:244
    public static void _walk_away(object @ref = null, object trg = null, object max = null, object lag = null)
    {
        admin_deferred("code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:245", "_walk_away: BYOND's background walk loop (the port has no walk())");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:247
    public static void _walk_rand(object @ref = null, object lag = null)
    {
        admin_deferred("code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:248", "_walk_rand: BYOND's background walk loop (the port has no walk())");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:250
    public static async DmTask _step(object @ref = null, object dir = null)
    {
        await step(@ref as atom_movable, Dm.num(dir));
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:253
    public static async DmTask _step_rand(object @ref = null)
    {
        await step_rand(@ref as atom_movable);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:256
    public static async DmTask _step_to(object @ref = null, object trg = null, object min = null)
    {
        await step_to(@ref as atom_movable, trg, Dm.num(min));
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:259
    public static async DmTask _step_towards(object @ref = null, object trg = null)
    {
        await step_towards(@ref as atom_movable, trg);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:262
    public static async DmTask _step_away(object @ref = null, object trg = null, object max = null)
    {
        await step_away(@ref as atom_movable, trg, max == null ? 5 : Dm.num(max));
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:265
    public static object _has_trait(datum thing = null, object trait = null)
    {
        return Dm.num(HAS_TRAIT(thing, trait));
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:268
    public static void _add_trait(datum thing = null, object trait = null, object source = null)
    {
        ADD_TRAIT(thing, trait, source);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:271
    public static void _remove_trait(datum thing = null, object trait = null, object source = null)
    {
        REMOVE_TRAIT(thing, trait, source);
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:274
    public static void _winset(object player = null, object control_id = null, object @params = null)
    {
        admin_deferred("code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:275", "_winset: BYOND's winset() on a client's skin (the port has no skin)");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:277
    public static object _winget(object player = null, object control_id = null, object @params = null)
    {
        admin_deferred("code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:278", "_winget: BYOND's winget() on a client's skin (the port has no skin)");
        return null;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:280
    public static object _text2path(object text = null) => text2path(Dm.str(text));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:283
    public static object _turn(object dir = null, object angle = null) => turn(dir, Dm.num(angle));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:286
    public static object _view(object Dist = null, object Center = null) => view(Dist, Center ?? usr);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:289
    public static object _viewers(object Dist = null, object Center = null) => viewers(Dist, Center ?? usr);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:292
    public static object _generator(object type = null, object A = null, object B = null, object rand = null) => generator(type ?? "num", A ?? 0, B ?? 1, rand ?? UNIFORM_RAND);

    /// Auxtools REALLY doesn't know how to handle filters as values;
    /// when passed as arguments to auxtools-called procs, they aren't simply treated as nulls -
    /// they don't even count towards the length of args.
    /// For example, calling some_proc([a filter], foo, bar) from auxtools
    /// is equivalent to calling some_proc(foo, bar). Thus, we can't use _animate directly on filters.
    /// Use this to perform animation steps on a filter. Consecutive steps on the same filter can be
    /// achieved by calling _animate with no target.
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:302
    public static void _animate_filter(atom target = null, object filter_index = null, object set_vars = null, float? time = null, float? loop = null, object easing = null, object flags = null)
    {
        admin_deferred("code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:306", "_animate_filter: animate() of a filter (the port's atoms have no filters to animate)");
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:309
    public static object _is_type_in_typecache(object thing_to_check = null, object typecache = null) => is_type_in_typecache(thing_to_check, typecache);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:312
    public static object _floor(object a = null) => floor(Dm.num(a));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:315
    public static object _ceil(object a = null) => ceil(Dm.num(a));

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:318
    public static object _typesof(object a = null, float? subtypes_only = null)
    {
        object dot = typesof(a);
        if (Dm.truthy(subtypes_only ?? FALSE))
            dot = Dm.sub(dot, a);
        return dot;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:323
    public static object _html_encode(object text = null) => html_encode(text);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:326
    public static object _html_decode(object text = null) => html_decode(text);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:329
    public static object _url_encode(object text = null) => url_encode(text);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_wrappers.dm:332
    public static object _url_decode(object text = null) => Uri.UnescapeDataString(Dm.text("[]", text)); // tg's url_decode (rust_g_overrides.dm:3, rust-g's percent decoding)
}

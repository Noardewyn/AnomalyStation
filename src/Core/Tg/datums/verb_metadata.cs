// Translated from tgstation (snapshot 1d99bd7f): code/datums/verb_metadata.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Silicons SI4 (D326): the whole file. The var blocks are generated. The VERB_ARG statics that call ____register_verb_arg from a game
// verb's body run from its metadata's register_args (the context verbs Pull, Examine and Point To, whose argument SSverbs asks for when
// the verb is typed without a target); the other game verbs' stay out (rules 10.6, living.cs's __gvb_succumb), so invoke_verb prompts
// for none of theirs. An admin verb registers its own from __avd_register_args (D362, DV911).

// tg: code/datums/verb_metadata.dm:1
public partial class datum_verb_metadata : datum
{
    // tg: code/datums/verb_metadata.dm:10
    public virtual void assign_to(object target = null)
    {
        add_verb(target, verb_path);
    }

    // tg: code/datums/verb_metadata.dm:13
    public virtual void unassign_from(object target = null)
    {
        remove_verb(target, verb_path);
    }

    /// <summary>
    /// The port's home of the VERB_ARG statics in the verb's body (<c>var/static/____reg_x = ____register_verb_arg(__TYPE__, __PROC__, ...)</c>,
    /// __DEFINES/verb.dm:179-189): BYOND evaluates them at world start; SSverbs' initialize_verb_types calls this once, just before it reads
    /// <c>GLOB.____pending_verb_args</c>. A verb with arguments overrides it with one register call per VERB_ARG line, in order.
    /// </summary>
    public virtual void register_args()
    {
    }
}

// tg: code/datums/verb_metadata.dm:16
public partial class datum_verb_arg_metadata : datum
{
    /// The longest text a message argument of a verb may be (tg has no limit; SDQL2's query text is the longest one known).
    public const int MAX_VERB_MESSAGE_LENGTH = 16384;

    // tg: code/datums/verb_metadata.dm:24
    public virtual async DmTask<object> prompt(client user = null, object verb_name = null)
    {
        if (Dm.eq(source, VERB_ARG_SOURCE_LIST) && Dm.truthy(Dm.length(options)))
            return await tgui_input_list(user, name, verb_name, options);
        float flags = Dm.num(arg_type);
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_NUM)))
            return await tgui_input_number(user, name, verb_name);
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_TEXT)))
            return await tgui_input_text(user, name, verb_name);
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_MESSAGE)))
            return await tgui_input_text(user, name, verb_name, max_length: MAX_VERB_MESSAGE_LENGTH, multiline: TRUE);
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_SOUND)))
            return await pick_game_sound(user, name, verb_name); // as null|sound (DEVIATION(DV1039): one of the game's own sounds)
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_TYPEPATH)))
        {
            if (!Dm.truthy(type_path))
                return "";
            return await Dm.input(user, name, verb_name, typesof(type_path)); // as null|anything in typesof(type_path)
        }
        DmList targets = get_targets(user);
        if (Dm.truthy(Dm.length(targets)))
            return await tgui_input_list(user, name, verb_name, sort_names(targets) as DmList);
        return null;
    }

    // tg: code/datums/verb_metadata.dm:77
    public override async DmTask New(params object[] __extra)
    {
        name = Dm.arg(__extra, 0);
        arg_type = Dm.arg(__extra, 1);
        type_path = Dm.arg(__extra, 2);
        source = Dm.arg(__extra, 3);
        options = Dm.arg(__extra, 4) as DmList;
        view_range = Dm.arg(__extra, 5);
        await DmTask.CompletedTask;
    }

    // tg: code/datums/verb_metadata.dm:85
    public virtual DmList get_targets(client viewer = null)
    {
        if (Dm.eq(source, VERB_ARG_SOURCE_WORLD))
            return get_world_targets(viewer);
        if (Dm.eq(source, VERB_ARG_SOURCE_VIEW))
            return get_view_targets(viewer);
        return Dm.list();
    }

    // tg: code/datums/verb_metadata.dm:93
    // DEVIATION: tg's chain of ifs gives the first kind a verb's flags name, so Atom ProcCall, Explosion, EM Pulse and Delete (flags that name several
    // kinds) list only the mobs; here each kind the flags name adds its targets (mobs, areas, the turfs of the admin and the players, what is in view).
    public virtual DmList get_world_targets(client viewer = null)
    {
        float flags = Dm.num(arg_type);
        DmList targets = Dm.list();
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_MOB)))
            targets = GLOB.mob_list;
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_AREA)))
            targets = union_targets(targets, get_sorted_areas() as DmList);
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_TURF)))
        {
            DmList turfs = Dm.list();
            if (viewer.mob != null)
            {
                turf admin_turf = get_turf(viewer.mob);
                if (admin_turf != null)
                    turfs.Add(admin_turf);
            }
            foreach (mob player in Dm.each<mob>(GLOB.player_list))
            {
                turf player_turf = get_turf(player);
                if (player_turf != null)
                    Dm.combine(ref turfs, player_turf);
            }
            targets = union_targets(targets, turfs);
        }
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_OBJ | VERB_ARG_TYPE_DATUM | VERB_ARG_TYPE_ATOM)))
        {
            if (viewer.mob != null)
                targets = union_targets(targets, view(viewer.view, viewer.mob));
        }
        return targets;
    }

    // the targets so far with the new ones that are not in them (a copy once something is added; the lists are never changed)
    private static DmList union_targets(DmList targets, DmList more)
    {
        if (!Dm.truthy(Dm.length(targets)))
            return more;
        DmList result = Dm.list();
        foreach (object item in Dm.each(targets))
            result.Add(item);
        foreach (object item in Dm.each(more))
            if (!Dm.@in(item, result))
                result.Add(item);
        return result;
    }

    // tg: code/datums/verb_metadata.dm:114
    public virtual DmList get_view_targets(client viewer = null)
    {
        if (viewer.mob == null)
            return Dm.list();
        DmList visible = Dm.truthy(view_range) ? oview(view_range, viewer.mob) : view(viewer.view, viewer.mob);
        float flags = Dm.num(arg_type);
        if (!Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_MOB | VERB_ARG_TYPE_OBJ | VERB_ARG_TYPE_TURF)))
            return visible;
        DmList filtered = Dm.list();
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_MOB)))
        {
            foreach (mob target in Dm.each<mob>(visible))
                filtered.Add(target);
        }
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_OBJ)))
        {
            foreach (obj target in Dm.each<obj>(visible))
                filtered.Add(target);
        }
        if (Dm.truthy(Dm.bitand(flags, VERB_ARG_TYPE_TURF)))
        {
            foreach (turf target in Dm.each<turf>(visible))
                filtered.Add(target);
        }
        return filtered;
    }
}

public partial class datum_controller_global_vars
{
    // tg: code/datums/verb_metadata.dm:132  GLOBAL_LIST_INIT(____pending_verb_args, list())
    public DmList ____pending_verb_args;

    // tg: code/datums/verb_metadata.dm:132  (GLOBAL_MANAGED(____pending_verb_args, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobal____pending_verb_args()
    {
        ____pending_verb_args = Dm.list();
        Dm.append(ref gvars_datum_init_order, "____pending_verb_args");
    }
}

public static partial class GlobalProcs
{
    // tg: code/datums/verb_metadata.dm:44
    public static async DmTask<DmList> ____collect_verb_args(client user = null, object verb_name = null, DmList arguments = null, DmList positional_args = null)
    {
        DmList structured_args = Dm.list();

        object context_target = null;
        if (Dm.truthy(Dm.length(positional_args)) && Dm.@in(VERB_ARG_CONTEXT_TARGET_KEY, positional_args))
        {
            context_target = positional_args[VERB_ARG_CONTEXT_TARGET_KEY];
            Dm.remove(ref positional_args, VERB_ARG_CONTEXT_TARGET_KEY);
        }

        if (Dm.truthy(Dm.length(positional_args)) && Dm.truthy(Dm.length(arguments)))
        {
            if (positional_args.IsAlist) // istype(positional_args, /alist)
            {
                foreach (datum_verb_arg_metadata arg in Dm.each<datum_verb_arg_metadata>(arguments))
                {
                    if (positional_args[arg.name] != null)
                        structured_args[arg.name] = positional_args[arg.name];
                }
            }
            else
            {
                for (int i = 1; i <= Math.Min(Dm.length(positional_args), Dm.length(arguments)); i++)
                {
                    var arg = arguments[i] as datum_verb_arg_metadata;
                    structured_args[arg.name] = positional_args[i];
                }
            }
        }

        if (context_target != null && Dm.truthy(Dm.length(arguments)))
        {
            foreach (datum_verb_arg_metadata arg in Dm.each<datum_verb_arg_metadata>(arguments))
            {
                if (structured_args[arg.name] == null && (Dm.eq(arg.source, VERB_ARG_SOURCE_WORLD) || Dm.eq(arg.source, VERB_ARG_SOURCE_VIEW)))
                {
                    structured_args[arg.name] = context_target;
                    break;
                }
            }
        }

        foreach (datum_verb_arg_metadata arg in Dm.each<datum_verb_arg_metadata>(arguments))
        {
            if (structured_args[arg.name] != null)
                continue;
            object value = await arg.prompt(user, verb_name);
            if (value == null)
                return null;
            structured_args[arg.name] = value;
        }
        return structured_args;
    }

    // tg: code/datums/verb_metadata.dm:134
    public static object ____register_verb_arg(object owner_type = null, object proc_path = null, object arg_name = null, object arg_type = null, object arg_type_path = null, object arg_source = null, object arg_view_range = null)
    {
        object verb_key;
        if (ispath(owner_type, typeof(datum_admin_verb)))
            verb_key = owner_type;
        else
            verb_key = proc_path;

        if (!Dm.truthy(GLOB.____pending_verb_args[verb_key]))
            GLOB.____pending_verb_args[verb_key] = Dm.list();
        ((DmList)GLOB.____pending_verb_args[verb_key]).Add(Dm.list(Dm.@new<datum_verb_arg_metadata>(arg_name, arg_type, arg_type_path, arg_source, null, arg_view_range)));
        return TRUE;
    }

    // tg: code/datums/verb_metadata.dm:146
    public static object ____register_verb_arg_list(object owner_type = null, object proc_path = null, object arg_name = null, DmList options = null)
    {
        object verb_key;
        if (ispath(owner_type, typeof(datum_admin_verb)))
            verb_key = owner_type;
        else
            verb_key = proc_path;

        if (!Dm.truthy(GLOB.____pending_verb_args[verb_key]))
            GLOB.____pending_verb_args[verb_key] = Dm.list();
        ((DmList)GLOB.____pending_verb_args[verb_key]).Add(Dm.list(Dm.@new<datum_verb_arg_metadata>(arg_name, VERB_ARG_TYPE_TEXT, null, VERB_ARG_SOURCE_LIST, options)));
        return TRUE;
    }
}

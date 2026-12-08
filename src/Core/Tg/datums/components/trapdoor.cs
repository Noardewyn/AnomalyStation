// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/trapdoor.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the trapdoor component (a floor that its linked controller drops open to the level below, then shuts again),
// the trapdoor controller assembly, its remote and the parts kit. The mapped trapdoor placer is in mapping_helpers.cs. The var
// blocks are generated (D111).

/**
 * ## trapdoor component!
 *
 * component attached to floors to turn them into trapdoors, a constructable trap that when signalled drops people to the level below.
 * assembly code at the bottom of this file
 */
// tg: code/datums/components/trapdoor.dm:12
public partial class datum_component_trapdoor : datum_component
{
    ///distance a trapdoor will accept a link request.
    // tg: code/datums/components/trapdoor.dm:4  #define TRAPDOOR_LINKING_SEARCH_RANGE 4
    public const int TRAPDOOR_LINKING_SEARCH_RANGE = 4;

    ///makes this file more legible
    // tg: code/datums/components/trapdoor.dm:2  #define IS_OPEN(parent) isgroundlessturf(parent)
    public static bool IS_OPEN(object parent) => isgroundlessturf(parent);

    /// overlay that makes trapdoors more obvious
    // tg: code/datums/components/trapdoor.dm:24  var/static/trapdoor_overlay (made in the first Initialize, rules 10.6)
    public static mutable_appearance trapdoor_overlay
    {
        get => TgState.Current.datum_component_trapdoor__trapdoor_overlay;
        set => TgState.Current.datum_component_trapdoor__trapdoor_overlay = value;
    }

    // tg: code/datums/components/trapdoor.dm:41
    [DmParams("starts_open", "trapdoor_turf_path", "trapdoor_baseturfs", "assembly", "conspicuous", "carried_decals", "autoclose")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object starts_open = Dm.arg(__extra, 0), trapdoor_turf_path = Dm.arg(__extra, 1), trapdoor_baseturfs = Dm.arg(__extra, 2);
        obj_item_assembly_trapdoor assembly = Dm.arg(__extra, 3) as obj_item_assembly_trapdoor;
        object conspicuous = Dm.arg(__extra, 4) ?? TRUE;
        DmList carried_decals = Dm.arg(__extra, 5) as DmList;
        object autoclose = Dm.arg(__extra, 6) ?? TRUE;
        if (!isopenturf(parent))
            return COMPONENT_INCOMPATIBLE;

        this.conspicuous = conspicuous;
        this.assembly = assembly;
        this.autoclose = Dm.num(autoclose);
        if (carried_decals != null)
            stored_decals = carried_decals.Copy();

        trapdoor_overlay ??= (mutable_appearance)mutable_appearance(Dm.resource("icons/turf/overlays.dmi"), "border_black", ABOVE_NORMAL_TURF_LAYER);

        turf parent_turf = (turf)parent;
        if (Dm.truthy(SSshuttle?.get_containing_shuttle(parent_turf)))
            on_shuttle = TRUE;

        if (IS_OPEN(parent))
        {
            openspace_trapdoor_setup(trapdoor_turf_path, trapdoor_baseturfs);
            if (Dm.truthy(this.autoclose))
                _addtimer(Dm.@new<datum_callback>(this, nameof(try_closing)), autoclose_delay, file: "code/datums/components/trapdoor.dm", line: 61);
        }
        else
            await tile_trapdoor_setup();

        if (Dm.truthy(starts_open))
            await try_opening();
        return null;
    }

    // tg: code/datums/components/trapdoor.dm:68
    public override async DmTask<object> PostTransfer(datum new_parent = null)
    {
        if (!isopenturf(new_parent))
        {
            if (isatom(new_parent))
            {
                atom new_parent_atom = (atom)new_parent;
                new_parent_atom.visible_message(span_warning(I18n.T("The trapdoor mechanism under [] is broken!", new_parent_atom)));
            }
            return COMPONENT_NOTRANSFER;
        }
        if (Dm.truthy(SSshuttle?.get_containing_shuttle(new_parent as atom)))
            on_shuttle = TRUE;
        else
            on_shuttle = FALSE;
        return null;
    }

    // tg: code/datums/components/trapdoor.dm:79
    public virtual bool is_under_shuttle()
    {
        turf parent_turf = (turf)parent;
        float shuttle_skipover_depth = Dm.num(parent_turf.depth_to_find_baseturf(typeof(turf_baseturf_skipover_shuttle)));
        return shuttle_skipover_depth != 0 && Dm.num(parent_turf.depth_to_find_baseturf(typeof(turf_baseturf_skipover_trapdoor))) > shuttle_skipover_depth;
    }

    ///initializing as an opened trapdoor, we need to trust that we were given the data by a closed trapdoor
    // tg: code/datums/components/trapdoor.dm:85
    public virtual void openspace_trapdoor_setup(object trapdoor_turf_path = null, object trapdoor_baseturfs = null)
    {
        this.trapdoor_turf_path = trapdoor_turf_path;
        this.trapdoor_baseturfs = trapdoor_baseturfs as DmList;
    }

    ///initializing as a closed trapdoor, we need to take data from the tile we're on to give it to the open state to store
    // tg: code/datums/components/trapdoor.dm:90
    public virtual async DmTask tile_trapdoor_setup()
    {
        trapdoor_turf_path = parent.type;
        await insert_trapdoor_skipover();
        if (stored_decals.len != 0)
            await reapply_all_decals();
        if (Dm.truthy(conspicuous))
        {
            turf parent_turf = (turf)parent;
            parent_turf.add_overlay(trapdoor_overlay);
        }
    }

    // tg: code/datums/components/trapdoor.dm:99
    public virtual async DmTask insert_trapdoor_skipover()
    {
        turf parent_turf = (turf)parent;
        if (Dm.truthy(parent_turf.depth_to_find_baseturf(typeof(turf_baseturf_skipover_trapdoor))))
            return;
        object shuttle_level = parent_turf.level_to_find_baseturf(typeof(turf_baseturf_skipover_shuttle));
        await parent_turf.insert_baseturf((Dm.truthy(shuttle_level) ? Dm.num(shuttle_level) : 1) + 1, typeof(turf_baseturf_skipover_trapdoor));
    }

    // tg: code/datums/components/trapdoor.dm:105
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_TURF_CHANGE, nameof(turf_changed_pre));
        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        if (this.assembly == null)
            RegisterSignal(SSdcs, COMSIG_GLOB_TRAPDOOR_LINK, nameof(on_link_requested));
        else
        {
            RegisterSignal(assembly, COMSIG_ASSEMBLY_PULSED, nameof(toggle_trapdoor));
            RegisterSignal(parent, COMSIG_ATOM_TOOL_ACT(TOOL_MULTITOOL), nameof(try_unlink));
        }
        RegisterSignal(parent, COMSIG_ATOM_ITEM_INTERACTION, nameof(try_link));
        RegisterSignal(parent, COMSIG_SHUTTLE_TURF_SHOULD_MOVE_SPECIAL, nameof(should_move_special));
        RegisterSignal(parent, COMSIG_SHUTTLE_TURF_ON_MOVE_SPECIAL, nameof(on_move_special));
    }

    // tg: code/datums/components/trapdoor.dm:118
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await base.UnregisterFromParent(__extra);
        UnregisterSignal(SSdcs, COMSIG_GLOB_TRAPDOOR_LINK);
        if (assembly != null)
            UnregisterSignal(assembly, COMSIG_ASSEMBLY_PULSED);
        UnregisterSignal(parent, COMSIG_TURF_CHANGE);
        UnregisterSignal(parent, COMSIG_ATOM_EXAMINE);
        UnregisterSignal(parent, COMSIG_ATOM_TOOL_ACT(TOOL_MULTITOOL));
        UnregisterSignal(parent, COMSIG_ATOM_ITEM_INTERACTION);
        UnregisterSignal(parent, COMSIG_SHUTTLE_TURF_SHOULD_MOVE_SPECIAL);
        UnregisterSignal(parent, COMSIG_SHUTTLE_TURF_ON_MOVE_SPECIAL);
    }

    // tg: code/datums/components/trapdoor.dm:130
    [SignalHandler]
    public virtual object try_unlink(turf source = null, mob user = null, obj_item tool = null)
    {
        if (is_under_shuttle())
            return null;
        if (assembly == null)
            return null;
        if (IS_OPEN(parent))
        {
            source.balloon_alert(user, I18n.T("can't unlink trapdoor when its open"));
            return null;
        }
        source.balloon_alert(user, I18n.T("unlinking trapdoor"));
        Waiting.Detach(async_try_unlink(source, user, tool)); // INVOKE_ASYNC(src, PROC_REF(async_try_unlink), source, user, tool)
        return null;
    }

    // tg: code/datums/components/trapdoor.dm:143
    [SignalHandler]
    public virtual object try_link(turf source = null, mob user = null, obj_item tool = null, params object[] __extra)
    {
        if (is_under_shuttle())
            return null;
        if (tool is not obj_item_trapdoor_remote remote)
            return null;
        if (remote.internals == null)
        {
            source.balloon_alert(user, I18n.T("missing internals"));
            return null;
        }
        if (IS_OPEN(parent))
        {
            source.balloon_alert(user, I18n.T("can't link trapdoor when its open"));
            return null;
        }
        if (assembly != null)
        {
            source.balloon_alert(user, I18n.T("already linked"));
            return null;
        }
        source.balloon_alert(user, I18n.T("linking trapdoor"));
        Waiting.Detach(async_try_link(source, user, remote)); // INVOKE_ASYNC(src, PROC_REF(async_try_link), source, user, tool)
        return null;
    }

    // tg: code/datums/components/trapdoor.dm:162
    public virtual async DmTask async_try_link(turf source = null, mob user = null, obj_item_trapdoor_remote remote = null)
    {
        if (!Dm.truthy(await do_after(user, 2 * SECONDS, target: source)))
            return;
        if (QDELETED(this))
            return;
        if (IS_OPEN(parent))
        {
            source.balloon_alert(user, I18n.T("can't link trapdoor when its open"));
            return;
        }
        this.assembly = remote.internals;
        assembly.linked = Dm.num(assembly.linked) + 1;
        source.balloon_alert(user, I18n.T("trapdoor linked"));
        UnregisterSignal(SSdcs, COMSIG_GLOB_TRAPDOOR_LINK);
        RegisterSignal(assembly, COMSIG_ASSEMBLY_PULSED, nameof(toggle_trapdoor));
        RegisterSignal(parent, COMSIG_ATOM_TOOL_ACT(TOOL_MULTITOOL), nameof(try_unlink));
    }

    // tg: code/datums/components/trapdoor.dm:177
    public virtual async DmTask async_try_unlink(turf source = null, mob user = null, obj_item tool = null)
    {
        if (!Dm.truthy(await do_after(user, 5 * SECONDS, target: source)))
            return;
        if (QDELETED(this))
            return;
        if (IS_OPEN(parent))
        {
            source.balloon_alert(user, I18n.T("can't unlink trapdoor when its open"));
            return;
        }
        assembly.linked = Math.Max(Dm.num(assembly.linked) - 1, 0);
        stored_decals = Dm.list();
        UnregisterSignal(assembly, COMSIG_ASSEMBLY_PULSED);
        UnregisterSignal(parent, COMSIG_ATOM_TOOL_ACT(TOOL_MULTITOOL));
        RegisterSignal(SSdcs, COMSIG_GLOB_TRAPDOOR_LINK, nameof(on_link_requested));
        assembly = null;
        source.balloon_alert(user, I18n.T("trapdoor unlinked"));
    }

    // tg: code/datums/components/trapdoor.dm:193
    [SignalHandler]
    public virtual void decal_detached(datum source = null, object description = null, object cleanable = null, object directional = null, object pic = null)
    {
        ///so it adds the list to the list, not appending it to the end. thank you byond, very cool.
        Dm.append(ref stored_decals, Dm.list(Dm.list(description, cleanable, directional, pic)));
    }

    /**
     * ## reapply_all_decals
     *
     * changing turfs does not bring over decals, so we must perform a little bit of element reapplication.
     */
    // tg: code/datums/components/trapdoor.dm:203
    public virtual async DmTask reapply_all_decals()
    {
        if (is_under_shuttle())
            return;
        foreach (DmList element_data in Dm.each_cast<DmList>(stored_decals))
            await apply_decal(element_data[1], element_data[2], element_data[3], element_data[4]);
        stored_decals = Dm.list();
    }

    /// small proc that takes passed arguments and drops it into a new element
    // tg: code/datums/components/trapdoor.dm:211
    public virtual async DmTask apply_decal(object description = null, object cleanable = null, object directional = null, object pic = null)
    {
        await parent.AddElement(typeof(datum_element_decal), Dm.named("_description", description), Dm.named("_cleanable", cleanable), Dm.named("_dir", directional), Dm.named("_pic", pic));
    }

    ///called by linking remotes to tie an assembly to the trapdoor
    // tg: code/datums/components/trapdoor.dm:215
    [SignalHandler]
    public virtual object on_link_requested(datum source = null, obj_item_assembly_trapdoor assembly = null)
    {
        if (get_dist(parent, assembly) > TRAPDOOR_LINKING_SEARCH_RANGE)
            return null;
        object dot = LINKED_UP;
        this.assembly = assembly;
        assembly.linked = Dm.num(assembly.linked) + 1;
        UnregisterSignal(SSdcs, COMSIG_GLOB_TRAPDOOR_LINK);
        RegisterSignal(assembly, COMSIG_ASSEMBLY_PULSED, nameof(toggle_trapdoor));
        RegisterSignal(parent, COMSIG_ATOM_TOOL_ACT(TOOL_MULTITOOL), nameof(try_unlink));
        return dot;
    }

    ///signal called by our assembly being pulsed
    // tg: code/datums/components/trapdoor.dm:227
    [SignalHandler]
    public virtual void toggle_trapdoor(datum source = null)
    {
        if (assembly != null)
            autoclose = assembly.autoclose;
        if (!IS_OPEN(parent))
            Waiting.NoSleep(try_opening());
        else
            Waiting.NoSleep(try_closing());
    }

    ///signal called by turf changing
    // tg: code/datums/components/trapdoor.dm:237
    [SignalHandler]
    public virtual void turf_changed_pre(datum source = null, object path = null, object new_baseturfs = null, object flags = null, DmList post_change_callbacks = null)
    {
        turf_open dying_trapdoor = parent as turf_open;
        if (!Dm.truthy(Dm.bitand(flags, CHANGETURF_TRAPDOOR_INDUCED))) //not a process of the trapdoor
        {
            if (!IS_OPEN(parent) && !ispath(path, typeof(turf_closed)) && islist(new_baseturfs) && ((DmList)new_baseturfs).Find(typeof(turf_baseturf_skipover_trapdoor)) != 0) // allow people to place tiles on plating / change tiles without breaking the trapdoor
            {
                Dm.append(ref post_change_callbacks, Dm.@new<datum_callback>(this, nameof(carry_over_trapdoor), path, null, conspicuous, assembly));
                return;
            }
            // otherwise, break trapdoor
            ((atom)parent).visible_message(span_warning(I18n.T("The trapdoor mechanism in [] is broken!", dying_trapdoor ?? parent)));
            if (assembly != null)
            {
                assembly.linked = Math.Max(Dm.num(assembly.linked) - 1, 0);
                stored_decals.Cut();
                assembly = null;
            }
            return;
        }
        Dm.append(ref post_change_callbacks, Dm.@new<datum_callback>(this, nameof(carry_over_trapdoor), trapdoor_turf_path, trapdoor_baseturfs, conspicuous, assembly));
    }

    /**
     * ## carry_over_trapdoor
     *
     * applies the trapdoor to the new turf (created by the last trapdoor)
     * apparently callbacks with arguments on invoke and the callback itself have the callback args go first. interesting!
     */
    // tg: code/datums/components/trapdoor.dm:259
    public virtual async DmTask carry_over_trapdoor(object trapdoor_turf_path = null, object trapdoor_baseturfs = null, object conspicuous = null, object assembly = null, turf new_turf = null)
    {
        await new_turf.AddComponent(typeof(datum_component_trapdoor), FALSE, trapdoor_turf_path, trapdoor_baseturfs, assembly, conspicuous, stored_decals, autoclose);
    }

    /**
     * ## on_examine
     *
     * examine message for conspicuous trapdoors that makes it obvious
     */
    // tg: code/datums/components/trapdoor.dm:267
    [SignalHandler]
    public virtual void on_examine(datum source = null, mob user = null, DmList examine_text = null)
    {
        if (is_under_shuttle())
            return;
        if (Dm.truthy(conspicuous))
            examine_text.Add(I18n.T("There seems to be a tiny gap around this tile with some wires that you might be able to pulse with a <b>multitool</b>."));
    }

    /**
     * ## try_opening
     *
     * small proc for opening the turf into openspace
     * there are no checks for opening a trapdoor, but closed has some
     */
    // tg: code/datums/components/trapdoor.dm:280
    public virtual async DmTask try_opening()
    {
        turf trapdoor_turf = (turf)parent;
        object opening_depth = trapdoor_turf.depth_to_find_baseturf(typeof(turf_baseturf_skipover_trapdoor));
        if (!Dm.truthy(opening_depth))
        {
            stack_trace("Could not find baseturf skipover for trapdoor", "code/datums/components/trapdoor.dm", 284);
            return;
        }
        if (is_under_shuttle())
            return;
        ///we want to save this turf's decals as they were right before deletion, so this is the point where we begin listening
        if (assembly != null)
            RegisterSignal(parent, COMSIG_TURF_DECAL_DETACHED, nameof(decal_detached));
        playsound(trapdoor_turf, Dm.resource("sound/machines/trapdoor/trapdoor_open.ogg"), 50);
        trapdoor_baseturfs = trapdoor_turf.get_baseturfs_to_depth(opening_depth) as DmList;
        trapdoor_turf.visible_message(span_warning(I18n.T("[] swings open!", trapdoor_turf)));
        await trapdoor_turf.ScrapeAway(Dm.num(opening_depth), flags: Dm.bitor(CHANGETURF_INHERIT_AIR, CHANGETURF_TRAPDOOR_INDUCED));
    }

    /**
     * ## try_closing
     *
     * small proc for closing the turf back into what it should be
     * trapdoor can be blocked by building things on the openspace turf
     */
    // tg: code/datums/components/trapdoor.dm:302
    public virtual async DmTask try_closing()
    {
        turf trapdoor_turf = (turf)parent;
        obj_structure_lattice blocking = Dm.locate<obj_structure_lattice>(trapdoor_turf);
        if (blocking != null)
        {
            trapdoor_turf.visible_message(span_warning(I18n.T("The trapdoor mechanism in [] tries to shut, but is jammed by []!", trapdoor_turf, blocking)));
            return;
        }
        playsound(trapdoor_turf, Dm.resource("sound/machines/trapdoor/trapdoor_shut.ogg"), 50);
        trapdoor_turf.visible_message(span_warning(I18n.T("The trapdoor mechanism in [] swings shut!", trapdoor_turf)));
        DmList new_baseturfs = Dm.list();
        Dm.append(ref new_baseturfs, trapdoor_turf.baseturfs);
        Dm.append(ref new_baseturfs, trapdoor_turf.type);
        if (Dm.truthy(on_shuttle))
            Dm.append(ref new_baseturfs, typeof(turf_baseturf_skipover_shuttle));
        Dm.append(ref new_baseturfs, trapdoor_baseturfs);
        trapdoor_baseturfs = null;
        await trapdoor_turf.ChangeTurf(trapdoor_turf_path, new_baseturfs, flags: Dm.bitor(CHANGETURF_INHERIT_AIR, CHANGETURF_TRAPDOOR_INDUCED));
    }

    // tg: code/datums/components/trapdoor.dm:319
    [SignalHandler]
    public virtual object should_move_special(datum source = null)
    {
        turf source_turf = source as turf;
        return IS_OPEN(source_turf) && !is_under_shuttle() ? TRUE : FALSE;
    }

    // tg: code/datums/components/trapdoor.dm:324
    [SignalHandler]
    public virtual void on_move_special(datum source = null, turf new_turf = null)
    {
        Waiting.NoSleep(new_turf.TakeComponent(this));
    }
}

// tg: code/datums/components/trapdoor.dm:330
public partial class obj_item_assembly_trapdoor : obj_item_assembly
{
    // tg: code/datums/components/trapdoor.dm:344
    public override object pulsed(mob pulser = null)
    {
        object dot = base.pulsed(pulser);
        if (Dm.num(linked) > 0)
            return dot;
        if (!(search_cooldown <= world.time)) // COOLDOWN_FINISHED(src, search_cooldown), inline
        {
            if (loc != null && pulser != null)
                loc.balloon_alert(pulser, I18n.T("linking on cooldown!"));
            return dot;
        }
        attempt_link_up();
        search_cooldown = world.time + search_cooldown_time; // COOLDOWN_START(src, search_cooldown, search_cooldown_time)
        return dot;
    }

    // tg: code/datums/components/trapdoor.dm:355
    public virtual void attempt_link_up()
    {
        turf assembly_turf = get_turf(this);
        if (!(search_cooldown <= world.time)) // COOLDOWN_FINISHED(src, search_cooldown), inline
        {
            string timeleft = DisplayTimeText(Math.Max(0, search_cooldown - world.time)); // COOLDOWN_TIMELEFT(src, search_cooldown)
            assembly_turf.visible_message(span_warning(I18n.T("[] is on cooldown! Please wait [].", this, timeleft)), vision_distance: SAMETILE_MESSAGE_RANGE);
            return;
        }
        // SEND_GLOBAL_SIGNAL(COMSIG_GLOB_TRAPDOOR_LINK, src)
        if (Dm.truthy(Dm.bitand(SSdcs.SEND_SIGNAL(COMSIG_GLOB_TRAPDOOR_LINK, Dm.list(SSdcs, this)), LINKED_UP)))
        {
            playsound(assembly_turf, Dm.resource("sound/machines/chime.ogg"), 50, TRUE);
            assembly_turf.visible_message(span_notice(I18n.T("[] has linked up to a nearby trapdoor! You may now use it to check where the trapdoor is... be careful!", this)), vision_distance: SAMETILE_MESSAGE_RANGE);
        }
        else
        {
            playsound(assembly_turf, Dm.resource("sound/machines/buzz/buzz-sigh.ogg"), 50, FALSE);
            assembly_turf.visible_message(span_warning(I18n.T("[] has failed to find a trapdoor nearby to link to.", this)), vision_distance: SAMETILE_MESSAGE_RANGE);
        }
    }
}

/**
 * ## trapdoor remotes!
 *
 * Item that accepts the assembly for the internals and helps link/activate it.
 * This base type is an empty shell that needs the assembly added to it first to work.
 */
// tg: code/datums/components/trapdoor.dm:375
public partial class obj_item_trapdoor_remote : obj_item
{
    // tg: code/datums/components/trapdoor.dm:385
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        if (internals == null)
        {
            Dm.append(ref dot, span_warning(I18n.T("[] has no internals! It needs a trapdoor controller to function.", this)));
            return dot;
        }
        Dm.append(ref dot, span_notice(I18n.T("The internals can be removed with a screwdriver.")));
        if (!Dm.truthy(internals.linked))
        {
            Dm.append(ref dot, span_warning(I18n.T("[] is not linked to a trapdoor.", this)));
            Dm.append(ref dot, span_notice(I18n.T("[] will link to nearby trapdoors when used.", this)));
            return dot;
        }
        Dm.append(ref dot, span_notice(I18n.T("[] is linked to [] trapdoor(s).", this, internals.linked)));
        Dm.append(ref dot, span_notice(I18n.T("It can be linked to additional trapdoor(s) by using it on a trapdoor.")));
        Dm.append(ref dot, span_notice(I18n.T("Trapdoor can be unlinked with multitool.")));
        Dm.append(ref dot, span_notice(Dm.truthy(internals.autoclose) ? I18n.T("Autoclose is enabled, ctrl-click to toggle.") : I18n.T("Autoclose is disabled, ctrl-click to toggle.")));
        if (!(trapdoor_cooldown <= world.time)) // COOLDOWN_FINISHED(src, trapdoor_cooldown), inline
            Dm.append(ref dot, span_warning(I18n.T("It is on a short cooldown.")));
        return dot;
    }

    // tg: code/datums/components/trapdoor.dm:402
    public override async DmTask<object> screwdriver_act(mob_living user = null, obj_item tool = null)
    {
        object dot = await base.screwdriver_act(user, tool);
        if (internals == null)
        {
            to_chat(user, span_warning(I18n.T("[] has no internals!", this)));
            return dot;
        }
        to_chat(user, span_notice(I18n.T("You pop [] out of [].", internals, this)));
        await internals.forceMove(get_turf(this));
        internals = null;
        return dot;
    }

    // tg: code/datums/components/trapdoor.dm:411
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (tool is not obj_item_assembly_trapdoor assembly)
            return NONE;
        if (internals != null)
        {
            balloon_alert(user, I18n.T("doesn't fit!"));
            return ITEM_INTERACT_BLOCKING;
        }
        balloon_alert(user, I18n.T("added"));
        internals = assembly;
        await user.transferItemToLoc(assembly, this);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/datums/components/trapdoor.dm:422
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        object dot = await base.attack_self(user, modifiers, __extra);
        if (Dm.truthy(dot))
            return TRUE;

        if (internals == null)
        {
            user.balloon_alert(user, I18n.T("no device!"));
            return TRUE;
        }

        if (!Dm.truthy(internals.linked))
        {
            internals.pulsed(user);
            // The pulse linked successfully
            if (Dm.truthy(internals.linked))
                user.balloon_alert(user, I18n.T("linked [] trapdoors", internals.linked));
            // The pulse failed to link
            else
                user.balloon_alert(user, I18n.T("link failed!"));
            return TRUE;
        }

        if (!(trapdoor_cooldown <= world.time)) // COOLDOWN_FINISHED(src, trapdoor_cooldown), inline
        {
            user.balloon_alert(user, I18n.T("on cooldown!"));
            return TRUE;
        }

        user.balloon_alert(user, I18n.T("trapdoor triggered"));
        playsound(this, Dm.resource("sound/machines/terminal/terminal_prompt_confirm.ogg"), 50, FALSE);
        icon_state = "trapdoor_pressed";
        update_appearance();
        // VARSET_CALLBACK(src, icon_state, initial(icon_state)): ___callbackvarset is not declared (doorcontrol.cs' GAP(lead)); the
        // timer calls icon_state__varset
        _addtimer(Dm.@new<datum_callback>(this, nameof(icon_state__varset), Dm.initial(this, (obj_item_trapdoor_remote r) => r.icon_state)), trapdoor_cooldown_time, file: "code/datums/components/trapdoor.dm", line: 448);
        trapdoor_cooldown = world.time + trapdoor_cooldown_time; // COOLDOWN_START(src, trapdoor_cooldown, trapdoor_cooldown_time)
        internals.pulsed(user);
        return TRUE;
    }

    /// VARSET_CALLBACK(src, icon_state, value)'s target: ___callbackvarset's datum branch (varset_callback.dm:8-23) for the icon state.
    [DmCallable]
    public virtual void icon_state__varset(object value = null)
    {
        icon_state = value as string;
        update_appearance();
    }

    // tg: code/datums/components/trapdoor.dm:453
    public override async DmTask<object> item_ctrl_click(mob user = null)
    {
        if (!Dm.truthy(user.is_holding(this)))
            return CLICK_ACTION_BLOCKING;
        if (internals == null)
        {
            user.balloon_alert(user, I18n.T("no device!"));
            return CLICK_ACTION_BLOCKING;
        }

        internals.autoclose = Dm.truthy(internals.autoclose) ? FALSE : TRUE;
        user.balloon_alert(user, Dm.truthy(internals.autoclose) ? I18n.T("autoclose enabled") : I18n.T("autoclose disabled"));
        return CLICK_ACTION_SUCCESS;
    }
}

///subtype with internals already included. If you're giving a department a roundstart trapdoor, this is what you want
// tg: code/datums/components/trapdoor.dm:467
public partial class obj_item_trapdoor_remote_preloaded : obj_item_trapdoor_remote
{
    // tg: code/datums/components/trapdoor.dm:470
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        internals = Dm.@new<obj_item_assembly_trapdoor>(this);
        return dot;
    }
}

/// trapdoor parts kit, allows trapdoors to be made by players
// tg: code/datums/components/trapdoor.dm:475
public partial class obj_item_trapdoor_kit : obj_item
{
    // tg: code/datums/components/trapdoor.dm:483
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_openspace_item_click_handler)));
        return dot;
    }

    // tg: code/datums/components/trapdoor.dm:487
    public override async DmTask handle_openspace_click(turf target = null, mob user = null, DmList modifiers = null)
    {
        await interact_with_atom(target, user as mob_living, modifiers);
    }

    // tg: code/datums/components/trapdoor.dm:490
    public override async DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        turf target_turf = get_turf(interacting_with);
        if (!isopenspaceturf(target_turf))
            return NONE;
        in_use = TRUE;
        balloon_alert(user, I18n.T("constructing trapdoor"));
        if (!Dm.truthy(await do_after(user, 5 * SECONDS, interacting_with)))
        {
            in_use = FALSE;
            return ITEM_INTERACT_BLOCKING;
        }
        in_use = FALSE;
        if (!isopenspaceturf(target_turf)) // second check to make sure nothing changed during constructions
            return ITEM_INTERACT_BLOCKING;
        turf new_turf = await target_turf.place_on_top(typeof(turf_open_floor_plating), flags: CHANGETURF_INHERIT_AIR) as turf;
        await new_turf.AddComponent(typeof(datum_component_trapdoor), Dm.named("starts_open", FALSE), Dm.named("conspicuous", TRUE));
        balloon_alert(user, I18n.T("trapdoor constructed"));
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }
}

public sealed partial class TgState
{
    // tg: code/datums/components/trapdoor.dm:24  var/static/trapdoor_overlay (made in the first Initialize: datum_component_trapdoor)
    internal mutable_appearance datum_component_trapdoor__trapdoor_overlay;
}

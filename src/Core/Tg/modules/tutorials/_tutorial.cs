// Translated from tgstation (snapshot 1d99bd7f): code/modules/tutorials/_tutorial.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. tg's INSERT into tutorial_completions is the host database's (AdminSqlSeam, rules 13). The var blocks are generated,
// but for the manager's tutorial_type, a type path here.

/// The base for a contextual tutorial.
/// In order to give a tutorial to someone, use `SStutorials.suggest_tutorial(user, /datum/tutorial/subtype)`
// tg: code/modules/tutorials/_tutorial.dm:3
public partial class datum_tutorial : datum
{
    // tg: code/modules/tutorials/_tutorial.dm:14
    [DmParams("user")]
    public override async DmTask New(params object[] __extra)
    {
        mob user = Dm.arg<mob>(__extra, 0);
        this.user = user;

        RegisterSignals(user, Dm.list(COMSIG_QDELETING, COMSIG_MOB_LOGOUT), nameof(destroy_self));
    }

    // tg: code/modules/tutorials/_tutorial.dm:19
    public override object Destroy(float? force = null)
    {
        if (user.client != null)
        {
            Dm.remove(user.client.screen, instruction_screen);
            Dm.remove(user.client.screen, skip_button);
        }
        QDEL_NULL(ref instruction_screen);
        QDEL_NULL(ref skip_button);

        user = null;
        return base.Destroy(force);
    }

    /// Gets the [`/datum/tutorial_manager`] that owns this tutorial.
    // tg: code/modules/tutorials/_tutorial.dm:29
    public virtual datum_tutorial_manager manager()
        => SStutorials.tutorial_managers[type] as datum_tutorial_manager;

    /// The actual steps of the tutorial. Is given any excess arguments of suggest_tutorial.
    /// Must be overridden.
    // tg: code/modules/tutorials/_tutorial.dm:35
    public virtual object perform(params object[] __extra)
        => throw Dm.CRASH(Dm.text("[] does not override perform()", type), "code/modules/tutorials/_tutorial.dm", 37);

    /// Returns TRUE/FALSE if this tutorial should be given.
    /// If FALSE, does not mean it won't come back later.
    // tg: code/modules/tutorials/_tutorial.dm:41
    public virtual object should_perform(object user = null) => TRUE;

    /// Called by the tutorial when the user has successfully completed it.
    /// Will mark it as completed in the datbaase and kick off destruction of the tutorial.
    // tg: code/modules/tutorials/_tutorial.dm:47
    [SignalHandler, DmProtected, ShouldNotOverride]
    public virtual void complete()
    {
        manager().complete(user);
        perform_base_completion_effects();
    }

    /// As opposed to `complete()`, this merely hides the tutorial.
    /// This should be used when the user doesn't need the tutorial anymore, but didn't
    /// actually properly finish it.
    // tg: code/modules/tutorials/_tutorial.dm:58
    [SignalHandler, DmProtected, ShouldNotOverride]
    public virtual void dismiss()
    {
        manager().dismiss(user);
        perform_base_completion_effects();
    }

    // tg: code/modules/tutorials/_tutorial.dm:66  #define INSTRUCTION_SCREEN_DELAY (1 SECONDS)
    private const float INSTRUCTION_SCREEN_DELAY = 1 * SECONDS;

    // tg: code/modules/tutorials/_tutorial.dm:68
    [ShouldNotOverride]
    public virtual void perform_base_completion_effects()
    {
        object delay = perform_completion_effects_with_delay();

        if (instruction_screen != null)
        {
            animate(instruction_screen, Dm.named("time", INSTRUCTION_SCREEN_DELAY), Dm.named("alpha", 0), Dm.named("easing", SINE_EASING));
            animate(skip_button, Dm.named("time", INSTRUCTION_SCREEN_DELAY), Dm.named("alpha", 0), Dm.named("easing", SINE_EASING));
            delay = Dm.add(delay, INSTRUCTION_SCREEN_DELAY);
        }

        // QDEL_IN(src, delay) (__DEFINES/qdel.dm:59), expanded inline (rules 11.1 (f))
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), Dm.gt(delay, GC_FILTER_QUEUE) ? (object)WEAKREF(this) : this), Dm.num(delay),
            file: "code/modules/tutorials/_tutorial.dm", line: 79);
    }

    /// Called when the tutorial is being hidden, but before it is deleted.
    /// You should unregister signals and fade out any of your creations in here.
    /// Returns how long extra to delay the deletion.
    // tg: code/modules/tutorials/_tutorial.dm:84
    [DmProtected]
    public virtual object perform_completion_effects_with_delay() => 0;

    // tg: code/modules/tutorials/_tutorial.dm:92
    [SignalHandler, DmPrivate, ShouldNotOverride]
    public virtual void destroy_self()
    {
        manager().dismiss(user);
        qdel(this);
    }

    /// Shows a large piece of text on the user's screen with the given message.
    /// If a message already exists, will fade it out and replace it.
    // tg: code/modules/tutorials/_tutorial.dm:102
    [DmProtected]
    public virtual void show_instruction(object message = null)
    {
        if (skip_button == null)
        {
            skip_button = Dm.@new<atom_movable_screen_tutorial_skip>();
            if (user.client != null)
                Dm.append(user.client.screen, skip_button);
            RegisterSignal(skip_button, COMSIG_SCREEN_ELEMENT_CLICK, nameof(dismiss));
        }

        if (instruction_screen == null)
        {
            instruction_screen = Dm.@new<atom_movable_screen_tutorial_instruction>(null, null, message, user.client);
            if (user.client != null)
                Dm.append(user.client.screen, instruction_screen);
        }
        else
            instruction_screen.change_message(message);
    }

    /// Given a keybind and a message, will replace %KEY% in `message` with the first keybind they have.
    /// As a fallback, will return the third parameter, `message_without_keybinds`, if none are set.
    // tg: code/modules/tutorials/_tutorial.dm:117
    [DmProtected]
    public virtual object keybinding_message(Type keybinding_type = null, object message = null, object message_without_keybinds = null)
    {
        DmList keybinds = user.client?.prefs?.key_bindings?[Dm.initial(keybinding_type, (datum_keybinding k) => k.name)] as DmList;
        return keybinds?.len > 0 ? replacetext(message, "%KEY%", Dm.text("<b>[]</b>", keybinds[1])) : message_without_keybinds;
    }

    /// Creates a UI element with the given `icon_state`, starts it at `initial_screen_loc`, and animates it to `target_screen_loc`.
    /// Waits `animate_start_time` before moving.
    // tg: code/modules/tutorials/_tutorial.dm:125
    [DmProtected]
    public virtual atom_movable_screen animate_ui_element(object icon_state = null, object initial_screen_loc = null, object target_screen_loc = null, float animate_start_time = 0)
    {
        atom_movable_screen preview = Dm.@new<atom_movable_screen>();
        preview.icon = ui_style2icon(user.client?.prefs?.read_preference(typeof(datum_preference_choiced_ui_style)) is var style && Dm.truthy(style) ? style : GLOB.available_ui_styles[1]);
        preview.icon_state = Dm.str(icon_state);
        preview.mouse_opacity = MOUSE_OPACITY_TRANSPARENT;
        preview.screen_loc = "1,1";

        object view = user.client?.view;

        DmList origin_offsets = screen_loc_to_offset(initial_screen_loc, view);

        // A little offset to the right
        matrix origin_transform = TRANSLATE_MATRIX(Dm.num(origin_offsets[1]) - ICON_SIZE_X * 0.5f, Dm.num(origin_offsets[2]) - ICON_SIZE_Y * 1.5f);

        DmList target_offsets = screen_loc_to_offset(target_screen_loc, view);
        // `- world.icon_Size * 0.5` to patch over a likely bug in screen_loc_to_offset with CENTER, needs more looking at
        matrix animate_to_transform = TRANSLATE_MATRIX(Dm.num(target_offsets[1]) - ICON_SIZE_X * 1.5f, Dm.num(target_offsets[2]) - ICON_SIZE_Y);

        preview.transform = origin_transform;

        preview.alpha = 0;
        animate(preview, Dm.named("time", animate_start_time), Dm.named("alpha", 255), Dm.named("easing", CUBIC_EASING));
        animate(Dm.named("time", 1.4f * SECONDS)); // tg's animate(1.4 SECONDS): a step that only waits
        animate(Dm.named("transform", animate_to_transform), Dm.named("time", 2 * SECONDS), Dm.named("easing", Dm.bitor(SINE_EASING, EASE_IN)));
        animate(Dm.named("alpha", 0), Dm.named("time", 2.4f * SECONDS), Dm.named("easing", Dm.bitor(CUBIC_EASING, EASE_IN)), Dm.named("flags", ANIMATION_PARALLEL));

        if (user.client != null)
            Dm.append(user.client.screen, preview);

        return preview;
    }

    // DEVIATION(DV1351): tg starts a tutorial's moving picture at the pointer's place on the screen, the click's screen-loc. A click of the
    // 3D client on the world carries none (it is aimed with the crosshair in the middle of the view), so the picture starts there.
    protected static object TutorialStart(DmList modifiers)
        => modifiers?[SCREEN_LOC] is string loc && loc.Length > 0 ? loc : "CENTER,CENTER";

    // tg: code/__DEFINES/matrices.dm:3  #define TRANSLATE_MATRIX(offset_x, offset_y) matrix(1, 0, (offset_x), 0, 1, (offset_y))
    private static matrix TRANSLATE_MATRIX(float offset_x, float offset_y) => Dm.matrix(1, 0, offset_x, 0, 1, offset_y);
}

/// A singleton that manages when to create tutorials of a specific tutorial type.
// tg: code/modules/tutorials/_tutorial.dm:157
public partial class datum_tutorial_manager : datum
{
    // tg: code/modules/tutorials/_tutorial.dm:158  VAR_PRIVATE/datum/tutorial/tutorial_type: a type path
    public Type tutorial_type;

    // tg: code/modules/tutorials/_tutorial.dm:168
    [DmParams("tutorial_type")]
    public override async DmTask New(params object[] __extra)
    {
        Type tutorial_type = Dm.arg<Type>(__extra, 0);
        if (!ispath(tutorial_type, typeof(datum_tutorial)))
            throw Dm.CRASH("assertion failed: ispath(tutorial_type, /datum/tutorial)", "code/modules/tutorials/_tutorial.dm", 169);
        this.tutorial_type = tutorial_type;
    }

    // tg: code/modules/tutorials/_tutorial.dm:172
    public override object Destroy(float? force = null)
    {
        if (!Dm.truthy(force))
        {
            stack_trace(Dm.text("Something is trying to destroy [], which is a singleton", type), "code/modules/tutorials/_tutorial.dm", 174);
            return QDEL_HINT_LETMELIVE;
        }
        return base.Destroy(force);
    }

    /// Checks if we should perform the tutorial for the given user, and performs if so.
    /// Use `SStutorials.suggest_tutorial` instead of calling this directly.
    // tg: code/modules/tutorials/_tutorial.dm:180
    public virtual void try_perform(mob user = null, DmList arguments = null)
    {
        datum_tutorial tutorial = Dm.@new(tutorial_type, user) as datum_tutorial;
        if (!Dm.truthy(tutorial.should_perform(user)))
        {
            qdel(tutorial);
            return;
        }

        performing_ckeys[user.ckey] = TRUE;

        // tutorial.perform(arglist(arguments))
        object[] spread = new object[arguments?.Count ?? 0];
        for (int i = 0; i < spread.Length; i++)
            spread[i] = arguments[(float)(i + 1)];
        tutorial.perform(spread);
    }

    /// Checks if the user should be given this tutorial
    // tg: code/modules/tutorials/_tutorial.dm:191
    public virtual object should_run(mob user = null)
    {
        object ckey = user.ckey;

        if (ckey == null)
            return FALSE;

        if (Dm.@in(ckey, finished_ckeys))
            return FALSE;

        if (Dm.@in(ckey, performing_ckeys))
            return FALSE;

        if (admin_sql() == null) // !SSdbcore.IsConnected()
            return config.Get(typeof(datum_config_entry_flag_give_tutorials_without_db));

        object player_join_date = user.client?.player_join_date;
        if (player_join_date == null)
            return FALSE;

        // This works because ISO-8601 is cool
        object grandfather_date = Dm.initial(tutorial_type, (datum_tutorial t) => t.grandfather_date);
        if (grandfather_date != null && Dm.lt(player_join_date, grandfather_date))
            return FALSE;

        return TRUE;
    }

    /// Marks the tutorial as completed.
    /// Call `/datum/tutorial/proc/complete()` instead.
    // tg: code/modules/tutorials/_tutorial.dm:218  (set waitfor = FALSE: nothing in it sleeps)
    public virtual void complete(mob user = null)
    {
        if (user.ckey == null)
            throw Dm.CRASH("assertion failed: !isnull(user.ckey)", "code/modules/tutorials/_tutorial.dm", 221);

        finished_ckeys[user.ckey] = TRUE;
        Dm.remove(performing_ckeys, user.ckey);

        SSblackbox.record_feedback("tally", "tutorial_completed", 1, Dm.text("[]", tutorial_type));
        log_game(Dm.text("[] completed the [] tutorial.", key_name(user), tutorial_type));

        if (admin_sql() != null) // SSdbcore.IsConnected()
            log_completion_to_database(user.ckey); // INVOKE_ASYNC: the host's query does not sleep
    }

    // tg: code/modules/tutorials/_tutorial.dm:233
    [DmPrivate]
    public virtual void log_completion_to_database(object ckey = null)
    {
        // INSERT INTO tutorial_completions (ckey, tutorial_key) VALUES (:ckey, :tutorial_key) ON DUPLICATE KEY UPDATE tutorial_key = tutorial_key
        admin_sql()?.SaveTutorialCompletion(Dm.str(ckey), Dm.str(get_key())); // a failed query is warn_execute's log alone
    }

    /// Dismisses the tutorial, not marking it as completed in the database.
    /// Call `/datum/tutorial/proc/dismiss()` instead.
    // tg: code/modules/tutorials/_tutorial.dm:249
    public virtual void dismiss(mob user = null)
    {
        // this can be null in some disconnect/mob logout cases so we use some fallbacks
        object user_ckey = user.ckey;
        if (!Dm.truthy(user_ckey) && user.canon_client != null)
            user_ckey = user.canon_client.ckey;
        if (!Dm.truthy(user_ckey) && Dm.truthy(user.mind?.key))
            user_ckey = ckey(user.mind.key);
        Dm.remove(performing_ckeys, user_ckey);
    }

    /// Given a ckey, will mark them as being completed without affecting the database.
    /// Call `/datum/tutorial/proc/complete()` instead.
    // tg: code/modules/tutorials/_tutorial.dm:260
    public virtual void mark_as_completed(object ckey = null)
    {
        finished_ckeys[ckey] = TRUE;
        Dm.remove(performing_ckeys, ckey);
    }

    /// Gives the key that will be saved in the database.
    /// Must be 64 characters or less.
    // tg: code/modules/tutorials/_tutorial.dm:266
    [ShouldBePure]
    public virtual object get_key()
        => copytext(Dm.text("[]", tutorial_type), Dm.length(Dm.text("[]", typeof(datum_tutorial))) + 2);
}

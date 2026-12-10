// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/effects/poster_motivational.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the poster boy's homemade posters: hung on a wall they lift the mood of the crew, or of one department, who
// see them). The var blocks and the posters' data are generated.

// tg: code/game/objects/effects/poster_motivational.dm:3
public partial class obj_item_poster_quirk : obj_item_poster
{
    // tg: code/game/objects/effects/poster_motivational.dm:1  #define POSTER_MOOD_CAT "poster_mood"
    public const string POSTER_MOOD_CAT = "poster_mood";

    // tg: code/game/objects/effects/poster_motivational.dm:10
    [DmParams("mapload", "new_poster_structure")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        register_context();
        if (poster_structure != null)
        {
            var department_grab = poster_structure as obj_structure_sign_poster_quirk;
            department_grab.quirk_poster_department = quirk_poster_department;
        }
        return dot;
    }

    /// You can use any spraypaint can on a quirk poster to turn it into a contraband poster from the traitor objective
    // tg: code/game/objects/effects/poster_motivational.dm:20
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (!Dm.truthy(user.is_antag()) || !HAS_TRAIT(user, TRAIT_POSTERBOY) || !istype(tool, typeof(obj_item_toy_crayon)))
            return NONE;
        balloon_alert(user, I18n.T("converting poster..."));
        if (!Dm.truthy(await do_after(user, 5 * SECONDS, user)))
        {
            balloon_alert(user, I18n.T("interrupted!"));
            return ITEM_INTERACT_BLOCKING;
        }
        var quirkspawn = Dm.@new<obj_item_poster_traitor>(get_turf(this));
        await user.put_in_hands(quirkspawn);
        to_chat(user, span_notice(I18n.T("You have converted one of your posters!")));
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }

    /// Screentip for the above
    // tg: code/game/objects/effects/poster_motivational.dm:35
    public override object add_context(atom source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        if (!Dm.truthy(user.is_antag()) || !HAS_TRAIT(user, TRAIT_POSTERBOY) || !istype(held_item, typeof(obj_item_toy_crayon)))
            return NONE;
        context[SCREENTIP_CONTEXT_LMB] = I18n.T("Turn into Demoralizing Poster");
        return CONTEXTUAL_SCREENTIP_SET;
    }
}

// tg: code/game/objects/effects/poster_motivational.dm:42
public partial class obj_structure_sign_poster_quirk : obj_structure_sign_poster
{
    // tg assigns the item's department here, a string (ACCOUNT_CAR and the others), over the NONE it declares
    public object quirk_poster_department = NONE; // tg: code/game/objects/effects/poster_motivational.dm:47

    // tg: code/game/objects/effects/poster_motivational.dm:42
    public obj_structure_sign_poster_quirk()
    {
        name = "quirk poster";
        desc = "A large piece of homemade space-resistant printed paper.";
        poster_item_name = "homemade poster";
        poster_item_desc = "A poster made with love, some people will enjoy seeing it.";
        poster_item_icon_state = "rolled_legit";
    }

    // tg: code/game/objects/effects/poster_motivational.dm:50
    public override async DmTask on_placed_poster(mob user = null)
    {
        mood_buff = Dm.@new<datum_proximity_monitor_advanced_quirk_posters>(this, 7, TRUE, quirk_poster_department);
        await base.on_placed_poster(user);
    }

    // tg: code/game/objects/effects/poster_motivational.dm:54
    public override DmTask<object> wirecutter_act(mob_living user = null, obj_item tool = null)
    {
        QDEL_NULL(ref mood_buff);
        return base.wirecutter_act(user, tool);
    }

    // tg: code/game/objects/effects/poster_motivational.dm:58
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref mood_buff);
        return base.Destroy(force);
    }

    // tg: code/game/objects/effects/poster_motivational.dm:62
    public override void apply_holiday()
    {
        // tg reads the festive poster's vars through a var typed as the traitor poster; the values are the festive one's
        Type holiday_data = typeof(obj_structure_sign_poster_quirk_festive);
        name = Dm.initial(holiday_data, (obj_structure_sign_poster p) => p.name);
        desc = Dm.initial(holiday_data, (obj_structure_sign_poster p) => p.desc);
        icon_state = Dm.initial(holiday_data, (obj_structure_sign_poster p) => p.icon_state);
    }
}

/*
 * Applies a department-based mood if you can see the parent.
 *
 * - Applies a mood buff to people who are in visible range of the item.
 */
// tg: code/game/objects/effects/poster_motivational.dm:73
public partial class datum_proximity_monitor_advanced_quirk_posters : datum_proximity_monitor_advanced
{
    // tg: code/game/objects/effects/poster_motivational.dm:77
    [DmParams("_host", "range", "_ignore_if_not_on_turf", "department")]
    public override async DmTask New(params object[] __extra)
    {
        object department = Dm.arg(__extra, 3);
        await base.New(__extra);
        this.department = department;
        RegisterSignal(host, COMSIG_ATOM_EXAMINE, nameof(on_examine));
    }

    // tg: code/game/objects/effects/poster_motivational.dm:82
    public override void field_turf_crossed(atom_movable crossed = null, turf old_location = null, turf new_location = null)
    {
        if (!isliving(crossed) || !Dm.truthy(can_see(crossed, host, current_range)))
            return;
        on_seen((mob_living)crossed);
    }

    // tg: code/game/objects/effects/poster_motivational.dm:87
    [SignalHandler]
    public virtual void on_examine(datum source = null, mob examiner = null)
    {
        if (isliving(examiner))
            on_seen((mob_living)examiner);
    }

    // tg: code/game/objects/effects/poster_motivational.dm:92
    public virtual void on_seen(mob_living viewer = null)
    {
        if (viewer.mind == null || viewer.mob_mood == null || IS_UNCONSCIOUS_OR_CRIT(viewer) || Dm.truthy(viewer.is_blind()))
            return;
        if (!Dm.truthy(viewer.can_read(host, READING_CHECK_LIGHT, TRUE)))
            return;
        if (Dm.truthy(viewer.mob_mood.has_mood_of_category(obj_item_poster_quirk.POSTER_MOOD_CAT)))
            return;
        object viewer_department = viewer.mind.assigned_role.paycheck_department;
        if (!Dm.eq(department, NONE) && !Dm.eq(viewer_department, department))
            return;
        to_chat(viewer, span_notice(I18n.T("Wow, great poster!")));
        Waiting.NoSleep(viewer.add_mood_event(obj_item_poster_quirk.POSTER_MOOD_CAT, typeof(datum_mood_event_poster_mood)));
    }
}

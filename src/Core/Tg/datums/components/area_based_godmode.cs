// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/area_based_godmode.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the escape shuttle's bar staff are invulnerable while they stay aboard. The var block is generated.

/**
 * Area-based godmode.
 * Gain and Lose message can only be set once, at initial component creation; adding a source will not update them.
 */
// tg: code/datums/components/area_based_godmode.dm:11
public partial class datum_component_area_based_godmode : datum_component
{
    // tg: code/datums/components/area_based_godmode.dm:1
    public const string MAP_AREA_TYPE = "area_type";
    // tg: code/datums/components/area_based_godmode.dm:2
    public const string MAP_ALLOW_AREA_SUBTYPES = "allow_area_subtypes";

    // tg: code/datums/components/area_based_godmode.dm:3
    public static string DEFAULT_GAIN_MESSAGE => span_big(span_green(I18n.T("You are now invulnerable.")));
    // tg: code/datums/components/area_based_godmode.dm:4
    public static string DEFAULT_LOSE_MESSAGE => span_big(span_red(I18n.T("You are no longer invulnerable.")));

    // tg: code/datums/components/area_based_godmode.dm:28
    [DmParams("area_type", "allow_area_subtypes", "gain_message", "lose_message")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object gain_message = Dm.arg(__extra, 2) ?? DEFAULT_GAIN_MESSAGE;
        object lose_message = Dm.arg(__extra, 3) ?? DEFAULT_LOSE_MESSAGE;
        mob mob_target = parent as mob;
        if (!istype(mob_target, typeof(mob)))
            return COMPONENT_INCOMPATIBLE;

        sources_to_area_type = Dm.list();
        this.gain_message = gain_message;
        this.lose_message = lose_message;
        RegisterSignal(mob_target, COMSIG_ENTER_AREA, nameof(check_area));
        return null;
    }

    // tg: code/datums/components/area_based_godmode.dm:43
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, COMSIG_ENTER_AREA);
    }

    // tg: code/datums/components/area_based_godmode.dm:46
    [DmParams("source", "area_type", "allow_area_subtypes", "gain_message", "lose_message")]
    public override async DmTask<object> on_source_add(object source = null, params object[] __extra)
    {
        object area_type = Dm.arg(__extra, 0);
        object allow_area_subtypes = Dm.arg(__extra, 1) ?? FALSE;
        object dot = await base.on_source_add(source, __extra);
        if (Dm.eq(dot, COMPONENT_INCOMPATIBLE))
            return dot;

        DmList information_map = Dm.list(
            Dm.kv(MAP_AREA_TYPE, area_type),
            Dm.kv(MAP_ALLOW_AREA_SUBTYPES, allow_area_subtypes));
        sources_to_area_type[source] = information_map;

        mob mob_target = parent as mob; // no need to istype here, done at creation
        mob_target.become_area_sensitive(Dm.text("[]:[]", REF(this), source));
        if (!Dm.truthy(check_area_cached_state))
            check_area(mob_target);
        return dot;
    }

    // tg: code/datums/components/area_based_godmode.dm:68
    public override void on_source_remove(object source = null)
    {
        Dm.remove(sources_to_area_type, source);
        mob mob_target = parent as mob;
        mob_target.lose_area_sensitivity(Dm.text("[]:[]", REF(this), source));
        if (Dm.truthy(check_area_cached_state))
            check_area(mob_target);
        base.on_source_remove(source);
    }

    // tg: code/datums/components/area_based_godmode.dm:76
    public virtual bool check_in_valid_area(mob checking = null)
    {
        DmList allowed_areas = Dm.list();
        foreach (object source in Dm.each(sources_to_area_type))
        {
            DmList source_map = sources_to_area_type[source] as DmList;
            object top_level = source_map[MAP_AREA_TYPE];
            if (!Dm.truthy(allowed_areas[top_level]))
                allowed_areas[top_level] = source_map[MAP_ALLOW_AREA_SUBTYPES];
        }

        if (!Dm.truthy(Dm.length(allowed_areas)))
        {
            stack_trace("called check_in_valid_area with zero sources", "code/datums/components/area_based_godmode.dm", 85);
            return false;
        }

        area area = get_area(checking) as area;
        if (Dm.@in(area.type, allowed_areas))
            return true;

        foreach (object allowed_area in Dm.each(allowed_areas))
        {
            if (!Dm.truthy(allowed_areas[allowed_area]))
                continue;
            if (istype(area, allowed_area as System.Type))
                return true;
        }

        return false;
    }

    // tg: code/datums/components/area_based_godmode.dm:101
    [SignalHandler]
    public virtual void check_area(mob source = null, area new_area = null)
    {
        bool has_godmode = HAS_TRAIT(source, TRAIT_GODMODE);
        if (!check_in_valid_area(source))
        {
            if (has_godmode)
            {
                to_chat(source, lose_message);
                REMOVE_TRAIT(source, TRAIT_GODMODE, REF(this));
            }
            check_area_cached_state = FALSE;
            return;
        }

        check_area_cached_state = TRUE;
        if (has_godmode)
            return;

        to_chat(source, gain_message);
        ADD_TRAIT(source, TRAIT_GODMODE, REF(this));
    }
}

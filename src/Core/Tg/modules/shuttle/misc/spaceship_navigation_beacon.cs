// Translated from tgstation (snapshot 1d99bd7f): code/modules/shuttle/misc/spaceship_navigation_beacon.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the radio navigation gigabeacon (a shuttle navigation waypoint that a multitool renames and locks) and the folded
// item that deploys it. The beacon's var block is written here, not generated: OpenDream types its `radio` as a typepath because
// other types assign one to a var of that name, and here it holds the radio object.

public sealed partial class TgState
{
    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:24 (var/static/list/multitool_tips)
    internal DmList obj_machinery_spaceship_navigation_beacon__Initialize__multitool_tips;
}

// tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:1
public partial class obj_machinery_spaceship_navigation_beacon : obj_machinery
{
    /// Locked beacons cannot be jumped to by ships.
    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:10
    public float locked = FALSE;
    /// Time between automated messages.
    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:12
    public float automatic_message_cooldown = 5 * MINUTES;
    /// Next world tick to send an automatic message.
    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:14
    public object next_automatic_message_time;
    /// Our internal radio.
    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:16
    public obj_item_radio radio;

    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:1
    public obj_machinery_spaceship_navigation_beacon()
    {
        name = "radio navigation gigabeacon";
        desc = "A device that constantly transmits its position over several different commonly used maritime navigation frequencies. Used to create shuttle navigation waypoints in unexplored or undeveloped areas.";
        icon = Dm.resource("icons/obj/machines/navigation_beacon.dmi");
        icon_state = "beacon_active";
        base_icon_state = "beacon";
        density = 1;
    }

    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:18
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Dm.combine(ref SSshuttle.beacon_list, this);

        name = Dm.text("[] []-[]", Dm.initial(this, (obj_machinery_spaceship_navigation_beacon p) => p.name), z, rand(0, 999));

        DmList multitool_tips = TgState.Current.obj_machinery_spaceship_navigation_beacon__Initialize__multitool_tips ??= Dm.list(
            Dm.kv(TOOL_MULTITOOL, Dm.list(
                Dm.kv(SCREENTIP_CONTEXT_LMB, "Edit beacon name"),
                Dm.kv(SCREENTIP_CONTEXT_RMB, "Lock/Unlock beacon"))));
        Waiting.NoSleep(AddElement(typeof(datum_element_contextual_screentip_tools), multitool_tips));

        radio = Dm.@new<obj_item_radio>(this);
        radio.set_listening(FALSE);
        radio.set_frequency(FREQ_RADIO_NAV_BEACON);
        radio.freqlock = RADIO_FREQENCY_LOCKED;
        radio.recalculateChannels();

        START_PROCESSING(SSmachines, this);
        next_automatic_message_time = world.time + automatic_message_cooldown; // COOLDOWN_START
        return dot;
    }

    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:41
    public override async DmTask<object> emp_act(object severity = null, params object[] __extra)
    {
        object dot = await base.emp_act(severity, __extra);
        locked = TRUE;
        update_appearance(UPDATE_ICON_STATE);
        return dot;
    }

    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:46
    public override object Destroy(float? force = null)
    {
        Dm.remove(ref SSshuttle.beacon_list, this);
        return base.Destroy(force);
    }

    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:50
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("[][]", base_icon_state, Dm.truthy(locked) ? "_locked" : "_active");
        return await base.update_icon_state(__extra);
    }

    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:54
    public override async DmTask<object> multitool_act(mob_living user = null, obj_item tool = null)
    {
        await base.multitool_act(user, tool);

        object chosen_tag = await tgui_input_text(user, I18n.T("Enter the custom name for this beacon"), I18n.T("Beacon Reclassification"), max_length: MAX_NAME_LEN);
        if (!Dm.truthy(chosen_tag))
            return null;

        string new_name = Dm.text("[] []", Dm.initial(this, (obj_machinery_spaceship_navigation_beacon p) => p.name), chosen_tag);
        if (Dm.truthy(new_name) && Dm.truthy(await Adjacent(user)))
        {
            name = new_name;
            balloon_alert_to_viewers(I18n.T("beacon renamed"));
        }

        return TRUE;
    }

    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:68
    public override async DmTask<object> multitool_act_secondary(mob_living user = null, obj_item tool = null)
    {
        await base.multitool_act_secondary(user, tool);

        locked = Dm.truthy(locked) ? FALSE : TRUE;

        balloon_alert_to_viewers(!Dm.truthy(locked) ? I18n.T("unlocked") : I18n.T("locked"));
        Waiting.NoSleep(update_icon_state());

        return TRUE;
    }

    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:78
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        Dm.append(ref dot, span_notice(I18n.T("'[] kHz' is printed on the side.", FREQ_RADIO_NAV_BEACON / 10f)));
        if (Dm.truthy(locked))
            Dm.append(ref dot, span_warning(I18n.T("The blinking red light on the front indicates that this beacon is LOCKED.")));
        else
            Dm.append(ref dot, span_notice(I18n.T("The blinking green light on the front indicates that this beacon is operating normally.")));
        return dot;
    }

    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:86
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (Dm.num(next_automatic_message_time) <= world.time && radio != null) // COOLDOWN_FINISHED
        {
            string automatic_nav_message = Dm.text("[], Sector [], [], Grid Coordinates, [] East, [] North.", this, z, Dm.truthy(locked) ? "Beacon Locked" : "Beacon Operational", x, y);

            radio.talk_into(this, Dm.text("[]", automatic_nav_message));

            next_automatic_message_time = world.time + automatic_message_cooldown; // COOLDOWN_START
        }
        return null;
    }
}

// Item used to actually make nav beacons

// tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:96
public partial class obj_item_folded_navigation_gigabeacon : obj_item
{
    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:103
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_deployable), 3 * SECONDS, typeof(obj_machinery_spaceship_navigation_beacon)));
        return dot;
    }

    // tg: code/modules/shuttle/misc/spaceship_navigation_beacon.dm:107
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        Dm.append(ref dot, span_notice(I18n.T("The backside has instructions in various galactic languages detailing how this can be deployed <b>in hand</b> without any special tools.")));
        Dm.append(ref dot, span_notice(I18n.T("'[] kHz' is printed on the side.", FREQ_RADIO_NAV_BEACON / 10f)));
        return dot;
    }
}

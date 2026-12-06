// Translated from tgstation (snapshot 1d99bd7f): code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the experimental cloner's scanner, a tank that locks a subject in, irradiates them for ten seconds and records
// their DNA, quirks and traumas for the control console. The var block is generated.

/// Machine that you put someone in to scan them for the experimental cloner
// tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:2
public partial class obj_machinery_experimental_cloner_scanner : obj_machinery
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:29
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        soundloop = Dm.@new<datum_looping_sound_microwave>(this);
        return dot;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:33
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref soundloop);
        return base.Destroy(force);
    }

    /// Scan the occupant, eventually producing a [/datum/experimental_cloning_record]. Returns FALSE if unsuccessful.
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:38
    public virtual object start_scan()
    {
        if (Dm.truthy(Dm.bitand(machine_stat, BROKEN)) || Dm.truthy(Dm.bitand(machine_stat, NOPOWER)) || occupant == null)
        {
            playsound(this, Dm.resource("sound/machines/scanner/scanbuzz.ogg"), vol: 100);
            return FALSE;
        }

        SSradiation.irradiate(occupant);
        scanning = TRUE;
        locked = TRUE;
        update_use_power(ACTIVE_POWER_USE);
        playsound(this, Dm.resource("sound/machines/closet/closet_unlock.ogg"), vol: 100);
        soundloop.start();
        scan_timer = _addtimer(Dm.@new<datum_callback>(this, nameof(complete_scan)), scan_time, Dm.bitor(TIMER_STOPPABLE, TIMER_DELETE_ME), file: "code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm", line: 47);
        return null;
    }

    /// Successfully produce a scan record
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:50
    public virtual async DmTask complete_scan()
    {
        if (occupant == null)
        {
            fail_scan();
            return;
        }
        datum_experimental_cloning_record new_record = Dm.@new<datum_experimental_cloning_record>();
        await new_record.create_profile(occupant as mob_living_carbon_human);
        SEND_SIGNAL(COMSIG_CLONER_SCAN_SUCCESSFUL, Dm.list(this, new_record));

        on_scan_stopped();
    }

    /// There's nobody in the tank, so nothing to scan
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:60
    public virtual void fail_scan()
    {
        playsound(this, Dm.resource("sound/machines/scanner/scanbuzz.ogg"), vol: 100);
        on_scan_stopped();
    }

    /// Generic stuff to do when we're done scanning
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:65
    public virtual void on_scan_stopped()
    {
        update_use_power(NO_POWER_USE);
        scanning = FALSE;
        if (Dm.truthy(locked))
            playsound(this, Dm.resource("sound/machines/closet/closet_unlock.ogg"), vol: 100);
        locked = FALSE;
        soundloop.stop();
        deltimer(scan_timer);
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:74
    public override object power_change()
    {
        object dot = base.power_change();
        if (Dm.truthy(Dm.bitand(machine_stat, NOPOWER)) && Dm.truthy(scanning))
            fail_scan();
        return dot;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:79
    public override async DmTask<object> open_machine(float? drop = null, float? density_to_set = null)
    {
        object dot = await base.open_machine(drop, density_to_set);
        if (Dm.truthy(scanning))
            fail_scan();
        return dot;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:84
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        //no power or maintenance
        if (Dm.truthy(Dm.bitand(machine_stat, Dm.bitor(NOPOWER, BROKEN))))
        {
            icon_state = Dm.text("[][]_unpowered", base_icon_state, Dm.truthy(state_open) ? "_open" : null);
            return await base.update_icon_state(__extra);
        }

        //running and someone in there
        if (occupant != null)
        {
            icon_state = Dm.text("[]_occupied", base_icon_state);
            return await base.update_icon_state(__extra);
        }

        //running
        icon_state = Dm.text("[][]", base_icon_state, Dm.truthy(state_open) ? "_open" : null);
        return await base.update_icon_state(__extra);
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:98
    public override async DmTask<object> container_resist_act(mob_living user = null, params object[] __extra)
    {
        if (!Dm.truthy(locked))
        {
            await open_machine();
            return null;
        }

        user.change_next_special_move(CLICK_CD_BREAKOUT);
        user.visible_message(span_notice(I18n.T("You see [] kicking against the door of []!", user, this)),
            span_notice(I18n.T("You lean on the back of [] and start pushing the door open...", this)),
            span_hear(I18n.T("You hear a metallic creaking from [].", this)));

        balloon_alert(user, I18n.T("breaking out..."));
        if (!Dm.truthy(await do_after(user, breakout_time, target: this)))
            return null;
        if (user == null || IS_UNCONSCIOUS_OR_CRIT(user) || user.loc != this || Dm.truthy(state_open) || !Dm.truthy(locked))
            return null;

        locked = FALSE;
        user.visible_message(span_warning(I18n.T("[] successfully broke out of []!", user, this)),
            span_notice(I18n.T("You successfully break out of []!", this)));
        await open_machine();
        return null;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:116
    public override async DmTask<object> relaymove(mob_living user = null, object direction = null)
    {
        if (IS_UNCONSCIOUS_OR_CRIT(user) || Dm.truthy(locked))
        {
            if (message_cooldown <= world.time) // COOLDOWN_FINISHED(src, message_cooldown)
            {
                message_cooldown = world.time + breakout_time; // COOLDOWN_START(src, message_cooldown, breakout_time)
                balloon_alert(user, I18n.T("door locked!"));
                await container_resist_act(user);
            }
            return null;
        }
        await open_machine();
        return null;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:126
    public override async DmTask<object> interact(mob user = null, params object[] __extra)
    {
        await toggle_open(user);
        return null;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:129
    public override async DmTask<object> mouse_drop_receive(atom dropped = null, mob user = null, object @params = null)
    {
        if (!iscarbon(dropped))
            return null;
        await close_machine(dropped as atom_movable);
        return null;
    }

    /// Try opening the machine if it's not locked
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:135
    public virtual async DmTask toggle_open(mob user = null)
    {
        if (Dm.truthy(state_open))
        {
            await close_machine();
            return;
        }

        if (Dm.truthy(locked))
        {
            balloon_alert(user, I18n.T("it's locked!"));
            return;
        }

        await open_machine();
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:146
    public override async DmTask<object> welder_act(mob_living user = null, obj_item tool = null)
    {
        if (Dm.truthy(user.combat_mode))
            return NONE;

        if (!Dm.truthy(tool.tool_start_check(user, amount: 5)))
            return ITEM_INTERACT_BLOCKING;
        to_chat(user, span_notice(I18n.T("You start slicing \\the [] apart.", this)));
        if (!Dm.truthy(await tool.use_tool(this, user, 6 * SECONDS, amount: 5, volume: 50)))
            return ITEM_INTERACT_BLOCKING;
        await deconstruct(disassembled: TRUE);
        to_chat(user, span_notice(I18n.T("You slice \\the [] apart.", this)));
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_scanner.dm:158
    public override async DmTask<object> multitool_act(mob_living user = null, obj_item tool = null)
    {
        await DmTask.CompletedTask;
        (tool as obj_item_multitool).set_buffer(this);
        balloon_alert(user, I18n.T("frequency stored"));
        return ITEM_INTERACT_SUCCESS;
    }
}

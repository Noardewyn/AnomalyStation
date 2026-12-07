// Translated from tgstation (snapshot 1d99bd7f): code/game/machinery/experimental_cloner/experimental_cloner_computer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the experimental cloner's control console. It links to a scanner and a pod (by itself on the map, by multitool
// otherwise), keeps the scanned record and starts the scan and the cloning from its ExperimentalCloner window. The var block is
// generated.

/// Computer which starts the experimental cloning process
// tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:2
public partial class obj_machinery_computer_experimental_cloner : obj_machinery_computer
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:19
    [DmParams("mapload", "circuit")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        find_connections = Dm.truthy(mapload) ? TRUE : FALSE;
        return dot;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:23
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref stored_record);
        return base.Destroy(force);
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:27
    public override async DmTask post_machine_initialize()
    {
        await base.post_machine_initialize();
        if (Dm.truthy(find_connections))
            connect_nearby_machines();
    }

    /// Find nearby associated machinery and link up
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:33
    public virtual void connect_nearby_machines()
    {
        DmList stuff_in_range = range(5, this);

        obj_machinery_experimental_cloner_scanner scanner = Dm.locate<obj_machinery_experimental_cloner_scanner>(stuff_in_range);
        if (scanner != null)
            link_scanner(scanner);
        obj_machinery_experimental_cloner pod = Dm.locate<obj_machinery_experimental_cloner>(stuff_in_range);
        if (pod != null)
            link_pod(pod);
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:42
    public override async DmTask<object> multitool_act(mob_living user = null, obj_item tool = null)
    {
        await DmTask.CompletedTask;
        obj_item_multitool multi_tool = tool as obj_item_multitool;
        if (Dm.truthy(Dm.bitand(machine_stat, BROKEN)) || multi_tool.buffer == null)
            return NONE;

        if (istype(multi_tool.buffer, typeof(obj_machinery_experimental_cloner_scanner)))
        {
            unlink_scanner();
            link_scanner(multi_tool.buffer as obj_machinery_experimental_cloner_scanner);
            balloon_alert(user, I18n.T("scanner linked"));
            to_chat(user, span_notice(I18n.T("You link \\the [] with \\the [].", multi_tool.buffer, this)));
            return ITEM_INTERACT_SUCCESS;
        }
        if (istype(multi_tool.buffer, typeof(obj_machinery_experimental_cloner)))
        {
            unlink_pod();
            link_pod(multi_tool.buffer as obj_machinery_experimental_cloner);
            balloon_alert(user, I18n.T("pod linked"));
            to_chat(user, span_notice(I18n.T("You link \\the [] with \\the [].", multi_tool.buffer, this)));
            return ITEM_INTERACT_SUCCESS;
        }
        return NONE;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:61
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        object dot = await base.ui_interact(user, ui, __extra);
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "ExperimentalCloner");
            await ui.open();
        }
        return dot;
    }

    /// Link up with a scanner to scan people
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:68
    public virtual void link_scanner(obj_machinery_experimental_cloner_scanner scanner = null)
    {
        RegisterSignal(scanner, COMSIG_QDELETING, nameof(unlink_scanner));
        RegisterSignal(scanner, COMSIG_CLONER_SCAN_SUCCESSFUL, nameof(on_scan_complete));
        input = scanner;
    }

    /// Store the record made by scanning someone
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:75
    [SignalHandler]
    public virtual void on_scan_complete(obj_machinery_experimental_cloner_scanner scanner = null, datum_experimental_cloning_record record = null)
    {
        stored_record = record;
    }

    /// Release held references on deletion
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:80
    [SignalHandler]
    public virtual void unlink_scanner()
    {
        if (input == null)
            return;
        UnregisterSignal(input, Dm.list(COMSIG_CLONER_SCAN_SUCCESSFUL, COMSIG_QDELETING));
        input = null;
    }

    /// Link up with a pod to print people
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:88
    public virtual void link_pod(obj_machinery_experimental_cloner pod = null)
    {
        RegisterSignal(pod, COMSIG_QDELETING, nameof(unlink_pod));
        output = pod;
    }

    /// Release held references on deletion
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:93
    [SignalHandler]
    public virtual void unlink_pod()
    {
        if (output == null)
            return;
        UnregisterSignal(output, COMSIG_QDELETING);
        output = null;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:100
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();

        mob_living_carbon_human scanner_occupant = input?.occupant as mob_living_carbon_human;
        float cloning_time_left = output == null || Dm.truthy(output.awaiting_ghost) ? 0 : Dm.num(timeleft(output.running_timer));

        data["record_name"] = stored_record?.name;
        data["record_species"] = (stored_record?.dna.species as datum_species)?.name;
        data["linked_scanner"] = input != null ? TRUE : FALSE;
        data["scanner_occupant"] = scanner_occupant?.name;
        data["scanner_species"] = (scanner_occupant?.dna?.species as datum_species)?.name;
        data["is_scanning"] = Dm.truthy(input?.scanning) ? TRUE : FALSE;
        data["linked_pod"] = output != null ? TRUE : FALSE;
        data["is_cloning"] = Dm.truthy(output?.running) ? TRUE : FALSE;
        data["cloning_name"] = output?.loaded_record?.name;
        data["cloning_species"] = (output?.loaded_record?.dna?.species as datum_species)?.name;
        data["cloning_progress"] = output != null && Dm.num(output.cloning_time) > 0 ? ((Dm.num(output.cloning_time) - cloning_time_left) / Dm.num(output.cloning_time)) * 100 : 0;

        return data;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_computer.dm:122
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;

        switch (action)
        {
            case "clear_record":
                if (stored_record == null)
                    return TRUE;
                stored_record = null;
                playsound(this, Dm.resource("sound/machines/ping.ogg"), vol: 100);
                return TRUE;
            case "start_scan":
                {
                    if (input == null)
                    {
                        balloon_alert(ui.user, I18n.T("no linked scanner!"));
                        playsound(this, Dm.resource("sound/machines/buzz/buzz-two.ogg"), 50, TRUE);
                        return TRUE;
                    }
                    if (input.occupant == null)
                    {
                        balloon_alert(ui.user, I18n.T("scanner empty!"));
                        playsound(this, Dm.resource("sound/machines/buzz/buzz-two.ogg"), 50, TRUE);
                        return TRUE;
                    }
                    if (!iscarbon(input.occupant))
                    {
                        balloon_alert(ui.user, I18n.T("invalid subject!"));
                        playsound(this, Dm.resource("sound/machines/buzz/buzz-two.ogg"), 50, TRUE);
                        return TRUE;
                    }
                    mob_living_carbon carbon_occupant = input.occupant as mob_living_carbon;
                    if (!Dm.truthy(carbon_occupant.has_dna()))
                    {
                        balloon_alert(ui.user, I18n.T("invalid subject!"));
                        playsound(this, Dm.resource("sound/machines/buzz/buzz-two.ogg"), 50, TRUE);
                        return TRUE;
                    }
                    if (Dm.truthy(input.scanning))
                    {
                        balloon_alert(ui.user, I18n.T("scanner busy!"));
                        playsound(this, Dm.resource("sound/machines/buzz/buzz-two.ogg"), 50, TRUE);
                        return TRUE;
                    }

                    log_combat(ui.user, input.occupant, "irradiated via experimental clone scan");
                    input.start_scan();
                    return TRUE;
                }
            case "start_clone":
                {
                    if (output == null)
                    {
                        balloon_alert(ui.user, I18n.T("no linked pod!"));
                        playsound(this, Dm.resource("sound/machines/buzz/buzz-two.ogg"), 50, TRUE);
                        return TRUE;
                    }
                    if (Dm.truthy(output.running))
                    {
                        balloon_alert(ui.user, I18n.T("pod busy!"));
                        playsound(this, Dm.resource("sound/machines/buzz/buzz-two.ogg"), 50, TRUE);
                        return TRUE;
                    }
                    if (stored_record == null)
                    {
                        balloon_alert(ui.user, I18n.T("no stored DNA!"));
                        playsound(this, Dm.resource("sound/machines/buzz/buzz-two.ogg"), 50, TRUE);
                        return TRUE;
                    }

                    ui.user.log_message(Dm.text("began growing an experimental clone of []", stored_record.name), LOG_GAME, log_globally: TRUE);
                    output.start_cloning(stored_record);
                    return TRUE;
                }
        }
        return dot;
    }
}

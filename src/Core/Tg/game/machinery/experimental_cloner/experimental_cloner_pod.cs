// Translated from tgstation (snapshot 1d99bd7f): code/game/machinery/experimental_cloner/experimental_cloner_pod.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the experimental cloning pod, which grows a copy of a stored record for a minute, may botch it (the fuckup types
// in experimental_cloner_fuckup.cs), and then polls ghosts to take over the clone. The var block is generated.

public partial class datum_controller_global_vars
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:2  GLOBAL_VAR_INIT(experimental_cloner_fuckup_chance, 50)
    /// How likely are we to do something weird to the clone? Persists between construct/deconstruct
    public float experimental_cloner_fuckup_chance;

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:2  (GLOBAL_MANAGED(experimental_cloner_fuckup_chance, 50), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalexperimental_cloner_fuckup_chance()
    {
        experimental_cloner_fuckup_chance = 50;
        Dm.append(ref gvars_datum_init_order, "experimental_cloner_fuckup_chance");
    }
}

public sealed partial class TgState
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:162  var/static/list/permitted_heights (a proc-level static, rules 10.6)
    internal DmList obj_machinery_experimental_cloner__create_result_mob__permitted_heights;
}

/// Machine which experimentally clones people you scanned with the experimental cloner scanner
// tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:5
public partial class obj_machinery_experimental_cloner : obj_machinery
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:29
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        sound_loop = Dm.@new<datum_looping_sound_oven>(this, FALSE);
        return dot;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:33
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref loaded_record);
        QDEL_NULL(ref sound_loop);
        return base.Destroy(force);
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:38
    public override object power_change()
    {
        object dot = base.power_change();
        if (Dm.truthy(Dm.bitand(machine_stat, NOPOWER)) && Dm.truthy(running))
            fail_growing();
        return dot;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:43
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        if (Dm.truthy(running))
            Dm.append(ref dot, span_notice(I18n.T("You can see a shape forming in the murky liquid.")));
        return dot;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:48
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        object dot = await base.update_icon_state(__extra);
        icon_state = Dm.text("[]_[]", base_icon_state, running);
        return dot;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:52
    public override async DmTask<object> on_deconstruction(object disassembled = null)
    {
        await DmTask.CompletedTask;
        if (Dm.truthy(running))
            Dm.@new<obj_effect_gibspawner_human>(drop_location());
        return null;
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:56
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

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:68
    public override async DmTask<object> multitool_act(mob_living user = null, obj_item tool = null)
    {
        await DmTask.CompletedTask;
        (tool as obj_item_multitool).set_buffer(this);
        balloon_alert(user, I18n.T("frequency stored"));
        return ITEM_INTERACT_SUCCESS;
    }

    /// Start growing a guy
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:74
    public virtual void start_cloning(datum_experimental_cloning_record to_create = null)
    {
        if (to_create == null || Dm.truthy(running))
            return;
        running = TRUE;
        loaded_record = to_create; // We'll need this later
        update_use_power(ACTIVE_POWER_USE);
        update_appearance(UPDATE_ICON_STATE);
        sound_loop.start();
        running_timer = _addtimer(Dm.@new<datum_callback>(this, nameof(finish_cloning)), cloning_time, Dm.bitor(TIMER_STOPPABLE, TIMER_DELETE_ME), file: "code/game/machinery/experimental_cloner/experimental_cloner_pod.dm", line: 82);
    }

    /// This one didn't make it
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:85
    public virtual void fail_growing()
    {
        Dm.@new<obj_effect_gibspawner_human>(drop_location());
        playsound(this, Dm.resource("sound/machines/toilet_flush.ogg"), vol: 40, vary: TRUE);
        deltimer(running_timer);
        on_finished();
    }

    /// Stuff to do when we stop processing
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:92
    public virtual void on_finished()
    {
        loaded_record = null;
        running = FALSE;
        update_use_power(NO_POWER_USE);
        update_appearance(UPDATE_ICON_STATE);
        sound_loop.stop();
    }

    /// Produce a man and poll for ghosts
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:100
    public virtual async DmTask finish_cloning()
    {
        datum_experimental_cloner_fuckup mistake = get_cloning_mistake();

        mob_living result = await create_result_mob() as mob_living;
        await result.mind_initialize();
        if (mistake != null)
            await mistake.apply_to_mob(result as mob_living_carbon_human);
        playsound(this, Dm.resource("sound/machines/microwave/microwave-end.ogg"), vol: 100);

        RegisterSignals(result, Dm.list(COMSIG_MOVABLE_MOVED, COMSIG_QDELETING, COMSIG_LIVING_DEATH), nameof(on_clone_failed));

        awaiting_ghost = TRUE;
        mob chosen_one = await SSpolling.poll_ghosts_for_target(
            check_jobban: ROLE_RECOVERED_CREW,
            poll_time: 10 * SECONDS,
            checked_target: result,
            ignore_category: POLL_IGNORE_EXPERIMENTAL_CLONER,
            alert_pic: result,
            role_name_text: I18n.T("Clone of []", loaded_record.name),
            announce_chosen: TRUE) as mob;

        awaiting_ghost = FALSE;
        if (QDELETED(result))
            return; // We'll assume the signal will handle ending the cloning process
        if (chosen_one == null)
        {
            on_clone_failed(result);
            return;
        }

        GLOB.experimental_cloner_fuckup_chance += rand(1, 5); // Each success gets more unstable

        chosen_one.log_message(Dm.text("took control of experimental clone of [].", result), LOG_GAME);
        result.PossessByPlayer(chosen_one.ckey);
        to_chat(result, span_boldnotice(I18n.T("You are []! You aren't quite sure where you are or how you got here, though.", loaded_record.name)));
        object policy = get_policy(ROLE_EXPERIMENTAL_CLONER);
        if (Dm.truthy(policy))
            to_chat(result, span_notice(Dm.str(policy)));

        UnregisterSignal(result, Dm.list(COMSIG_MOVABLE_MOVED, COMSIG_QDELETING, COMSIG_LIVING_DEATH));
        await result.forceMove(drop_location() as atom);
        if (prob(evil_chance))
        {
            message_admins(Dm.text("[] has become an evil clone tasked to kill everyone else called '[]'.", ADMIN_LOOKUPFLW(result), result.real_name));
            if (result.mind != null)
                await result.mind.add_antag_datum(typeof(datum_antagonist_evil_clone));
        }

        if (mistake != null)
            await mistake.post_emerged(result);
        on_finished();
    }

    /// Return either nothing or something weird to happen to our clone
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:140
    public virtual datum_experimental_cloner_fuckup get_cloning_mistake()
    {
        if (!prob(GLOB.experimental_cloner_fuckup_chance))
            return null;

        DmList all_types = subtypesof(typeof(datum_experimental_cloner_fuckup)) as DmList;
        DmList weighted_types = Dm.list();
        foreach (object type in Dm.each(all_types))
        {
            datum_experimental_cloner_fuckup new_type = Dm.@new((Type)type) as datum_experimental_cloner_fuckup;
            if (!Dm.truthy(new_type.is_valid(((datum)loaded_record.dna.species).type)))
            {
                qdel(new_type); // tg qdels the type path here, which only logs a runtime and leaves the instance to the collector
                continue;
            }
            weighted_types[new_type] = new_type.weight;
        }

        return pick_weight(weighted_types) as datum_experimental_cloner_fuckup;
    }

    /// Return a mob for our tube to produce
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:159
    public virtual async DmTask<object> create_result_mob()
    {
        mob_living_carbon_human new_clone = Dm.@new<mob_living_carbon_human>(this);
        await loaded_record.apply_profile(new_clone);

        if (prob(75))
        {
            DmList permitted_heights = TgState.Current.obj_machinery_experimental_cloner__create_result_mob__permitted_heights ??= Dm.list(HUMAN_HEIGHT_SHORTEST, HUMAN_HEIGHT_SHORT, HUMAN_HEIGHT_MEDIUM, HUMAN_HEIGHT_TALL, HUMAN_HEIGHT_TALLER, HUMAN_HEIGHT_TALLEST);
            await new_clone.dna.remove_mutation(typeof(datum_mutation_dwarfism), GLOB.standard_mutation_sources);
            await new_clone.set_mob_height(Dm.num(pick(Dm.sub(permitted_heights, loaded_record.height)))); // To differentiate the clones
        }

        return new_clone;
    }

    /// Somehow our clone exited the cloner or was deleted before we were ready or we just didn't find any ghosts
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_pod.dm:171
    [SignalHandler]
    public virtual void on_clone_failed(mob_living clone = null)
    {
        UnregisterSignal(clone, Dm.list(COMSIG_MOVABLE_MOVED, COMSIG_QDELETING, COMSIG_LIVING_DEATH));
        if (!QDELETED(clone))
            qdel(clone); // Fuck you then
        fail_growing();
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the meat derelict's puzzle (a meteor heart whose death, through a holder that outlives it, lifts the lockdown;
// the lockdown panel; the blockade of meat that the lift opens) and its overcharged SMES that shocks the tiles around it. The
// keycards, papers, terminal and door are data (their var blocks are generated; the terminal's procs are in
// game/machinery/computer/terminal.cs).

// tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:49
public partial class mob_living_basic_meteor_heart_opens_puzzle_door : mob_living_basic_meteor_heart
{
    ///the puzzle id we send on death
    public object id; // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:51 (hand-declared: text, a puzzle id is map text the converter's map sources do not read)

    ///queue size, must match
    public float queue_size = 2; // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:53

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:55
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Dm.@new<obj_effect_puzzle_death_signal_holder>(loc, this, id, queue_size);
        return dot;
    }
}

// ok apparently registering signals on qdeling stuff is not very functional
// tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:59
public partial class obj_effect_puzzle_death_signal_holder : obj_effect
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:64
    [DmParams("mapload", "listened", "id", "queue_size")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        mob listened = Dm.arg<mob>(__extra, 0);
        object id = Dm.arg(__extra, 1);
        object queue_size = Dm.arg(__extra, 2) ?? 2f;
        object dot = base.Initialize(mapload, Dm.forward(__extra, listened, id, queue_size));
        if (id == null)
            return INITIALIZE_HINT_QDEL;
        RegisterSignal(listened, COMSIG_LIVING_DEATH, nameof(on_death));
        SSqueuelinks.add_to_queue(this, id, Dm.num(queue_size));
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:71
    [SignalHandler]
    public virtual void on_death(datum source = null)
    {
        _addtimer(Dm.@new<datum_callback>(this, nameof(send_sig)), delay, file: "code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm", line: 73);
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:75
    public virtual void send_sig()
    {
        SEND_SIGNAL(COMSIG_PUZZLE_COMPLETED, Dm.list(this));
        qdel(this);
    }
}

// tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:79
public partial class obj_machinery_puzzle_button_meatderelict : obj_machinery_puzzle_button
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:84
    public override void on_puzzle_complete()
    {
        base.on_puzzle_complete();
        playsound(this, Dm.resource("sound/effects/alert.ogg"), 100, TRUE);
        visible_message(span_warning(I18n.T("[] lets out an alarm as the lockdown is lifted!", this)));
    }
}

// tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:89
public partial class obj_structure_puzzle_blockade_meat : obj_structure_puzzle_blockade
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:96
    [SignalHandler]
    public override void try_signal(datum source = null)
    {
        Shake(duration: 0.5f * SECONDS);
        _addtimer(Dm.@new<datum_callback>(this, nameof(open_up)), 0.5f * SECONDS, file: "code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm", line: 98);
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:100
    public virtual void open_up()
    {
        Dm.@new<obj_effect_gibspawner_generic>(drop_location());
        qdel(this);
    }
}

// tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:104
public partial class obj_lightning_thrower : obj
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:122
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        START_PROCESSING(SSprocessing, this);
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:126
    public override object Destroy(float? force = null)
    {
        object dot = base.Destroy(force);
        clear_signals();
        signal_turfs = null;
        STOP_PROCESSING(SSprocessing, this);
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:132
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        DmList dirs = Dm.truthy(throw_diagonals) ? GLOB.diagonals : GLOB.cardinals;
        throw_diagonals = Dm.truthy(throw_diagonals) ? FALSE : TRUE;
        playsound(this, Dm.resource("sound/effects/magic/lightningbolt.ogg"), 25, TRUE, SHORT_RANGE_SOUND_EXTRARANGE, ignore_walls: FALSE);
        if (Dm.num(length(signal_turfs)) != 0)
            clear_signals();
        foreach (object direction in Dm.each(dirs))
        {
            turf victim_turf = get_step(this, Dm.num(direction));
            if (isclosedturf(victim_turf))
                continue;
            Beam(victim_turf, icon_state: Dm.text("lightning[]", rand(1, 12)), time: shock_duration);
            RegisterSignal(victim_turf, COMSIG_ATOM_ENTERED, nameof(shock_victim)); //we cant move anyway
            Dm.append(ref signal_turfs, victim_turf);
            foreach (mob_living victim in Dm.each<mob_living>(victim_turf))
                shock_victim(null, victim);
        }
        _addtimer(Dm.@new<datum_callback>(this, nameof(clear_signals)), shock_duration, file: "code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm", line: 147);
        return null;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:149
    public virtual void clear_signals()
    {
        foreach (object turf in Dm.each(signal_turfs))
        {
            UnregisterSignal(turf as datum, COMSIG_ATOM_ENTERED);
            Dm.remove(ref signal_turfs, turf);
        }
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meatderelict.dm:154
    [SignalHandler]
    public virtual void shock_victim(datum source = null, mob_living victim = null)
    {
        if (victim == null)
            return;
        Waiting.NoSleep(victim.electrocute_act(shock_damage, this, flags: shock_flags));
    }
}

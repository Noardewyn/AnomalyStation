// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the lore papers, ID cards, ketchup bottle, turrets and their ammunition are data (their var blocks are generated);
// the office aquarium with its two donkfish, the traps that die with the ruin's AI (the AI shield, the Cybersun SMES, the sonic
// tripwire, the overloader trap) and the door button that destroys itself.

//aquarium with two donkfish in it
// tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:85
public partial class obj_structure_aquarium_donkfish : obj_structure_aquarium
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:90
    [DmParams("mapload")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Dm.@new<obj_item_aquarium_prop_rocks>(this);
        Dm.@new<obj_item_aquarium_prop_seaweed>(this);
        Dm.@new<obj_item_fish_donkfish>(this);
        Dm.@new<obj_item_fish_donkfish>(this);
        return dot;
    }
}

//cyborg holobarriers that die when the boss dies, how exciting
// tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:119
public partial class obj_structure_holosign_barrier_cyborg_cybersun_ai_shield : obj_structure_holosign_barrier_cyborg
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:117  #define SELFDESTRUCT_QUEUE (file-local, #undef at the file's end); every user of the queue reads this one
    internal const string SELFDESTRUCT_QUEUE = "hauntedtradingpost_sd"; //make sure it matches the AI cores ID

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:122
    [DmParams("mapload")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (Dm.truthy(mapload)) //shouldnt queue when we arent even part of a ruin, probably admin shitspawned
            SSqueuelinks.add_to_queue(this, SELFDESTRUCT_QUEUE);
        return dot;
    }
}

//smes that produces power, until the boss dies then it self destructs and you gotta make your own power
// tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:128
public partial class obj_machinery_power_smes_magical_cybersun : obj_machinery_power_smes_magical
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:135
    [DmParams("mapload")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (Dm.truthy(donk_ai_slave))
            SSqueuelinks.add_to_queue(this, obj_structure_holosign_barrier_cyborg_cybersun_ai_shield.SELFDESTRUCT_QUEUE);
        return dot;
    }
}

//this is a trigger for traps involving doors and shutters
//doors get closed and bolted, shutters get cycled open/closed
// tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:141
public partial class obj_machinery_button_door_invisible_tripwire : obj_machinery_button_door
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:160
    [DmParams("mapload")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (Dm.truthy(donk_ai_slave))
            SSqueuelinks.add_to_queue(this, obj_structure_holosign_barrier_cyborg_cybersun_ai_shield.SELFDESTRUCT_QUEUE);
        if (Dm.truthy(suicide_pact) && suicide_pact_id != null)
        {
            SSqueuelinks.add_to_queue(this, suicide_pact_id);
            dot = INITIALIZE_HINT_LATELOAD;
        }
        Waiting.NoSleep(AddElement(typeof(datum_element_connect_loc), Initialize__loc_connections));
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:168  var/static/list/loc_connections (a proc-level static, rules 10.6)
    private static ref DmList Initialize__loc_connections => ref TgState.Current.obj_machinery_button_door_invisible_tripwire__Initialize__loc_connections;

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:173
    public override async DmTask<object> find_and_mount_on_atom(float? mark_for_late_init = null, float? late_init = null)
    {
        return null; //these exist independently on an turf
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:176
    public override async DmTask post_machine_initialize()
    {
        await base.post_machine_initialize();
        if (!Dm.truthy(suicide_pact) || SSqueuelinks.queues[suicide_pact_id] == null)
            return; // we got beat to it
        SSqueuelinks.pop_link(suicide_pact_id);
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:182
    public override void MatchedLinks(object id = null, DmList partners = null)
    {
        if (!Dm.eq(id, suicide_pact_id))
            return;
        foreach (object partner in Dm.each(partners))
            RegisterSignal(partner as datum, COMSIG_PUZZLE_COMPLETED, nameof(selfdelete));
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:188
    [SignalHandler]
    public virtual void on_entered(datum source = null, atom_movable victim = null)
    {
        if (!isliving(victim))
            return;
        var target = (mob_living)victim;
        if (target.stat != DEAD && Dm.eq(target.mob_size, MOB_SIZE_HUMAN) && !Dm.eq(target.mob_biotypes, MOB_ROBOTIC))
        {
            tripwire_triggered(target);
            if (Dm.truthy(multiuse) && uses_remaining < 1)
                uses_remaining--;
            if (Dm.truthy(resets_self))
                _addtimer(Dm.@new<datum_callback>(this, nameof(tripwire_triggered), victim), reset_timer, file: "code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm", line: 199);
        }
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:201
    public virtual void tripwire_triggered(atom victim = null)
    {
        Waiting.Detach(interact(victim as mob)); // INVOKE_ASYNC(src, TYPE_PROC_REF(/atom, interact), victim)
        if (Dm.truthy(multiuse) && uses_remaining != 1)
            return;
        if (Dm.truthy(suicide_pact) && Dm.truthy(suicide_pact_id))
            SEND_SIGNAL(COMSIG_PUZZLE_COMPLETED, Dm.list(this));
        qdel(this);
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:168  var/static/list/loc_connections = list(COMSIG_ATOM_ENTERED = PROC_REF(on_entered))
    internal DmList obj_machinery_button_door_invisible_tripwire__Initialize__loc_connections = Dm.list(
        Dm.kv(COMSIG_ATOM_ENTERED, nameof(obj_machinery_button_door_invisible_tripwire.on_entered)));
}

//door button that destroys itself when it is pressed
// tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:210
public partial class obj_machinery_button_door_selfdestructs : obj_machinery_button_door
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:214
    public override async DmTask<object> attempt_press(mob user = null)
    {
        object dot = await base.attempt_press(user);
        do_sparks(rand(1, 3), source: this);
        playsound(this, SFX_SPARKS, 100, TRUE, SHORT_RANGE_SOUND_EXTRARANGE);
        qdel(this);
        return dot;
    }
}

//trap that gloms onto the first machine it finds on its tile, and lives inside it
//then it zaps everyone who gets close. disarm by dissassembling the machine, or running out its charges
// tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:222
public partial class obj_effect_overloader_trap : obj_effect
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:265
    [DmParams("mapload")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        proximity_monitor = Dm.@new<datum_proximity_monitor>(this, 0);
        if (proximity_monitor != null)
            Waiting.NoSleep(proximity_monitor.set_range(trigger_range));
        my_turf = get_turf(this);
        host_machine = Dm.locate<obj_machinery>(loc);
        if (Dm.truthy(donk_ai_slave))
            SSqueuelinks.add_to_queue(this, obj_structure_holosign_barrier_cyborg_cybersun_ai_shield.SELFDESTRUCT_QUEUE);
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:274
    public override async DmTask<object> HasProximity(atom_movable target = null)
    {
        if (host_machine == null || host_machine.loc != loc) //muh machine's gone, delete myself because im disarmed
        {
            qdel(this);
            return null;
        }
        if (!isliving(target))
            return null;
        if (!(trigger_cooldown <= world.time)) //do nothing if we're on cooldown (COOLDOWN_FINISHED)
            return null;
        if (uses_remaining == 0) //deletes trap if it triggers when it has no uses left. should only happen if var edited but lets just be safe
        {
            qdel(this);
            return null;
        }
        if (IS_UNCONSCIOUS_OR_CRIT((mob)target)) //ensure the guy triggering us is alive
            return null;
        if (!Dm.truthy(faction_check_atom(target))) //and make sure it ain't someone on our team
        {
            trigger_cooldown = world.time + 4 * SECONDS; // COOLDOWN_START
            trap_alerted();
        }
        return null;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:289
    public virtual void trap_alerted()
    {
        if (host_machine != null && host_machine.loc == loc) //if someone breaks or moves the machine before the trap goes off, this should fail to do anything
        {
            visible_message(span_boldwarning(I18n.T("Sparks fly from [] as it shakes vigorously!", host_machine)));
            do_sparks(number: 3, source: host_machine);
            host_machine.Shake(2, 1, trigger_delay);
            _addtimer(Dm.@new<datum_callback>(this, nameof(trap_effect)), trigger_delay, file: "code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm", line: 295);
        }
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/hauntedtradingpost.dm:297
    public virtual async DmTask trap_effect()
    {
        foreach (mob_living living_mob in Dm.each<mob_living>(range(shock_range, this)))
        {
            if (Dm.truthy(faction_check_atom(living_mob)))
                continue;
            to_chat(living_mob, span_warning(I18n.T("You are struck by an arc of electricity!")));
            Beam(living_mob, icon_state: Dm.text("lightning[]", rand(1, 12)), time: 0.5f * SECONDS);
            // the arguments after the flags are positional, as tg passes them (carbon reads jitter, stutter, then stun)
            await living_mob.electrocute_act(shock_damage, host_machine, 1, SHOCK_NOGLOVES, stun_duration, jitter_time, stutter_time);
        }
        foreach (obj_item_food deadmouse in Dm.each<obj_item_food>(range(shock_range, this)))
            Beam(deadmouse, icon_state: Dm.text("lightning[]", rand(1, 12)), time: 0.5f * SECONDS);
        do_sparks(number: 1, source: host_machine);
        await host_machine.take_damage(machine_overload_damage, sound_effect: FALSE);
        uses_remaining--;
        if (uses_remaining <= 0)
            qdel(this);
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/effects/step_triggers.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the step trigger's base (it fires when something walks onto its tile), the message trigger, the thrower, the
// teleporters (fixed, random, offset and fancy), the sound trigger and the outfitter. The var blocks are generated.

public sealed partial class TgState
{
    // tg: code/game/objects/effects/step_triggers.dm:12 (var/static/list/loc_connections)
    internal DmList obj_effect_step_trigger__Initialize__loc_connections;
}

/* Simple object type, calls a proc when "stepped" on by something */
// tg: code/game/objects/effects/step_triggers.dm:3
public partial class obj_effect_step_trigger : obj_effect
{
    // tg: code/game/objects/effects/step_triggers.dm:10
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        DmList loc_connections = TgState.Current.obj_effect_step_trigger__Initialize__loc_connections ??= Dm.list(
            Dm.kv(COMSIG_ATOM_ENTERED, nameof(on_entered)));
        Waiting.NoSleep(AddElement(typeof(datum_element_connect_loc), loc_connections));
        return dot;
    }

    // tg: code/game/objects/effects/step_triggers.dm:17
    public virtual async DmTask<object> Trigger(atom_movable A = null)
    {
        await DmTask.CompletedTask;
        return 0;
    }

    // tg: code/game/objects/effects/step_triggers.dm:20
    [SignalHandler]
    public virtual void on_entered(datum source = null, atom_movable entering = null, params object[] __extra)
    {
        if (entering == null || entering == this || Dm.num(entering.invisibility) >= INVISIBILITY_ABSTRACT || entering is atom_movable_mirage_holder) //dont teleport ourselves, abstract objects, and mirage holders due to init shenanigans
            return;
        if (isobserver(entering) && !Dm.truthy(affect_ghosts))
            return;
        if (!ismob(entering) && Dm.truthy(mobs_only))
            return;
        Waiting.Detach(Trigger(entering));
    }

    // tg: code/game/objects/effects/step_triggers.dm:31
    public override DmTask<object> singularity_act()
    {
        return default;
    }

    // tg: code/game/objects/effects/step_triggers.dm:34
    public override DmTask<object> singularity_pull(atom singularity = null, object current_size = null)
    {
        return default;
    }
}

/* Sends a message to mob when triggered*/
// tg: code/game/objects/effects/step_triggers.dm:39
public partial class obj_effect_step_trigger_message : obj_effect_step_trigger
{
    // tg: code/game/objects/effects/step_triggers.dm:44
    [DmParams("M")]
    public override async DmTask<object> Trigger(atom_movable A = null)
    {
        await DmTask.CompletedTask;
        var M = (mob)A;
        if (M.client != null)
        {
            to_chat(M, span_info(Dm.text("[]", message)));
            if (Dm.truthy(once))
                qdel(this);
        }
        return null;
    }
}

/* Tosses things in a certain direction */
// tg: code/game/objects/effects/step_triggers.dm:51
public partial class obj_effect_step_trigger_thrower : obj_effect_step_trigger
{
    // tg: code/game/objects/effects/step_triggers.dm:61
    public override async DmTask<object> Trigger(atom_movable A = null)
    {
        await DmTask.CompletedTask;
        if (A == null || !ismovable(A))
            return null;
        atom_movable AM = A;
        foreach (obj_effect_step_trigger_thrower T in Dm.each<obj_effect_step_trigger_thrower>(orange(2, this)))
        {
            if (Dm.@in(AM, T.affecting))
                return null;
        }

        if (Dm.truthy(immobilize))
            ADD_TRAIT(AM, TRAIT_IMMOBILIZED, REF(this));

        affecting[AM] = AM.dir;
        datum_move_loop loop = GLOB.move_manager.move(AM, direction, speed, Dm.truthy(tiles) ? tiles * speed : INFINITY) as datum_move_loop;
        RegisterSignal(loop, COMSIG_MOVELOOP_PREPROCESS_CHECK, nameof(pre_move));
        RegisterSignal(loop, COMSIG_MOVELOOP_POSTPROCESS, nameof(post_move));
        RegisterSignal(loop, COMSIG_QDELETING, nameof(set_to_normal));
        return null;
    }

    // tg: code/game/objects/effects/step_triggers.dm:78
    [SignalHandler]
    public virtual void pre_move(datum_move_loop source = null)
    {
        atom_movable being_moved = source.moving;
        affecting[being_moved] = being_moved.dir;
    }

    // tg: code/game/objects/effects/step_triggers.dm:83
    [SignalHandler]
    public virtual void post_move(datum_move_loop source = null)
    {
        atom_movable being_moved = source.moving;
        if (!Dm.truthy(facedir))
            Waiting.NoSleep(being_moved.setDir(affecting[being_moved]));
        if (!Dm.eq(being_moved.z, z))
        {
            qdel(source);
            return;
        }
        if (!Dm.truthy(nostop))
        {
            foreach (obj_effect_step_trigger T in Dm.each<obj_effect_step_trigger>(get_turf(being_moved)))
            {
                if (Dm.truthy(T.stopper) && T != this)
                {
                    qdel(source);
                    return;
                }
            }
        }
        else
        {
            foreach (obj_effect_step_trigger_teleporter T in Dm.each<obj_effect_step_trigger_teleporter>(get_turf(being_moved)))
            {
                if (Dm.truthy(T.stopper))
                {
                    qdel(source);
                    return;
                }
            }
        }
    }

    // tg: code/game/objects/effects/step_triggers.dm:102
    [SignalHandler]
    public virtual void set_to_normal(datum_move_loop source = null)
    {
        atom_movable being_moved = source.moving;
        Dm.remove(ref affecting, being_moved);
        REMOVE_TRAIT(being_moved, TRAIT_IMMOBILIZED, REF(this));
    }
}

/* Instant teleporter */
// tg: code/game/objects/effects/step_triggers.dm:115
public partial class obj_effect_step_trigger_teleporter : obj_effect_step_trigger
{
    // tg: code/game/objects/effects/step_triggers.dm:120
    public override async DmTask<object> Trigger(atom_movable A = null)
    {
        if (Dm.truthy(teleport_x) && Dm.truthy(teleport_y) && Dm.truthy(teleport_z))
        {
            turf T = locate(teleport_x, teleport_y, teleport_z);
            await A.forceMove(T);
        }
        return null;
    }
}

/* Random teleporter, teleports atoms to locations ranging from teleport_x - teleport_x_offset, etc */
// tg: code/game/objects/effects/step_triggers.dm:128
public partial class obj_effect_step_trigger_teleporter_random : obj_effect_step_trigger_teleporter
{
    // tg: code/game/objects/effects/step_triggers.dm:134
    public override async DmTask<object> Trigger(atom_movable A = null)
    {
        if (Dm.truthy(teleport_x) && Dm.truthy(teleport_y) && Dm.truthy(teleport_z))
        {
            if (Dm.truthy(teleport_x_offset) && Dm.truthy(teleport_y_offset) && Dm.truthy(teleport_z_offset))
            {
                turf T = locate(rand(teleport_x, teleport_x_offset), rand(teleport_y, teleport_y_offset), rand(teleport_z, teleport_z_offset));
                if (T != null)
                    await A.forceMove(T);
            }
        }
        return null;
    }
}

/* Teleports atoms directly to an offset, no randomness, looping hallways! */
// tg: code/game/objects/effects/step_triggers.dm:143
public partial class obj_effect_step_trigger_teleporter_offset : obj_effect_step_trigger_teleporter
{
    // tg: code/game/objects/effects/step_triggers.dm:148
    [SignalHandler]
    [DmParams("source", "entered", "old_loc")]
    public override void on_entered(datum source = null, atom_movable entering = null, params object[] __extra)
    {
        atom old_loc = Dm.arg<atom>(__extra, 0);
        if (old_loc == null || !Dm.truthy(Waiting.NoSleep(old_loc.Adjacent(loc)))) // prevents looping, if we were teleported into this then the old loc is usually not adjacent
            return;
        base.on_entered(source, entering, __extra);
    }

    // tg: code/game/objects/effects/step_triggers.dm:153
    [DmParams("poor_soul")]
    public override async DmTask<object> Trigger(atom_movable A = null)
    {
        atom_movable poor_soul = A;
        turf destination = locate(x + teleport_x_offset, y + teleport_y_offset, z);
        if (destination == null)
            return null;
        await poor_soul.forceMove(destination);
        if (poor_soul is mob_living living_soul && living_soul.client != null)
            living_soul.client.move_delay = 0;
        return null;
    }
}

/* Fancy teleporter, creates sparks and smokes when used */
// tg: code/game/objects/effects/step_triggers.dm:163
public partial class obj_effect_step_trigger_teleport_fancy : obj_effect_step_trigger
{
    // tg: code/game/objects/effects/step_triggers.dm:173
    [DmParams("M")]
    public override async DmTask<object> Trigger(atom_movable A = null)
    {
        mob M = A as mob;
        turf dest = locate(Dm.num(locationx), Dm.num(locationy), z);
        await M.Move(dest);

        if (Dm.truthy(entersparks))
            do_sparks(4, TRUE, this);

        if (Dm.truthy(exitsparks))
            do_sparks(4, TRUE, dest);

        if (Dm.truthy(entersmoke))
            await do_smoke(4, this, this);

        if (Dm.truthy(exitsmoke))
            await do_smoke(4, dest, dest);

        uses--;
        if (uses == 0)
            qdel(this);
        return null;
    }
}

/* Simple sound player, Mapper friendly! */
// tg: code/game/objects/effects/step_triggers.dm:194
public partial class obj_effect_step_trigger_sound_effect : obj_effect_step_trigger
{
    // tg: code/game/objects/effects/step_triggers.dm:203
    public override async DmTask<object> Trigger(atom_movable A = null)
    {
        await DmTask.CompletedTask;
        turf T = get_turf(A);

        if (T == null)
            return null;

        if (Dm.truthy(triggerer_only) && ismob(A))
        {
            var B = (mob)A;
            B.playsound_local(T, this.sound, volume, freq_vary);
        }
        else
            playsound(T, this.sound, volume, freq_vary, extra_range);

        if (Dm.truthy(happens_once))
            qdel(this);
        return null;
    }
}

/// Forces a given outfit onto any carbon which crosses it, for event maps
// tg: code/game/objects/effects/step_triggers.dm:225
public partial class obj_effect_step_trigger_outfitter : obj_effect_step_trigger
{
    // tg: code/game/objects/effects/step_triggers.dm:231
    public override async DmTask<object> Trigger(atom_movable A = null)
    {
        if (!ishuman(A))
            return null;

        var fellow = (mob_living_carbon_human)A;
        await fellow.delete_equipment();
        await fellow.equipOutfit(outfit_to_equip, FALSE);

        if (Dm.truthy(happens_once))
            qdel(this);
        return null;
    }
}

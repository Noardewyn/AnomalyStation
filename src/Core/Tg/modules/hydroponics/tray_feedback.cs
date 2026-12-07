// The port's own feedback for a hydroponics tray (DV935, DV936): a harvest pays out one item at a time in an arc, and each action on the
// tray (harvest, clearing a dead plant, weeding, digging out, planting, watering, feeding) shows a short burst of particles with a sound.
// tg (code/modules/hydroponics/hydroponics.dm) drops the whole harvest at once and shows only its splash for poured reagents.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.particles_tray_burst))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.particles_tray_burst_harvest))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.particles_tray_burst_dead))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.particles_tray_burst_weeds))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.particles_tray_burst_soil))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.particles_tray_burst_planted))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.particles_tray_burst_water))]
[assembly: DmPortType(typeof(Anomaly.Core.Tg.particles_tray_burst_drips))]

namespace Anomaly.Core.Tg;

public partial class obj_machinery_hydroponics
{
    /// <summary>Deciseconds between two items of a payout, at most.</summary>
    public const float PayoutGap = 2;

    /// <summary>The longest a whole payout takes (deciseconds): a big harvest comes out faster.</summary>
    public const float PayoutLength = 25;

    /// <summary>How long one item flies from the tray to its landing spot (deciseconds), the length of tg's do_drop_animation.</summary>
    public const float PayoutFlight = 3;

    /// <summary>
    /// DEVIATION(DV935): the harvest <paramref name="products"/>, made where tg drops them, leave the world and come back one at a time, each
    /// flying from the tray to its spot in an arc with a pop; with a plant <paramref name="bag"/> each then goes into the bag. An item someone
    /// or something moved meanwhile is left alone.
    /// </summary>
    public void pay_out(object products, mob user, obj_item_storage_bag_plants bag = null)
    {
        var items = new System.Collections.Generic.List<(obj_item Item, turf Landing)>();
        foreach (obj_item item in Dm.each<obj_item>(products))
        {
            if (!QDELETED(item) && item.loc is turf landing)
                items.Add((item, landing));
        }
        if (items.Count == 0)
            return;
        float gap = Math.Min(PayoutGap, PayoutLength / items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            (obj_item item, turf landing) = items[i];
            Waiting.NoSleep(item.moveToNullspace());
            spawn(i == 0 ? -1 : i * gap, async () => await toss_out(item, landing, user, bag));
        }
    }

    private async DmTask toss_out(obj_item item, turf landing, mob user, obj_item_storage_bag_plants bag)
    {
        if (QDELETED(item) || item.loc != null)
            return;
        await item.forceMove(landing);
        // a little spread, so the items do not land on one another
        item.pixel_x = item.base_pixel_x + rand(-6, 6);
        item.pixel_y = item.base_pixel_y + rand(-6, 6);
        item.do_drop_animation(QDELETED(this) ? landing : this);
        // the arc: a hop over tg's slide, run beside it
        float ground = item.pixel_z;
        Dm.animate(item, Dm.named("pixel_z", ground + 14), Dm.named("time", PayoutFlight / 2), Dm.named("easing", Dm.bitor(SINE_EASING, EASE_OUT)), Dm.named("flags", ANIMATION_PARALLEL));
        Dm.animate(Dm.named("pixel_z", ground), Dm.named("time", PayoutFlight / 2), Dm.named("easing", Dm.bitor(SINE_EASING, EASE_IN)));
        playsound(landing, "sound/effects/pop.ogg", 25, TRUE);
        if (bag != null)
        {
            spawn(PayoutFlight, async () =>
            {
                if (!QDELETED(item) && !QDELETED(bag) && item.loc == landing)
                    bag.atom_storage?.attempt_insert(item, user, TRUE);
                await DmTask.CompletedTask;
            });
        }
    }

    /// <summary>
    /// DEVIATION(DV936): a short burst of <paramref name="kind"/> particles over the tray, tinted <paramref name="color"/> when given, with
    /// <paramref name="sound"/>.
    /// </summary>
    public void tray_burst(Type kind, object sound = null, object color = null)
    {
        if (QDELETED(this))
            return;
        obj_effect_abstract_particle_holder holder = Dm.@new<obj_effect_abstract_particle_holder>(this, kind);
        if (color != null && holder.particles is particles set)
            set.color = color;
        if (sound != null)
            playsound(this, sound, 40, TRUE);
        // gone before its particles die, so the set spawns once; the client lets the live ones finish
        spawn(6, async () =>
        {
            qdel(holder);
            await DmTask.CompletedTask;
        });
    }
}

/// <summary>DV936: a burst over a tray's basin: all at once, flung up and falling back, a second long.</summary>
[DmPath("/particles/tray_burst")]
public partial class particles_tray_burst : particles
{
    public particles_tray_burst()
    {
        icon = Dm.resource("icons/effects/particles/generic.dmi");
        icon_state = "curl";
        width = 96;
        height = 96;
        count = 12;
        spawning = 12;
        lifespan = 10;
        fade = 5;
        rotation = 30;
    }

    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        position = Dm.generator("box", Dm.list(-12, 0, -10), Dm.list(12, 4, 10));
        velocity = Dm.generator("box", Dm.list(-1, 1.5f, -1), Dm.list(1, 3, 1));
        gravity = Dm.list(0, -0.35f);
        scale = Dm.generator("vector", Dm.list(0.5f, 0.5f), Dm.list(1, 1));
        spin = Dm.generator("num", -20, 20);
    }
}

/// <summary>A harvest: green leaves.</summary>
[DmPath("/particles/tray_burst/harvest")]
public partial class particles_tray_burst_harvest : particles_tray_burst
{
    public particles_tray_burst_harvest()
    {
        color = "#5fcf3f";
        count = 14;
        spawning = 14;
    }
}

/// <summary>A dead plant cleared: dry brown leaves, slower.</summary>
[DmPath("/particles/tray_burst/dead")]
public partial class particles_tray_burst_dead : particles_tray_burst
{
    public particles_tray_burst_dead()
    {
        color = "#8a6a3a";
    }

    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        velocity = Dm.generator("box", Dm.list(-0.8f, 0.8f, -0.8f), Dm.list(0.8f, 2, 0.8f));
        gravity = Dm.list(0, -0.2f);
    }
}

/// <summary>Weeds pulled: dark green clippings, flung out to the sides.</summary>
[DmPath("/particles/tray_burst/weeds")]
public partial class particles_tray_burst_weeds : particles_tray_burst
{
    public particles_tray_burst_weeds()
    {
        icon_state = "cross";
        color = "#3f8f2f";
        count = 10;
        spawning = 10;
    }

    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        velocity = Dm.generator("box", Dm.list(-2, 1, -2), Dm.list(2, 2.5f, 2));
    }
}

/// <summary>A tray dug out: clumps of soil, thrown higher.</summary>
[DmPath("/particles/tray_burst/soil")]
public partial class particles_tray_burst_soil : particles_tray_burst
{
    public particles_tray_burst_soil()
    {
        icon_state = "dot";
        color = "#5a3c22";
        count = 16;
        spawning = 16;
    }

    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        velocity = Dm.generator("box", Dm.list(-1.2f, 2, -1.2f), Dm.list(1.2f, 3.5f, 1.2f));
    }
}

/// <summary>A seed planted: a small puff of soil.</summary>
[DmPath("/particles/tray_burst/planted")]
public partial class particles_tray_burst_planted : particles_tray_burst
{
    public particles_tray_burst_planted()
    {
        icon_state = "dot";
        color = "#6a4a2a";
        count = 6;
        spawning = 6;
    }

    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        position = Dm.generator("box", Dm.list(-3, 0, -3), Dm.list(3, 2, 3));
        velocity = Dm.generator("box", Dm.list(-0.6f, 1, -0.6f), Dm.list(0.6f, 1.8f, 0.6f));
    }
}

/// <summary>Water poured: blue droplets.</summary>
[DmPath("/particles/tray_burst/water")]
public partial class particles_tray_burst_water : particles_tray_burst
{
    public particles_tray_burst_water()
    {
        icon_state = "drop";
        color = "#4aa3ff";
        rotation = 0;
    }

    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        spin = 0;
    }
}

/// <summary>Anything else poured in (nutrient, pest killer): drips in the poured reagents' colour (tray_burst's color).</summary>
[DmPath("/particles/tray_burst/drips")]
public partial class particles_tray_burst_drips : particles_tray_burst_water
{
    public particles_tray_burst_drips()
    {
        color = "#c0e070";
        count = 8;
        spawning = 8;
    }

    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        velocity = Dm.generator("box", Dm.list(-0.6f, 1, -0.6f), Dm.list(0.6f, 2, 0.6f));
    }
}

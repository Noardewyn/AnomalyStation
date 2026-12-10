// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/pyromania.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the fear system's pyrophobia counts the fires nearby with count_nearby_fire_sources). The var blocks are
// generated.

public partial class atom
{
    // tg: code/datums/quirks/positive_quirks/pyromania.dm:63
    public virtual object count_nearby_fire_sources(object radius = null, object weighted = null)
    {
        radius ??= 5;
        weighted ??= FALSE;
        float fire_size = 0;
        bool w = Dm.truthy(weighted);

        foreach (atom_movable thing in Dm.each<atom_movable>(view(radius, this)))
        {
            // scales based on fire stacks. also includes the mob itself.
            if (Dm.truthy((thing as mob_living)?.on_fire))
                fire_size += w ? (Dm.num(((mob_living)thing).fire_stacks) / 20) : 1;
            // giant pile of fire
            else if (Dm.truthy((thing as obj_structure_bonfire)?.burning))
                fire_size += w ? 1.0f : 1;
            // relatively safe, at least safer than a bonfire
            else if (Dm.truthy((thing as obj_structure_fireplace)?.lit))
                fire_size += w ? 0.5f : 1;
            // various small flames, but elevated if they are being held
            else if (Dm.truthy((thing as obj_item_flashlight_flare)?.light_on))
                fire_size += w ? (thing.loc == this ? 1.0f : 0.2f) : 1;
            else if (Dm.truthy((thing as obj_item_match)?.lit))
                fire_size += w ? (thing.loc == this ? 1.0f : 0.2f) : 1;
            else if (Dm.truthy((thing as obj_item_lighter)?.lit))
                fire_size += w ? (thing.loc == this ? 1.0f : 0.2f) : 1;
            // hotspots are huge walls of fire, but also spammed a lot, so weighted down a bit
            else if (thing is obj_effect_hotspot)
                fire_size += w ? 1.2f : 1;
            // any other random item being on fire, these are more uncontrolled, and potentially even being worn
            else if (Dm.truthy(Dm.bitand(thing.resistance_flags, ON_FIRE)))
                fire_size += w ? (thing.loc == this ? 2.0f : 0.2f) : 1;
        }

        return fire_size;
    }
}

// tg: code/datums/quirks/positive_quirks/pyromania.dm:92
public partial class datum_mood_event_pyromania : datum_mood_event
{
    // tg: code/datums/quirks/positive_quirks/pyromania.dm:96
    [DmParams("fire_size")]
    public override async DmTask add_effects(params object[] __extra)
    {
        object fire_size = Dm.arg(__extra, 0);
        fire_size ??= 0f;
        mood_change = Dm.num(fire_size);
    }

    // tg: code/datums/quirks/positive_quirks/pyromania.dm:99
    [DmParams("home", "new_event", "fire_size")]
    public override object be_replaced(datum_mood home = null, datum_mood_event new_event = null, params object[] __extra)
    {
        object fire_size = Dm.arg(__extra, 0);
        fire_size ??= 0f;
        mood_change = max(mood_change, Dm.num(fire_size));
        return BLOCK_NEW_MOOD;
    }
}

// tg: code/datums/quirks/positive_quirks/pyromania.dm:1
public partial class datum_quirk_pyromania : datum_quirk
{
    // tg: code/datums/quirks/positive_quirks/pyromania.dm:18
    public override DmTask post_add()
    {
        object pyro_policy = get_policy(Dm.text("[]", type)) is var policy && Dm.truthy(policy)
            ? policy
            : I18n.T("Please note that your [] does NOT give you any additional right to spread fires.", LOWER_TEXT(name));
        to_chat(quirk_holder, span_info(Dm.str(pyro_policy)));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/positive_quirks/pyromania.dm:22
    public override async DmTask add(client client_source = null)
    {
        await base.add(client_source);
        MODIFY_PHYSIOLOGY(quirk_holder, PHYS_COEFF_HEAT, damage_mod);
        RegisterSignal(quirk_holder, COMSIG_MOB_APPLY_DAMAGE, nameof(damage_taken));
    }

    // tg: code/datums/quirks/positive_quirks/pyromania.dm:27
    public override async DmTask remove(params object[] __extra)
    {
        await base.remove(__extra);
        UnregisterSignal(quirk_holder, COMSIG_MOB_APPLY_DAMAGE);
        if (QDELING(quirk_holder))
            return;
        MODIFY_PHYSIOLOGY(quirk_holder, PHYS_COEFF_HEAT, 1 / damage_mod);
        quirk_holder.clear_mood_event("pyromania_fire");
    }

    // tg: code/datums/quirks/positive_quirks/pyromania.dm:36
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        float fire_size = Dm.num(quirk_holder.count_nearby_fire_sources());
        if (fire_size != last_fire_size)
        {
            if (fire_size >= 1)
                Waiting.NoSleep(quirk_holder.add_mood_event("pyromania_fire", typeof(datum_mood_event_pyromania), round(fire_size)));
            else
                quirk_holder.clear_mood_event("pyromania_fire");
        }
        last_fire_size = fire_size;

        // COOLDOWN_FINISHED(src, start_fire_cd)
        if (start_fire_cd <= world.time && SPT_PROB((SANITY_NEUTRAL - Dm.num(quirk_holder.mob_mood?.sanity)) / 5, Dm.num(seconds_per_tick)))
        {
            foreach (obj_item_lighter lighter in Dm.each<obj_item_lighter>(quirk_holder.held_items))
            {
                if (Dm.truthy(lighter.lit))
                    continue;
                to_chat(quirk_holder, span_warning(I18n.T("You impulsively strike [], trying to start a flame...", lighter)));
                Waiting.NoSleep(lighter.attack_self(quirk_holder));
                start_fire_cd = world.time + 4 * SECONDS; // COOLDOWN_START
                break;
            }
        }
        return null;
    }

    /// Tracks when we're taking damage to temporarily pause attempts to strike up a flame
    // tg: code/datums/quirks/positive_quirks/pyromania.dm:55
    [SignalHandler]
    public virtual void damage_taken(datum source = null, object damage_amount = null, object damage_type = null, params object[] __extra)
    {
        if (Dm.num(damage_amount) >= 5 && (Dm.eq(damage_type, BRUTE) || Dm.eq(damage_type, BURN) || Dm.eq(damage_type, STAMINA)))
            start_fire_cd = world.time + 12 * SECONDS; // COOLDOWN_START
    }
}

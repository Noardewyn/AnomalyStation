// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/summoning.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: its holder summons mobs where it hits (the summoning fantasy suffix, the turrets). The var block is
// generated. tg declares spawn_sound but never plays it; kept so.

// tg: code/datums/components/summoning.dm:1
public partial class datum_component_summoning : datum_component
{
    // tg: code/datums/components/summoning.dm:21
    [DmParams("mob_types", "spawn_chance", "max_mobs", "spawn_delay", "spawn_text", "spawn_sound", "faction")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object mob_types = Dm.arg(__extra, 0);
        object spawn_chance = Dm.arg(__extra, 1) ?? 100;
        object max_mobs = Dm.arg(__extra, 2) ?? 3;
        object spawn_delay = Dm.arg(__extra, 3) ?? 10 * SECONDS;
        object spawn_text = Dm.arg(__extra, 4) ?? I18n.T("appears out of nowhere");
        object spawn_sound = Dm.arg(__extra, 5) ?? Dm.resource("sound/effects/magic/summon_magic.ogg");
        DmList faction = Dm.arg<DmList>(__extra, 6);
        if (!isitem(parent) && !ishostile(parent) && !isgun(parent) && !ismachinery(parent) && !isstructure(parent) && !isprojectilespell(parent))
            return COMPONENT_INCOMPATIBLE;

        this.mob_types = mob_types as DmList;
        this.spawn_chance = spawn_chance;
        this.max_mobs = max_mobs;
        this.spawn_delay = spawn_delay;
        this.spawn_text = spawn_text;
        this.spawn_sound = spawn_sound;
        this.faction = faction;
        return null;
    }

    // tg: code/datums/components/summoning.dm:41
    public override async DmTask RegisterWithParent()
    {
        if (ismachinery(parent) || isstructure(parent) || isgun(parent) || isprojectilespell(parent)) // turrets, etc
            RegisterSignal(parent, COMSIG_PROJECTILE_ON_HIT, nameof(projectile_hit));
        else if (isitem(parent))
            RegisterSignal(parent, COMSIG_ITEM_AFTERATTACK, nameof(item_afterattack));
        else if (ishostile(parent))
            RegisterSignal(parent, COMSIG_HOSTILE_POST_ATTACKINGTARGET, nameof(hostile_attackingtarget));
    }

    // tg: code/datums/components/summoning.dm:49
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_ITEM_AFTERATTACK, COMSIG_HOSTILE_POST_ATTACKINGTARGET, COMSIG_PROJECTILE_ON_HIT));
    }

    // tg: code/datums/components/summoning.dm:52
    [SignalHandler]
    public virtual void item_afterattack(obj_item source = null, atom target = null, mob user = null, DmList modifiers = null)
    {
        do_spawn_mob(get_turf(target), user);
    }

    // tg: code/datums/components/summoning.dm:57
    [SignalHandler]
    public virtual void hostile_attackingtarget(mob_living_simple_animal_hostile attacker = null, atom target = null, object success = null)
    {
        if (!Dm.truthy(success))
            return;
        do_spawn_mob(get_turf(target), attacker);
    }

    // tg: code/datums/components/summoning.dm:64
    [SignalHandler]
    public virtual void projectile_hit(datum fired_from = null, atom_movable firer = null, atom target = null, object Angle = null)
    {
        do_spawn_mob(get_turf(target), firer);
    }

    // tg: code/datums/components/summoning.dm:69
    public virtual void do_spawn_mob(atom spawn_location = null, object summoner = null)
    {
        if (Dm.length(spawned_mobs) >= Dm.num(max_mobs) || !(summon_cooldown <= world.time) || !prob(Dm.num(spawn_chance)))
            return;
        summon_cooldown = world.time + Dm.num(spawn_delay); // COOLDOWN_START(src, summon_cooldown, spawn_delay)
        Type chosen_mob_type = pick(mob_types) as Type;
        mob_living summoned = Dm.@new(chosen_mob_type, spawn_location) as mob_living;
        if (ishostile(summoned))
        {
            mob_living_simple_animal_hostile angry_boy = summoned as mob_living_simple_animal_hostile;
            Dm.combine(ref angry_boy.friends, summoner); // do not attack our summon boy
        }
        Dm.combine(ref spawned_mobs, summoned);
        if (Dm.truthy(faction))
            summoned.set_faction(faction);
        RegisterSignals(summoned, Dm.list(COMSIG_LIVING_DEATH, COMSIG_QDELETING), nameof(on_spawned_death));
        spawn_location.visible_message(span_danger(I18n.T("[] []!", summoned, spawn_text)));
    }

    /// When a spawned thing dies, remove it from our list
    // tg: code/datums/components/summoning.dm:85
    [SignalHandler]
    public virtual void on_spawned_death(mob killed = null, object gibbed = null)
    {
        UnregisterSignal(killed, Dm.list(COMSIG_LIVING_DEATH, COMSIG_QDELETING));
        Dm.remove(ref spawned_mobs, killed);
    }
}

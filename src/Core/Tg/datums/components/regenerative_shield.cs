// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/regenerative_shield.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the regenerative shield, which gives a mob a number of hits it tanks (blocking damage below a threshold) and then
// needs time to recharge. The var block is generated.

/// gives the mobs a regenerative shield, it will tank hits for them and then need to recharge for a bit
// tg: code/datums/components/regenerative_shield.dm:4
public partial class datum_component_regenerative_shield : datum_component
{
    // tg: code/datums/components/regenerative_shield.dm:1  #define SHIELD_FILTER "shield filter" (file-local)
    private const string SHIELD_FILTER = "shield filter";

    // tg: code/datums/components/regenerative_shield.dm:14
    [DmParams("number_of_hits", "damage_threshold", "regeneration_time", "shield_overlays")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object number_of_hits = Dm.arg(__extra, 0) ?? 15;
        object damage_threshold = Dm.arg(__extra, 1) ?? 50;
        object regeneration_time = Dm.arg(__extra, 2) ?? 2 * MINUTES;
        DmList shield_overlays = Dm.arg<DmList>(__extra, 3);
        if (!isliving(parent))
            return COMPONENT_INCOMPATIBLE;
        this.number_of_hits = Dm.num(number_of_hits);
        this.damage_threshold = damage_threshold;
        this.regeneration_time = regeneration_time;

        atom_movable living_parent = (atom_movable)parent;
        foreach (object type_path in Dm.each(shield_overlays))
        {
            if (!ispath(type_path))
                continue;
            obj_effect_overlay new_effect = Dm.@new((Type)type_path) as obj_effect_overlay;
            Dm.combine(living_parent.vis_contents, new_effect);
            apply_filter_effects(new_effect);
            Dm.append(ref this.shield_overlays, new_effect);
        }
        return null;
    }

    // tg: code/datums/components/regenerative_shield.dm:30
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        ADD_TRAIT(parent, TRAIT_REGEN_SHIELD, REF(this));
        RegisterSignal(parent, COMSIG_LIVING_CHECK_BLOCK, nameof(block_attack));
    }

    // tg: code/datums/components/regenerative_shield.dm:35
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        atom_movable living_parent = (atom_movable)parent;
        foreach (obj_effect overlay in Dm.each<obj_effect>(shield_overlays))
            Dm.remove(living_parent.vis_contents, overlay);
        QDEL_LIST(shield_overlays);
        UnregisterSignal(parent, COMSIG_LIVING_CHECK_BLOCK);
        REMOVE_TRAIT(parent, TRAIT_REGEN_SHIELD, REF(this));
        await base.UnregisterFromParent(__extra);
    }

    // tg: code/datums/components/regenerative_shield.dm:44
    [SignalHandler]
    public virtual object block_attack(mob_living source = null, atom hitby = null, object damage = null, object attack_text = null, object attack_type = null, object armour_penetration = null, object damage_type = null, object attack_flag = null)
    {
        if (Dm.num(damage) <= 0 || Dm.eq(damage_type, STAMINA))
            return NONE;

        if (Dm.num(damage) >= Dm.num(damage_threshold) || number_of_hits <= 0)
            return NONE;

        playsound(get_turf(parent), Dm.resource("sound/items/weapons/tap.ogg"), 20);
        Dm.@new<obj_effect_temp_visual_guardian_phase_out>(get_turf(parent));
        number_of_hits = max(0, number_of_hits - 1);
        if (number_of_hits <= 0)
            disable_shield();
        return SUCCESSFUL_BLOCK;
    }

    // tg: code/datums/components/regenerative_shield.dm:69
    public virtual void disable_shield()
    {
        _addtimer(Dm.@new<datum_callback>(this, nameof(enable_shield)), Dm.num(regeneration_time), file: "code/datums/components/regenerative_shield.dm", line: 70);
        foreach (obj_effect my_effect in Dm.each<obj_effect>(shield_overlays))
        {
            animate(my_effect, Dm.named("alpha", 0), Dm.named("time", 3 * SECONDS));
            my_effect.remove_filter(SHIELD_FILTER);
        }
        playsound(parent as atom, Dm.resource("sound/vehicles/mecha/mech_shield_drop.ogg"), 20);
    }

    // tg: code/datums/components/regenerative_shield.dm:76
    public virtual void enable_shield()
    {
        number_of_hits = Dm.initial(this, (datum_component_regenerative_shield p) => p.number_of_hits);
        foreach (obj_effect my_effect in Dm.each<obj_effect>(shield_overlays))
        {
            animate(my_effect, Dm.named("alpha", 255), Dm.named("time", 3 * SECONDS));
            _addtimer(Dm.@new<datum_callback>(this, nameof(apply_filter_effects), my_effect), 5 * SECONDS, file: "code/datums/components/regenerative_shield.dm", line: 80);
        }
        playsound(parent as atom, Dm.resource("sound/vehicles/mecha/mech_shield_raise.ogg"), 20);
    }

    // tg: code/datums/components/regenerative_shield.dm:83
    public virtual void apply_filter_effects(obj_effect new_effect = null)
    {
        if (new_effect == null)
            return;
        new_effect.add_filter(SHIELD_FILTER, 1, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", "#b6e6f3"), Dm.kv("alpha", 0), Dm.kv("size", 1)));
        object filter = new_effect.get_filter(SHIELD_FILTER);
        animate(filter, Dm.named("alpha", 200), Dm.named("time", 0.5f * SECONDS), Dm.named("loop", -1));
        animate(Dm.named("alpha", 0), Dm.named("time", 0.5f * SECONDS));
    }
}

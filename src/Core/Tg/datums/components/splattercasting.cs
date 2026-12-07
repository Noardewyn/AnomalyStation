// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/splattercasting.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/datums/components/splattercasting.dm:12
public partial class datum_component_splattercasting : datum_component
{
    private const float COOLDOWN_TO_BLOOD_RATIO = 0.5f;

    // tg: code/datums/components/splattercasting.dm:14
    public override DmTask<object> Initialize(params object[] __extra) =>
        DmTask<object>.FromResult(iscarbon(parent) ? null : COMPONENT_INCOMPATIBLE);

    // tg: code/datums/components/splattercasting.dm:18
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_SPECIES_LOSS, nameof(on_species_change));
        RegisterSignal(parent, COMSIG_MOB_SPELL_PROJECTILE, nameof(on_spell_projectile));
        RegisterSignal(parent, COMSIG_MOB_BEFORE_SPELL_CAST, nameof(on_before_spell_cast));
        RegisterSignal(parent, COMSIG_MOB_AFTER_SPELL_CAST, nameof(on_after_spell_cast));
        ADD_TRAIT(parent, TRAIT_SPLATTERCASTER, REF(this));
    }

    // tg: code/datums/components/splattercasting.dm:26
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await base.UnregisterFromParent(__extra);
        UnregisterSignal(parent, Dm.list(COMSIG_SPECIES_LOSS, COMSIG_MOB_SPELL_PROJECTILE, COMSIG_MOB_BEFORE_SPELL_CAST, COMSIG_MOB_AFTER_SPELL_CAST));
        REMOVE_TRAIT(parent, TRAIT_SPLATTERCASTER, REF(this));
    }

    // tg: code/datums/components/splattercasting.dm:32
    [SignalHandler]
    public virtual void on_species_change(mob_living_carbon source = null, datum_species lost_species = null) => qdel(this);

    // tg: code/datums/components/splattercasting.dm:38
    [SignalHandler]
    public virtual void on_spell_projectile(mob_living_carbon source = null, datum_action_cooldown_spell spell = null,
        atom cast_on = null, obj_projectile to_fire = null)
    {
        if (Dm.eq(spell.school, SCHOOL_SANGUINE))
            return;
        playsound(source, Dm.resource("sound/effects/wounds/splatter.ogg"), 60, TRUE, -1);
        to_fire.color = "#ff7070";
        to_fire.name = I18n.T("blood-[]", to_fire.name);
        Waiting.NoSleep(to_fire.set_light(2, 2, LIGHT_COLOR_BLOOD_MAGIC, l_on: TRUE));
    }

    // tg: code/datums/components/splattercasting.dm:51
    [SignalHandler]
    public virtual object on_before_spell_cast(mob_living_carbon source = null, datum_action_cooldown_spell spell = null, atom cast_on = null)
    {
        var changed_spell = FALSE;
        if (!Dm.truthy(Dm.bitand(spell.spell_requirements, SPELL_REQUIRES_NO_ANTIMAGIC)))
        {
            spell.spell_requirements = Dm.num(Dm.bitor(spell.spell_requirements, SPELL_REQUIRES_NO_ANTIMAGIC));
            changed_spell = TRUE;
        }
        if (!Dm.truthy(Dm.bitand(spell.antimagic_flags, MAGIC_RESISTANCE_HOLY)))
        {
            spell.antimagic_flags = Dm.num(Dm.bitor(spell.antimagic_flags, MAGIC_RESISTANCE_HOLY));
            changed_spell = TRUE;
        }
        if (Dm.truthy(changed_spell) && !Dm.truthy(Waiting.NoSleep(spell.can_cast_spell(feedback: TRUE))))
            return SPELL_CANCEL_CAST;
        return null;
    }

    // tg: code/datums/components/splattercasting.dm:70
    [SignalHandler]
    public virtual void on_after_spell_cast(mob_living_carbon source = null, datum_action_cooldown_spell spell = null, atom cast_on = null)
    {
        if (Dm.eq(spell.school, SCHOOL_SANGUINE))
            return;

        var cooldown_remaining = Math.Max(spell.next_use_time - world.time, 0);
        var new_cooldown = cooldown_remaining / 10;
        var blood_cost = (cooldown_remaining - new_cooldown) * COOLDOWN_TO_BLOOD_RATIO;
        spell.StartCooldown(new_cooldown);
        source.adjust_blood_volume(-blood_cost);

        var cost_desc = blood_cost switch
        {
            >= 1 and <= 50 => I18n.T("trickle"),
            >= 51 and <= 100 => I18n.T("stream"),
            >= 101 and <= 200 => I18n.T("river"),
            >= 201 => I18n.T("torrent"),
            _ => null,
        };
        to_chat(source, span_danger(I18n.T("You feel a [] of your blood drained into the spell you just cast.", cost_desc)));
    }
}

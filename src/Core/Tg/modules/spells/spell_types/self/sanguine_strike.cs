// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/self/sanguine_strike.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/self/sanguine_strike.dm:8
public partial class datum_action_cooldown_spell_sanguine_strike : datum_action_cooldown_spell
{
    // DEVIATION(DV1018): port-only; each enchanted weapon's forces, and removing the action ends every enchantment.
    private readonly Dictionary<obj_item, (float OriginalForce, float BoostedForce)> enchantments = new();

    public override async DmTask Remove(mob removed_from = null)
    {
        foreach (var enchanted in new List<obj_item>(enchantments.Keys))
            end_enchantment(enchanted);
        await base.Remove(removed_from);
    }

    // tg: code/modules/spells/spell_types/self/sanguine_strike.dm:25
    public override DmTask<object> is_valid_target(atom cast_on = null) =>
        DmTask<object>.FromResult(isliving(cast_on) ? TRUE : FALSE);

    // tg: code/modules/spells/spell_types/self/sanguine_strike.dm:28
    public override async DmTask<object> can_cast_spell(float? feedback = null)
    {
        feedback ??= TRUE;
        var to_enchant = (owner?.get_active_held_item() ?? owner?.get_inactive_held_item()) as obj_item;
        if (to_enchant == null)
        {
            if (Dm.truthy(feedback))
                to_chat(owner, span_warning(I18n.T("You need to hold something to empower it!")));
            return FALSE;
        }
        if (!Dm.truthy(to_enchant.force))
        {
            if (Dm.truthy(feedback))
                to_chat(owner, span_warning(I18n.T("[] is too weak to empower! Find something that'll hurt someone!", to_enchant)));
            return FALSE;
        }
        return await base.can_cast_spell(feedback);
    }

    // tg: code/modules/spells/spell_types/self/sanguine_strike.dm:40
    public override async DmTask<object> cast(atom cast_on = null)
    {
        var result = await base.cast(cast_on);
        var caster = cast_on as mob_living;
        var to_enchant = (caster?.get_active_held_item() ?? caster?.get_inactive_held_item()) as obj_item;
        if (to_enchant == null)
            return result;
        to_chat(caster, span_notice(I18n.T("[] begins to glow red...", to_enchant)));
        await apply_enchantment(to_enchant);
        StartCooldown(INFINITY);
        return result;
    }

    // tg: code/modules/spells/spell_types/self/sanguine_strike.dm:52
    public virtual async DmTask apply_enchantment(obj_item enchanted = null)
    {
        original_force = enchanted.force;
        var was_enchanted = enchantments.TryGetValue(enchanted, out var previous);
        if (was_enchanted)
            enchanted.RemoveElement(typeof(datum_element_lifesteal), previous.BoostedForce, REF(this));
        enchanted.add_filter("sanguine_strike", 2, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", "#c41515"), Dm.kv("size", 2)));
        var enchanted_force = enchanted.force = Math.Min(enchanted.force * 2, enchanted.force + 20);
        // DEVIATION(DV1018): Record each weapon's boosted attachment amount and isolate this spell's lifesteal grant.
        enchantments[enchanted] = (was_enchanted ? previous.OriginalForce : original_force, enchanted_force);
        await enchanted.AddElement(typeof(datum_element_lifesteal), enchanted_force, REF(this));
        if (!was_enchanted)
        {
            RegisterSignal(enchanted, COMSIG_ITEM_AFTERATTACK, nameof(on_enchanted_afterattack));
            RegisterSignal(enchanted, COMSIG_ITEM_DROPPED, nameof(on_dropped));
        }
    }

    // tg: code/modules/spells/spell_types/self/sanguine_strike.dm:61
    [SignalHandler]
    public virtual void on_enchanted_afterattack(obj_item enchanted = null, atom target = null, mob user = null, DmList modifiers = null)
    {
        end_enchantment(enchanted);
        if (target is not mob_living living_target || Dm.num(living_target.get_blood_volume()) < BLOOD_VOLUME_SURVIVE)
            return;

        playsound(target, Dm.resource("sound/effects/wounds/crackandbleed.ogg"), 100);
        playsound(target, Dm.resource("sound/effects/magic/charge.ogg"), 100);
        var attack_direction = get_dir(user, living_target);
        if (living_target is mob_living_carbon carbon_target)
            Waiting.NoSleep(carbon_target.spray_blood(attack_direction, 3));
        living_target.adjust_blood_volume(-50);
        (user as mob_living)?.adjust_blood_volume(50);
    }

    // tg: code/modules/spells/spell_types/self/sanguine_strike.dm:82
    [SignalHandler]
    public virtual void on_dropped(obj_item enchanted = null, mob dropper = null)
    {
        to_chat(dropper, span_notice(I18n.T("[] seems to lose its red glow.", enchanted)));
        end_enchantment(enchanted);
    }

    // tg: code/modules/spells/spell_types/self/sanguine_strike.dm:88
    public virtual void end_enchantment(obj_item enchanted = null)
    {
        if (enchanted == null || !enchantments.Remove(enchanted, out var enchantment))
            return;
        UnregisterSignal(enchanted, Dm.list(COMSIG_ITEM_AFTERATTACK, COMSIG_ITEM_DROPPED));
        StartCooldown();
        enchanted.remove_filter("sanguine_strike");
        enchanted.force = enchantment.OriginalForce;
        enchanted.RemoveElement(typeof(datum_element_lifesteal), enchantment.BoostedForce, REF(this));
    }
}

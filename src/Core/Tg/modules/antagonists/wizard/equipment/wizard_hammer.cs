// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/wizard_hammer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/wizard_hammer.dm:2
public partial class obj_item_singularityhammer : obj_item
{
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_kneejerk)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_two_handed), Dm.named("force_multiplier", 4),
            Dm.named("icon_wielded", Dm.text("[]1", base_icon_state))));
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_hammer.dm:41
    public override DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("[]0", base_icon_state);
        return base.update_icon_state(__extra);
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_hammer.dm:45
    public virtual async DmTask vortex(turf pull, mob wielder)
    {
        foreach (var movable in Dm.each<atom_movable>(orange(5, pull)))
        {
            if (movable == wielder)
                continue;
            if (movable is mob_living affected)
            {
                if (Dm.truthy(affected.mob_negates_gravity()))
                    continue;
                await affected.Paralyze(20);
            }
            if (Dm.truthy(movable.anchored) || isobserver(movable))
                continue;
            for (int step = 0; step < 3; step++)
                await step_towards(movable, pull);
        }
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_hammer.dm:62
    public override async DmTask afterattack(atom target = null, mob user = null, DmList modifiers = null, DmList attack_modifiers = null)
    {
        if (!HAS_TRAIT(this, TRAIT_WIELDED) || !Dm.truthy(charged))
            return;
        charged = FALSE;
        if (target is mob_living victim && !QDELETED(target))
            await victim.take_bodypart_damage(20, 0);
        playsound(user, Dm.resource("sound/items/weapons/marauder.ogg"), 50, TRUE);
        await vortex(get_turf(target) as turf, user);
        _addtimer(Dm.@new<datum_callback>(this, nameof(recharge)), 100);
    }

    [DmCallable]
    public virtual void recharge() => charged = TRUE;
}

// tg: code/modules/antagonists/wizard/equipment/wizard_hammer.dm:77
public partial class obj_item_mjollnir : obj_item
{
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_two_handed), Dm.named("force_multiplier", 5),
            Dm.named("icon_wielded", Dm.text("[]1", base_icon_state)), Dm.named("attacksound", SFX_SPARKS)));
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_hammer.dm:103
    public override DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("[]0", base_icon_state);
        return base.update_icon_state(__extra);
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_hammer.dm:107
    public virtual async DmTask yeet_shock(mob_living target)
    {
        await target.Stun(15);
        await target.Knockdown(100);
        var lightning = Dm.@new<datum_effect_system_basic_lightning_spread>(target.loc, 5, TRUE);
        await lightning.start();
        target.visible_message(span_danger(I18n.T("[] is shocked by []!", target.name, this)),
            span_userdanger(I18n.T("You feel a powerful shock course through your body sending you flying!")),
            span_hear(I18n.T("You hear a heavy electrical crack!")));
        await target.throw_at(get_edge_target_turf(target, get_dir(this, get_step_away(target, this))) as atom, 200, 4);
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_hammer.dm:118
    public override async DmTask afterattack(atom target = null, mob user = null, DmList modifiers = null, DmList attack_modifiers = null)
    {
        if (!QDELETED(target) && HAS_TRAIT(this, TRAIT_WIELDED) && target is mob_living living)
            await yeet_shock(living);
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_hammer.dm:124
    public override object throw_impact(atom hit_atom = null, datum_thrownthing throwingdatum = null, params object[] __extra)
    {
        var result = base.throw_impact(hit_atom, throwingdatum, __extra);
        if (!Dm.truthy(result) && !QDELETED(hit_atom) && hit_atom is mob_living living)
            Waiting.Detach(yeet_shock(living));
        return result;
    }
}

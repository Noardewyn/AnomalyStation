// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/bugkiller_reagent.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the pest killer's element (the bug spray and the insecticide hurt and kill bugs) and the death it gives them.
// The var blocks are generated.

/// Simple element to be applied to reagents
/// When those reagents are exposed to mobs with the bug biotype, causes toxins damage
/// If this delivers the killing blow on a non-humanoid mob, it applies a special status effect that does a funny animation
// tg: code/datums/elements/bugkiller_reagent.dm:4
public partial class datum_element_bugkiller_reagent : datum_element
{
    // tg: code/datums/elements/bugkiller_reagent.dm:6
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);
        if (!istype(target, typeof(datum_reagent)))
            return dot;

        RegisterSignal(target, COMSIG_REAGENT_EXPOSE_MOB, nameof(on_expose));
        return dot;
    }

    // tg: code/datums/elements/bugkiller_reagent.dm:13
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        UnregisterSignal(source, COMSIG_REAGENT_EXPOSE_MOB);
        return dot;
    }

    // tg: code/datums/elements/bugkiller_reagent.dm:17
    [SignalHandler]
    public virtual void on_expose(datum_reagent source = null, mob_living exposed_mob = null, object methods = null, object reac_volume = null, object show_message = null, object touch_protection = null)
    {
        methods ??= TOUCH;
        touch_protection ??= 0;

        if (exposed_mob.stat == DEAD)
            return;
        if (!Dm.truthy(Dm.bitand(exposed_mob.mob_biotypes, MOB_BUG)))
            return;

        // capping damage so splashing a beaker on a moth is not an instant crit
        float damage = Dm.num(Dm.min(round(Dm.num(reac_volume) * (1 - Dm.num(touch_protection)), 0.1f), 20));
        if (damage < 1)
            return;

        if (!Dm.truthy(Dm.bitand(exposed_mob.mob_biotypes, MOB_HUMANOID)) && Dm.num(exposed_mob.health) <= damage)
        {
            // no-ops if they are already in the process of dying
            Waiting.NoSleep(exposed_mob.apply_status_effect(typeof(datum_status_effect_bugkiller_death)));
            return;
        }

        if (Dm.truthy(Waiting.NoSleep(exposed_mob.apply_damage(damage, TOX))) && damage >= 6)
            // yes i know it's not burn damage. the burning is on the inside.
            to_chat(exposed_mob, span_danger(I18n.T("You feel a burning sensation.")));
    }
}

/// If bugkiller delivers a lethal dosage, applies this effect which does a funny animation THEN kills 'em
/// Also makes it so simplemobs / basicmobs no longer delete when they die (if they do)
// tg: code/datums/elements/bugkiller_reagent.dm:49
public partial class datum_status_effect_bugkiller_death : datum_status_effect
{
    // tg: code/datums/elements/bugkiller_reagent.dm:55
    [DmParams("new_other", "duration")]
    public override async DmTask<object> on_creation(mob_living new_owner = null, params object[] __extra)
    {
        object duration_arg = Dm.arg(__extra, 0) ?? 4 * SECONDS;
        this.duration = Dm.num(duration_arg);
        this.spasm_loops = ROUND_UP(Dm.num(duration_arg) / 0.8f); // one spasm ~= 0.8 deciseconds (yes deciseconds)
        return await base.on_creation(new_owner, __extra);
    }

    // tg: code/datums/elements/bugkiller_reagent.dm:60
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        if (owner.stat == DEAD)
            return FALSE;
        playsound(owner, Dm.resource("sound/mobs/humanoids/human/scream/malescream_1.ogg"), 25, TRUE, extrarange: SILENCED_SOUND_EXTRARANGE, frequency: 5);
        to_chat(owner, span_userdanger(I18n.T("The world begins to go dark...")));
        owner.spasm_animation(spasm_loops);
        await owner.adjust_eye_blur(duration);
        return TRUE;
    }

    // tg: code/datums/elements/bugkiller_reagent.dm:69
    public override async DmTask<object> on_remove()
    {
        if (owner.stat == DEAD || QDELETED(owner))
            return null;

        ADD_TRAIT(owner, TRAIT_BUGKILLER_DEATH, REF(this));

        if (isbasicmob(owner))
        {
            mob_living_basic basic_owner = (mob_living_basic)owner;
            basic_owner.basic_mob_flags = Dm.bitand(basic_owner.basic_mob_flags, Dm.bitnot(DEL_ON_DEATH));
            basic_owner.basic_mob_flags = Dm.bitor(basic_owner.basic_mob_flags, FLIP_ON_DEATH);
        }

        if (isanimal(owner))
        {
            mob_living_simple_animal simple_owner = (mob_living_simple_animal)owner;
            simple_owner.del_on_death = FALSE;
            simple_owner.flip_on_death = TRUE;
        }

        owner.investigate_log("died to being sprayed with bugkiller.", INVESTIGATE_DEATHS);
        await owner.death();
        return null;
    }
}

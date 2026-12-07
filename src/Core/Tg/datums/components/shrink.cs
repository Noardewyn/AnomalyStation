// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/shrink.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/datums/components/shrink.dm:1
public partial class datum_component_shrink : datum_component
{
    [DmParams("shrink_time")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        if (parent is not atom affected)
            return COMPONENT_INCOMPATIBLE;
        affected.transform = Dm.matrix(affected.transform).Scale(0.5f, 0.5f);
        olddens = affected.density;
        oldopac = affected.opacity;
        await affected.set_opacity(FALSE);
        if (affected is mob_living living)
        {
            ADD_TRAIT(living, TRAIT_UNDENSE, SHRUNKEN_TRAIT);
            RegisterSignal(living, COMSIG_MOB_SAY, nameof(handle_shrunk_speech));
            await living.add_movespeed_modifier(typeof(datum_movespeed_modifier_shrink_ray));
            living.damage_resistance -= 100;
            if (living is mob_living_carbon carbon)
            {
                await carbon.unequip_everything();
                carbon.visible_message(span_warning(I18n.T("[]'s belongings fall off of [] as [] shrink down!", carbon, carbon.p_them(), carbon.p_they())),
                    span_userdanger(I18n.T("Your belongings fall away as everything grows bigger!")));
            }
            if (living.GetComponent(typeof(datum_component_squashable)) == null)
                newsquash = await living.AddComponent(typeof(datum_component_squashable), Dm.named("squash_chance", 75),
                    Dm.named("squash_damage", 10), Dm.named("squash_flags", SQUASHED_ALWAYS_IF_DEAD | SQUASHED_DONT_SQUASH_IN_CONTENTS)) as datum_component_squashable;
        }
        else
            affected.set_density(FALSE);
        affected.visible_message(span_warning(I18n.T("[] shrinks down to a tiny size!", affected)), span_userdanger(I18n.T("Everything grows bigger!")));
        var time = Dm.num(Dm.arg(__extra, 0));
        if (time >= 0)
            _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), time > GC_FILTER_QUEUE ? (object)WEAKREF(this) : this), time);
        return null;
    }

    // tg: code/datums/components/shrink.dm:42
    [SignalHandler]
    public virtual void handle_shrunk_speech(mob_living little_guy, DmList speech_args)
    {
        var spans = speech_args[SPEECH_SPANS] as DmList;
        Dm.combine(ref spans, SPAN_SMALL_VOICE);
        speech_args[SPEECH_SPANS] = spans;
    }

    // tg: code/datums/components/shrink.dm:46
    public override object Destroy(float? force = null)
    {
        if (newsquash != null)
            qdel(newsquash);
        if (parent is atom affected)
        {
            affected.transform = Dm.matrix(affected.transform).Scale(2, 2);
            Waiting.NoSleep(affected.set_opacity(oldopac));
            if (affected is mob_living living)
            {
                living.remove_movespeed_modifier(typeof(datum_movespeed_modifier_shrink_ray));
                REMOVE_TRAIT(living, TRAIT_UNDENSE, SHRUNKEN_TRAIT);
                UnregisterSignal(living, COMSIG_MOB_SAY);
                living.damage_resistance += 100;
            }
            else
                affected.set_density(olddens);
        }
        return base.Destroy(force);
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/body_purist.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/body_purist.dm:1
public partial class datum_quirk_body_purist : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/body_purist.dm:13
    public override async DmTask add(client client_source = null)
    {
        await check_cybernetics();
        RegisterSignal(quirk_holder, COMSIG_CARBON_GAIN_ORGAN, nameof(on_organ_gain));
        RegisterSignal(quirk_holder, COMSIG_CARBON_LOSE_ORGAN, nameof(on_organ_lose));
        RegisterSignal(quirk_holder, COMSIG_CARBON_ATTACH_LIMB, nameof(on_limb_gain));
        RegisterSignal(quirk_holder, COMSIG_CARBON_REMOVE_LIMB, nameof(on_limb_lose));
    }

    // tg: code/datums/quirks/negative_quirks/body_purist.dm:20
    public override DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, Dm.list(
            COMSIG_CARBON_GAIN_ORGAN,
            COMSIG_CARBON_LOSE_ORGAN,
            COMSIG_CARBON_ATTACH_LIMB,
            COMSIG_CARBON_REMOVE_LIMB));
        quirk_holder.clear_mood_event("body_purist");
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/body_purist.dm:29
    public virtual async DmTask check_cybernetics()
    {
        var owner = quirk_holder as mob_living_carbon;
        if (owner == null)
            return;
        foreach (obj_item_bodypart limb in Dm.each(owner.get_bodyparts()))
        {
            if (Dm.truthy(IS_ROBOTIC_LIMB(limb)))
                cybernetics_level++;
        }
        foreach (obj_item_organ organ in Dm.each(owner.organs))
        {
            if (Dm.truthy(IS_ROBOTIC_ORGAN(organ)) && !Dm.truthy(Dm.bitand(organ.organ_flags, ORGAN_HIDDEN)))
                cybernetics_level++;
        }
        await update_mood();
    }

    // tg: code/datums/quirks/negative_quirks/body_purist.dm:41
    public virtual async DmTask update_mood()
    {
        quirk_holder.clear_mood_event("body_purist");
        if (cybernetics_level != 0)
            await quirk_holder.add_mood_event("body_purist", typeof(datum_mood_event_body_purist), -cybernetics_level * 10);
    }

    // tg: code/datums/quirks/negative_quirks/body_purist.dm:46
    [SignalHandler]
    public virtual void on_organ_gain(datum source = null, obj_item_organ new_organ = null, object special = null)
    {
        if (Dm.truthy(IS_ROBOTIC_ORGAN(new_organ)) && !Dm.truthy(Dm.bitand(new_organ.organ_flags, ORGAN_HIDDEN))) //why the fuck are there 2 of them
        {
            cybernetics_level++;
            Waiting.NoSleep(update_mood());
        }
    }

    // tg: code/datums/quirks/negative_quirks/body_purist.dm:52
    [SignalHandler]
    public virtual void on_organ_lose(datum source = null, obj_item_organ old_organ = null, object special = null)
    {
        if (Dm.truthy(IS_ROBOTIC_ORGAN(old_organ)) && !Dm.truthy(Dm.bitand(old_organ.organ_flags, ORGAN_HIDDEN)))
        {
            cybernetics_level--;
            Waiting.NoSleep(update_mood());
        }
    }

    // tg: code/datums/quirks/negative_quirks/body_purist.dm:58
    [SignalHandler]
    public virtual void on_limb_gain(datum source = null, obj_item_bodypart new_limb = null, object special = null)
    {
        if (Dm.truthy(IS_ROBOTIC_LIMB(new_limb)))
        {
            cybernetics_level++;
            Waiting.NoSleep(update_mood());
        }
    }

    // tg: code/datums/quirks/negative_quirks/body_purist.dm:64
    [SignalHandler]
    public virtual void on_limb_lose(datum source = null, obj_item_bodypart old_limb = null, object special = null, object dismembered = null)
    {
        if (Dm.truthy(IS_ROBOTIC_LIMB(old_limb)))
        {
            cybernetics_level--;
            Waiting.NoSleep(update_mood());
        }
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/photophobia.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/photophobia.dm:3
public partial class datum_quirk_photophobia : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/photophobia.dm:1  #define MOOD_CATEGORY_PHOTOPHOBIA "photophobia"
    private const string MOOD_CATEGORY_PHOTOPHOBIA = "photophobia";

    // tg: code/datums/quirks/negative_quirks/photophobia.dm:20
    public override DmTask add(client client_source = null)
    {
        RegisterSignal(quirk_holder, COMSIG_CARBON_GAIN_ORGAN, nameof(check_eyes));
        RegisterSignal(quirk_holder, COMSIG_CARBON_LOSE_ORGAN, nameof(restore_eyes));
        RegisterSignal(quirk_holder, COMSIG_MOVABLE_MOVED, nameof(on_holder_moved));
        update_eyes(quirk_holder.get_organ_slot(ORGAN_SLOT_EYES) as obj_item_organ_eyes);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/photophobia.dm:26
    public override DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, Dm.list(
            COMSIG_CARBON_GAIN_ORGAN,
            COMSIG_CARBON_LOSE_ORGAN,
            COMSIG_MOVABLE_MOVED));
        quirk_holder.clear_mood_event(MOOD_CATEGORY_PHOTOPHOBIA);
        if (quirk_holder.get_organ_slot(ORGAN_SLOT_EYES) is obj_item_organ_eyes normal_eyes)
            normal_eyes.flash_protect = Dm.initial(normal_eyes, (obj_item_organ_eyes p) => p.flash_protect);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/photophobia.dm:36
    [SignalHandler]
    public virtual void check_eyes(datum source = null, obj_item_organ sensitive_eyes = null)
    {
        if (sensitive_eyes is not obj_item_organ_eyes eyes)
            return;
        update_eyes(eyes);
    }

    // tg: code/datums/quirks/negative_quirks/photophobia.dm:42
    public virtual void update_eyes(obj_item_organ_eyes target_eyes = null)
    {
        if (target_eyes == null)
            return;
        target_eyes.flash_protect = max(target_eyes.flash_protect - 1, FLASH_PROTECTION_HYPER_SENSITIVE);
    }

    // tg: code/datums/quirks/negative_quirks/photophobia.dm:47
    [SignalHandler]
    public virtual void restore_eyes(datum source = null, obj_item_organ normal_eyes = null)
    {
        if (normal_eyes is not obj_item_organ_eyes eyes)
            return;
        eyes.flash_protect = Dm.initial(eyes, (obj_item_organ_eyes p) => p.flash_protect);
    }

    // tg: code/datums/quirks/negative_quirks/photophobia.dm:53
    [SignalHandler]
    public virtual void on_holder_moved(mob_living source = null, atom old_loc = null, object dir = null, object forced = null)
    {
        if (IS_UNCONSCIOUS(quirk_holder) || HAS_TRAIT(quirk_holder, TRAIT_FEARLESS))
            return;

        var human_holder = quirk_holder as mob_living_carbon_human;
        if (Dm.truthy(Dm.bitand(human_holder.sight, SEE_TURFS)))
            return;

        var holder_turf = get_turf(quirk_holder) as turf;
        float eye_protection = Dm.num(quirk_holder.get_eye_protection());
        if (Dm.truthy(holder_turf.check_lumcount_below(LIGHTING_TILE_IS_DARK)) || eye_protection >= FLASH_PROTECTION_NONE)
        {
            quirk_holder.clear_mood_event(MOOD_CATEGORY_PHOTOPHOBIA);
            return;
        }
        Waiting.NoSleep(quirk_holder.add_mood_event(MOOD_CATEGORY_PHOTOPHOBIA, typeof(datum_mood_event_photophobia)));
    }
}

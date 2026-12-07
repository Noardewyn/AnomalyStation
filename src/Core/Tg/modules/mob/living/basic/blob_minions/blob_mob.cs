// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/blob_minions/blob_mob.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/mob/living/basic/blob_minions/blob_mob.dm:29
public partial class mob_living_basic_blob_minion : mob_living_basic
{
    // tg: code/modules/mob/living/basic/blob_minions/blob_mob.dm:29
    [DmParams("loc", "blob_borne")]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        if (Dm.truthy(Dm.arg(__extra, 1)))
            pass_flags = PASSBLOB;
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_mob.dm:34
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        add_traits(Dm.list(TRAIT_BLOB_ALLY, TRAIT_MUTE), INNATE_TRAIT);
        Waiting.NoSleep(AddComponent(typeof(datum_component_blob_minion), null, Dm.@new<datum_callback>(this, nameof(on_strain_updated)), death_cloud_size));
        if (Dm.truthy(loot))
        {
            if (loot is DmList drops)
                loot = string_list(drops);
            Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), loot));
        }
        return dot;
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_mob.dm:45
    public virtual void on_strain_updated(mob_eye_blob overmind = null, datum_blobstrain new_strain = null)
    {
        if (new_strain != null)
            icon_state = Dm.str(base_icon_state);
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_mob.dm:51
    public virtual void link_to_factory(obj_structure_blob_special_factory factory) =>
        RegisterSignal(factory, COMSIG_QDELETING, nameof(on_factory_destroyed));

    // tg: code/modules/mob/living/basic/blob_minions/blob_mob.dm:55
    [SignalHandler]
    public virtual void on_factory_destroyed() => to_chat(this, span_userdanger(I18n.T("Your factory was destroyed! You feel yourself dying!")));
}

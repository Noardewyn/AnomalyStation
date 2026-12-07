// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/blob_minions/blob_zombie.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:32
public partial class mob_living_basic_blob_minion_zombie : mob_living_basic_blob_minion
{
    // tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:32
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        ADD_TRAIT(this, TRAIT_PERMANENTLY_MORTAL, INNATE_TRAIT);
        Waiting.NoSleep(AddElement(typeof(datum_element_swabable), CELL_LINE_TABLE_BLOBSPORE, CELL_VIRUS_TABLE_GENERIC_MOB, 1, 5));
        return dot;
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:37
    public override async DmTask<object> death(object gibbed = null, params object[] __extra)
    {
        if (corpse != null)
            await corpse.forceMove(loc as atom);
        return await base.death(gibbed, __extra);
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:41
    public override async DmTask<object> Exited(atom_movable gone = null, object direction = null)
    {
        object dot = await base.Exited(gone, direction);
        if (gone == corpse)
        {
            corpse = null;
            await death();
        }
        return dot;
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:48
    public override object Destroy(float? force = null)
    {
        qdel(corpse);
        corpse = null;
        return base.Destroy(force);
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:52
    public override void on_factory_destroyed()
    {
        base.on_factory_destroyed();
        Waiting.Detach(death());
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:56
    public override void on_strain_updated(mob_eye_blob overmind = null, datum_blobstrain new_strain = null)
    {
        base.on_strain_updated(overmind, new_strain);
        update_appearance();
        color = Dm.initial(this, (mob m) => m.color);
        if (blob_head_overlay != null)
        {
            blob_head_overlay.icon_state = "blob_head";
            blob_head_overlay.color = new_strain?.color ?? COLOR_WHITE;
        }
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:63
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        var overlays = (DmList)await base.update_overlays(__extra);
        blob_head_overlay ??= mutable_appearance(Dm.resource("icons/mob/nonhuman-player/blob.dmi"), "blob_head_independent") as mutable_appearance;
        overlays.Add(blob_head_overlay);
        return overlays;
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:70
    public virtual async DmTask consume_corpse(mob_living_carbon_human new_corpse)
    {
        if (new_corpse.wear_suit != null)
        {
            maxHealth += Dm.num(new_corpse.get_armor_rating(MELEE));
            health = maxHealth;
        }
        new_corpse.set_facial_hairstyle("Shaved", update: FALSE);
        new_corpse.set_hairstyle("Bald", update: TRUE);
        await new_corpse.forceMove(this);
        corpse = new_corpse;
        copy_overlays(corpse, TRUE);
        update_appearance(UPDATE_ICON);
        RegisterSignal(corpse, COMSIG_LIVING_REVIVE, nameof(on_corpse_revived));
    }

    // tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:83
    [SignalHandler]
    public void on_corpse_revived()
    {
        visible_message(span_boldwarning(I18n.T("[] bursts from the inside!", this)));
        Waiting.Detach(death());
    }
}

// tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:90
public partial class mob_living_basic_blob_minion_zombie_controlled : mob_living_basic_blob_minion_zombie
{
    // tg: code/modules/mob/living/basic/blob_minions/blob_zombie.dm:91
    public override async DmTask consume_corpse(mob_living_carbon_human new_corpse)
    {
        await base.consume_corpse(new_corpse);
        if (client == null && !Dm.eq(SSticker.current_state, GAME_STATE_FINISHED))
            await AddComponent(typeof(datum_component_ghost_direct_control), ROLE_BLOB_INFECTION, null, null, TRUE, null, null, null, POLL_IGNORE_BLOB);
    }
}

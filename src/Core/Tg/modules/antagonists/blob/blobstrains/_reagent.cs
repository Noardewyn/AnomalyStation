// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/blobstrains/_reagent.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the reagent strain base (its reagent made in New, the blob's attack that exposes a mob to it, the blobbernaut's
// attack and the spore's death cloud) and the blob reagent base (its description and the reaction volume a blob attack uses).
// The var blocks are generated (D111).

// tg: code/modules/antagonists/blob/blobstrains/_reagent.dm:1
public partial class datum_blobstrain_reagent : datum_blobstrain // Blobs that mess with reagents, all "legacy" ones // what do you mean "legacy" you never added an alternative
{
    // tg: code/modules/antagonists/blob/blobstrains/_reagent.dm:4
    [DmParams("new_overmind")]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        reagent = await Dm.new_async(reagent as Type);
    }

    // tg: code/modules/antagonists/blob/blobstrains/_reagent.dm:9
    [DmParams("L")]
    public override async DmTask attack_living(mob_living L = null, DmList nearby_blobs = null)
    {
        float mob_protection = Dm.num(L.getarmor(null, BIO)) * 0.01f;
        await ((datum_reagent)reagent).expose_mob(L, VAPOR, BLOB_REAGENTATK_VOL, TRUE, mob_protection, overmind);
        send_message(L);
    }

    // tg: code/modules/antagonists/blob/blobstrains/_reagent.dm:14
    [SignalHandler]
    public override void blobbernaut_attack(mob_living blobbernaut = null, atom victim = null)
    {
        base.blobbernaut_attack(blobbernaut, victim);
        if (!isliving(victim))
            return;

        mob_living living_victim = victim as mob_living;
        float mob_protection = Dm.num(living_victim.getarmor(null, BIO)) * 0.01f;
        Waiting.NoSleep(((datum_reagent)reagent).expose_mob(living_victim, VAPOR, BLOBMOB_BLOBBERNAUT_REAGENTATK_VOL + blobbernaut_reagentatk_bonus, FALSE, mob_protection, overmind)); //this will do between 10 and 20 damage(reduced by mob protection), depending on chemical, plus 4 from base brute damage.
    }

    // tg: code/modules/antagonists/blob/blobstrains/_reagent.dm:23
    public override async DmTask on_sporedeath(mob_living dead_minion = null, object death_cloud_size = null)
    {
        await do_chem_smoke(range: Dm.num(death_cloud_size), holder: dead_minion, location: get_turf(dead_minion), reagent_type: ((datum)reagent).type, reagent_volume: BLOBMOB_CLOUD_REAGENT_VOLUME, smoke_type: typeof(datum_effect_system_fluid_spread_smoke_chem_medium));
        playsound(dead_minion, Dm.resource("sound/mobs/non-humanoids/blobmob/blob_spore_burst.ogg"), vol: 100, vary: TRUE);
    }
}

// These can only be applied by blobs. They are what (reagent) blobs are made out of.
// tg: code/modules/antagonists/blob/blobstrains/_reagent.dm:28
public partial class datum_reagent_blob : datum_reagent
{
    // tg: code/modules/antagonists/blob/blobstrains/_reagent.dm:34
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);

        if (Dm.eq(name, "Unknown"))
            description = I18n.T("shouldn't exist and you should adminhelp immediately.");
        else if (Dm.eq(description, ""))
            description = I18n.T("[] is the reagent created by that type of blob.", name);
    }

    /// Used by blob reagents to calculate the reaction volume they should use when exposing mobs.
    // tg: code/modules/antagonists/blob/blobstrains/_reagent.dm:43
    public virtual object return_mob_expose_reac_volume(mob_living exposed_mob = null, float? methods = null, object reac_volume = null, object show_message = null, object touch_protection = null, mob_eye_blob overmind = null)
    {
        methods ??= TOUCH;
        if (exposed_mob.stat == DEAD || HAS_TRAIT(exposed_mob, TRAIT_BLOB_ALLY))
            return 0; //the dead, and blob mobs, don't cause reactions
        return round(Dm.num(reac_volume) * min(1.5f - Dm.num(touch_protection), 1), 0.1f); //full touch protection means 50% volume, any prot below 0.5 means 100% volume.
    }

    /// Exists to earmark the new overmind arg used by blob reagents.
    // tg: code/modules/antagonists/blob/blobstrains/_reagent.dm:49
    [DmParams("exposed_mob", "methods", "reac_volume", "show_message", "touch_protection", "overmind")]
    public override async DmTask expose_mob(mob_living exposed_mob = null, float? methods = null, object reac_volume = null, float? show_message = null, float? touch_protection = null, params object[] __extra)
    {
        mob_eye_blob overmind = Dm.arg<mob_eye_blob>(__extra, 0);
        methods ??= TOUCH;
        reac_volume = return_mob_expose_reac_volume(exposed_mob, methods, reac_volume, show_message, touch_protection, overmind);
        // DM: a blob's reagent has no holder, so tg's base proc raises at holder.chem_temp (reagents.dm:140) when the vapour would
        // soak into a mob with reagents; that runtime ends only the base proc, and the strain's damage after this call still lands.
        try { await base.expose_mob(exposed_mob, methods, reac_volume, show_message, touch_protection, Dm.forward(__extra, overmind)); }
        catch (Exception e) { World.Current.ReportRuntime(e); } // DEVIATION(DV928): DM ends only the failing proc
    }
}

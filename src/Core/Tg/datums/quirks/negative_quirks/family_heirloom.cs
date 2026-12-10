// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/family_heirloom.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/family_heirloom.dm:1
public partial class datum_quirk_item_quirk_family_heirloom : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/family_heirloom.dm:13
    public override async DmTask add_unique(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        object heirloom_type = null;

        // The quirk holder's species - we have a 50% chance, if we have a species with a set heirloom, to choose a species heirloom.
        var holder_species = human_holder.dna?.species as datum_species;
        if (holder_species != null && Dm.truthy(LAZYLEN(holder_species.family_heirlooms)) && prob(50))
            heirloom_type = pick(holder_species.family_heirlooms);
        else
        {
            // Our quirk holder's job
            datum_job holder_job = human_holder.last_mind?.assigned_role;
            if (holder_job != null && Dm.truthy(LAZYLEN(holder_job.family_heirlooms)))
                heirloom_type = pick(holder_job.family_heirlooms);
        }

        // If we didn't find an heirloom somehow, throw them a generic one
        if (heirloom_type == null)
            heirloom_type = pick(typeof(obj_item_toy_cards_deck), typeof(obj_item_lighter), typeof(obj_item_dice_d20));

        var new_heirloom = Dm.@new((System.Type)heirloom_type, get_turf(human_holder)) as obj;
        heirloom = WEAKREF(new_heirloom) as datum_weakref;

        await give_item_to_holder(
            new_heirloom,
            Dm.list(
                LOCATION_LPOCKET,
                LOCATION_RPOCKET,
                LOCATION_BACKPACK,
                LOCATION_HANDS),
            flavour_text: I18n.T("This is a precious family heirloom, passed down from generation to generation. Keep it safe!"),
            notify_player: TRUE);
    }

    // tg: code/datums/quirks/negative_quirks/family_heirloom.dm:44
    public override async DmTask post_add()
    {
        var names = splittext(quirk_holder.real_name, " ") as DmList;
        object family_name = names[names.len];

        var family_heirloom = heirloom?.resolve() as obj;
        if (family_heirloom == null)
        {
            to_chat(quirk_holder, span_boldnotice(I18n.T("A wave of existential dread runs over you as you realize your precious family heirloom is missing. Perhaps the Gods will show mercy on your cursed soul?")));
            return;
        }
        await family_heirloom.AddComponent(typeof(datum_component_heirloom), quirk_holder.mind, family_name);
        quirk_holder.add_mob_memory(typeof(datum_memory_key_quirk_heirloom), Dm.named("protagonist", quirk_holder), Dm.named("heirloom_name", Dm.initial(family_heirloom, (obj o) => o.name)));

        await base.post_add();
    }

    // tg: code/datums/quirks/negative_quirks/family_heirloom.dm:57
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        var family_heirloom = heirloom?.resolve() as obj;

        if (family_heirloom != null && Dm.truthy(quirk_holder.contains(family_heirloom)))
        {
            quirk_holder.clear_mood_event("family_heirloom_missing");
            Waiting.NoSleep(quirk_holder.add_mood_event("family_heirloom", typeof(datum_mood_event_family_heirloom)));
        }
        else
        {
            quirk_holder.clear_mood_event("family_heirloom");
            Waiting.NoSleep(quirk_holder.add_mood_event("family_heirloom_missing", typeof(datum_mood_event_family_heirloom_missing)));
        }
        return null;
    }

    // tg: code/datums/quirks/negative_quirks/family_heirloom.dm:68
    public override DmTask remove(params object[] __extra)
    {
        quirk_holder.clear_mood_event("family_heirloom_missing");
        quirk_holder.clear_mood_event("family_heirloom");
        return DmTask.CompletedTask;
    }
}

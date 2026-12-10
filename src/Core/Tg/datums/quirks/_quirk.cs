// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/_quirk.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

//every quirk in this folder should be coded around being applied on spawn
//these are NOT "mob quirks" like GOTTAGOFAST, but exist as a medium to apply them and other different effects
// tg: code/datums/quirks/_quirk.dm:3
[DmPath("/datum/quirk")]
public partial class datum_quirk : datum
{
    /// The name of the quirk
    // tg: code/datums/quirks/_quirk.dm:6
    public string name = "Test Quirk";

    /// What the quirk is worth in preferences, zero = neutral / free
    // tg: code/datums/quirks/_quirk.dm:10 (null-used: rules 3.2 V4)
    public float? value = 0;

    // tg: code/datums/quirks/_quirk.dm:4
    public datum_quirk()
    {
        abstract_type = typeof(datum_quirk);
    }

    // tg: code/datums/quirks/_quirk.dm:46
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        foreach (object trait in Dm.each(no_process_traits))
            LAZYADD(ref process_update_signals, Dm.list(SIGNAL_ADDTRAIT(trait), SIGNAL_REMOVETRAIT(trait)));
    }

    // tg: code/datums/quirks/_quirk.dm:51
    public override object Destroy(float? force = null)
    {
        if (quirk_holder != null)
            Waiting.NoSleep(remove_from_current_holder());
        return base.Destroy(force);
    }

    /// Called when quirk_holder is qdeleting. Simply qdels this datum and lets Destroy() handle the rest.
    // tg: code/datums/quirks/_quirk.dm:57
    public virtual void on_holder_qdeleting(mob_living source = null, object force = null)
    {
        qdel(this);
    }

    /**
     * Adds the quirk to a new quirk_holder.
     *
     * Performs logic to make sure new_holder is a valid holder of this quirk.
     * Returns FALSEy if there was some kind of error. Returns TRUE otherwise.
     * Arguments:
     * * new_holder - The mob to add this quirk to.
     * * quirk_transfer - If this is being added to the holder as part of a quirk transfer. Quirks can use this to decide not to spawn new items or apply any other one-time effects.
     */
    // tg: code/datums/quirks/_quirk.dm:70
    public virtual async DmTask<object> add_to_holder(mob_living new_holder = null, float? quirk_transfer = null, client client_source = null, float? unique = null, float? announce = null)
    {
        quirk_transfer ??= FALSE;
        unique ??= TRUE;
        announce ??= TRUE;
        if (new_holder == null)
            throw Dm.CRASH("Quirk attempted to be added to null mob.", "code/datums/quirks/_quirk.dm", 72);

        if (Dm.truthy(Dm.bitand(quirk_flags, QUIRK_HUMAN_ONLY)) && !ishuman(new_holder))
            throw Dm.CRASH("Human only quirk attempted to be added to non-human mob.", "code/datums/quirks/_quirk.dm", 75);

        if (Dm.truthy(new_holder.has_quirk(type)))
            throw Dm.CRASH("Quirk attempted to be added to mob which already had this quirk.", "code/datums/quirks/_quirk.dm", 78);

        if (quirk_holder != null)
            throw Dm.CRASH("Attempted to add quirk to a holder when it already has a holder.", "code/datums/quirks/_quirk.dm", 81);

        quirk_holder = new_holder;
        LAZYADD(ref quirk_holder.quirks, this);
        // If we weren't passed a client source try to use a present one
        client_source ??= quirk_holder.client;

        if (Dm.truthy(mob_trait))
            ADD_TRAIT(quirk_holder, mob_trait, QUIRK_TRAIT);

        await add(client_source);

        if (Dm.truthy(Dm.bitand(quirk_flags, QUIRK_PROCESSES)))
        {
            if (maximum_process_stat != null)
                RegisterSignal(quirk_holder, COMSIG_MOB_STATCHANGE, nameof(on_stat_changed));
            if (Dm.truthy(process_update_signals))
                RegisterSignals(quirk_holder, process_update_signals, nameof(update_process));
            if (Dm.truthy(should_process()))
                START_PROCESSING(SSquirks, this);
        }

        if (!Dm.truthy(quirk_transfer))
        {
            if (Dm.truthy(gain_text) && Dm.truthy(announce))
                to_chat(quirk_holder, gain_text);
            if (Dm.truthy(unique))
                await add_unique(client_source);

            if (quirk_holder.client != null)
                await post_add();
            else
                RegisterSignal(quirk_holder, COMSIG_MOB_LOGIN, nameof(on_quirk_holder_first_login));
        }

        RegisterSignal(quirk_holder, COMSIG_QDELETING, nameof(on_holder_qdeleting));

        return TRUE;
    }

    /// Removes the quirk from the current quirk_holder.
    // tg: code/datums/quirks/_quirk.dm:117
    public virtual async DmTask remove_from_current_holder(float? quirk_transfer = null)
    {
        quirk_transfer ??= FALSE;
        if (quirk_holder == null)
            throw Dm.CRASH("Attempted to remove quirk from the current holder when it has no current holder.", "code/datums/quirks/_quirk.dm", 119);

        UnregisterSignal(quirk_holder, Dm.list(COMSIG_MOB_STATCHANGE, COMSIG_MOB_LOGIN, COMSIG_QDELETING));
        if (Dm.truthy(process_update_signals))
            UnregisterSignal(quirk_holder, process_update_signals);

        LAZYREMOVE(ref quirk_holder.quirks, this);

        if (!Dm.truthy(quirk_transfer) && Dm.truthy(lose_text))
            to_chat(quirk_holder, lose_text);

        if (Dm.truthy(mob_trait) && !QDELETED(quirk_holder))
            REMOVE_TRAIT(quirk_holder, mob_trait, QUIRK_TRAIT);

        if (Dm.truthy(Dm.bitand(quirk_flags, QUIRK_PROCESSES)))
            STOP_PROCESSING(SSquirks, this);

        await remove();

        quirk_holder = null;
    }

    /**
     * On client connection set quirk preferences.
     *
     * Run post_add to set the client preferences for the quirk.
     * Clear the attached signal for login.
     * Used when the quirk has been gained and no client is attached to the mob.
     */
    // tg: code/datums/quirks/_quirk.dm:147
    public virtual void on_quirk_holder_first_login(mob_living source = null)
    {
        UnregisterSignal(source, COMSIG_MOB_LOGIN);
        Waiting.NoSleep(post_add());
    }

    /// Any effect that should be applied every single time the quirk is added to any mob, even when transferred.
    // tg: code/datums/quirks/_quirk.dm:154
    public virtual DmTask add(client client_source = null) => DmTask.CompletedTask;

    /// Any effects from the proc that should not be done multiple times if the quirk is transferred between mobs.
    /// Put stuff like spawning items in here.
    // tg: code/datums/quirks/_quirk.dm:159
    public virtual DmTask add_unique(client client_source = null) => DmTask.CompletedTask;

    /// Removal of any reversible effects added by the quirk.
    // tg: code/datums/quirks/_quirk.dm:163
    public virtual DmTask remove(params object[] __extra) => DmTask.CompletedTask;

    /// Any special effects or chat messages which should be applied.
    /// This proc is guaranteed to run if the mob has a client when the quirk is added.
    /// Otherwise, it runs once on the next COMSIG_MOB_LOGIN.
    // tg: code/datums/quirks/_quirk.dm:169
    public virtual DmTask post_add() => DmTask.CompletedTask;

    /// Returns if the quirk holder should process currently or not.
    // tg: code/datums/quirks/_quirk.dm:173
    public virtual object should_process()
    {
        if (QDELETED(quirk_holder))
            return FALSE;
        if (!Dm.truthy(Dm.bitand(quirk_flags, QUIRK_PROCESSES)))
            return FALSE;
        if (maximum_process_stat != null && quirk_holder.stat >= maximum_process_stat)
            return FALSE;
        foreach (object trait in Dm.each(no_process_traits))
        {
            if (HAS_TRAIT(quirk_holder, trait))
                return FALSE;
        }
        return TRUE;
    }

    /// Checks to see if the quirk should be processing, and starts/stops it.
    // tg: code/datums/quirks/_quirk.dm:188
    public virtual void update_process()
    {
        if (Dm.truthy(should_process()))
            START_PROCESSING(SSquirks, this);
        else
            STOP_PROCESSING(SSquirks, this);
    }

    /// Updates processing status whenever the mob's stat changes.
    // tg: code/datums/quirks/_quirk.dm:197
    public virtual void on_stat_changed(mob_living source = null, object new_stat = null)
    {
        update_process();
    }

    /// If a quirk is able to be selected for the mob's species
    // tg: code/datums/quirks/_quirk.dm:202
    public virtual object is_species_appropriate(object mob_species = null)
    {
        if (Dm.@in(mob_trait, (GLOB.species_prototypes[mob_species] as datum_species).inherent_traits))
            return FALSE;
        return TRUE;
    }
}

/// Subtype quirk that has some bonus logic to spawn items for the player.
// tg: code/datums/quirks/_quirk.dm:207
public partial class datum_quirk_item_quirk : datum_quirk
{
    /**
     * Handles inserting an item in any of the valid slots provided, then allows for post_add notification.
     *
     * If no valid slot is available for an item, the item is left at the mob's feet.
     * Arguments:
     * * quirk_item - The item to give to the quirk holder. If the item is a path, the item will be spawned in first on the player's turf.
     * * valid_slots - List of LOCATION_X that is fed into [/mob/living/carbon/proc/equip_in_one_of_slots].
     * * flavour_text - Optional flavour text to append to the where_items_spawned string after the item's location.
     * * default_location - If the item isn't possible to equip in a valid slot, this is a description of where the item was spawned.
     * * notify_player - If TRUE, adds strings to where_items_spawned list to be output to the player in [/datum/quirk/item_quirk/post_add()]
     */
    // tg: code/datums/quirks/_quirk.dm:226
    public virtual async DmTask give_item_to_holder(object quirk_item = null, DmList valid_slots = null, object flavour_text = null, string default_location = null, float? notify_player = null)
    {
        default_location ??= I18n.T("at your feet");
        notify_player ??= FALSE;
        if (ispath(quirk_item))
            quirk_item = Dm.@new((Type)quirk_item, get_turf(quirk_holder));

        var human_holder = quirk_holder as mob_living_carbon_human;

        object where = await human_holder.equip_in_one_of_slots(quirk_item as obj_item, valid_slots, qdel_on_fail: FALSE, indirect_action: TRUE);
        if (!Dm.truthy(where))
            where = default_location;

        if (Dm.eq(where, LOCATION_BACKPACK))
            open_backpack = TRUE;

        if (Dm.truthy(notify_player))
            LAZYADD(ref where_items_spawned, span_boldnotice(I18n.T("You have \\a [] []. []", quirk_item, where, flavour_text)));
    }

    // tg: code/datums/quirks/_quirk.dm:240
    public override async DmTask post_add()
    {
        if (Dm.truthy(open_backpack))
        {
            var human_holder = quirk_holder as mob_living_carbon_human;
            // post_add() can be called via delayed callback. Check they still have a backpack equipped before trying to open it.
            if (human_holder.back != null)
                await human_holder.back.atom_storage.show_contents(human_holder);
        }

        foreach (object chat_string in Dm.each(where_items_spawned))
            to_chat(quirk_holder, chat_string);

        where_items_spawned = null;
    }
}

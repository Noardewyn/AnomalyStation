// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/imaginary_friend_special.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/**
 * Custom imaginary friend.
 *
 * Allows the admin to select the ckey to put into the imaginary friend and whether the imaginary friend looks like the
 * ckey's character.
 *
 * Is not tied to the brain trauma and can be used on all mobs, technically. Including cyborgs and simple/basic mobs.
 *
 * Warranty void if used on AI eyes or other imaginary friends. Please smite responsibly.
 **/
// tg: code/modules/admin/smites/imaginary_friend_special.dm:19
public partial class datum_smite_custom_imaginary_friend : datum_smite
{
    // tg: code/modules/admin/smites/imaginary_friend_special.dm:1  #define CHOICE_RANDOM_APPEARANCE "Random", CHOICE_PREFS_APPEARANCE "Look-a-like", CHOICE_PICK_PLAYER "Pick player", CHOICE_POLL_GHOSTS "Offer to ghosts", CHOICE_END_THEM "Do it!", CHOICE_CANCEL "Cancel"
    private const string CHOICE_RANDOM_APPEARANCE = "Random";
    private const string CHOICE_PREFS_APPEARANCE = "Look-a-like";
    private const string CHOICE_PICK_PLAYER = "Pick player";
    private const string CHOICE_POLL_GHOSTS = "Offer to ghosts";
    private const string CHOICE_END_THEM = "Do it!";
    private const string CHOICE_CANCEL = "Cancel";

    // tg: code/modules/admin/smites/imaginary_friend_special.dm:27
    public override async DmTask<object> configure(client user = null)
    {
        object appearance_choice = await tgui_alert(user,
            "Do you want the imaginary friend(s) to share name and appearance with their currently selected character preferences?",
            "Imaginary Friend Appearance?",
            Dm.list(CHOICE_PREFS_APPEARANCE, CHOICE_RANDOM_APPEARANCE, CHOICE_CANCEL));
        if (appearance_choice == null || Dm.eq(appearance_choice, CHOICE_CANCEL))
            return FALSE;
        random_appearance = Dm.eq(appearance_choice, CHOICE_RANDOM_APPEARANCE) ? TRUE : FALSE;

        object client_selection_choice = await tgui_alert(user,
            "Do you want to pick a specific player, or poll for ghosts?",
            "Imaginary Friend Selection?",
            Dm.list(CHOICE_PICK_PLAYER, CHOICE_POLL_GHOSTS, CHOICE_CANCEL));

        if (client_selection_choice == null || Dm.eq(client_selection_choice, CHOICE_CANCEL))
            return FALSE;
        ghost_polling = Dm.eq(client_selection_choice, CHOICE_POLL_GHOSTS) ? TRUE : FALSE;

        if (Dm.truthy(ghost_polling))
        {
            object how_many = await tgui_input_number(user, "How many imaginary friends should be added?", "Imaginary friend count", @default: 1, min_value: 1);
            if (how_many == null || Dm.num(how_many) < 1)
                return FALSE;
            polled_friend_count = how_many;
        }

        return TRUE;
    }

    /// Try to offer the role to ghosts
    // tg: code/modules/admin/smites/imaginary_friend_special.dm:55
    public virtual async DmTask<object> poll_ghosts(client user = null, mob_living target = null)
    {
        DmList volunteers = await SSpolling.poll_ghost_candidates(
            check_jobban: ROLE_PAI,
            poll_time: 10 * SECONDS,
            ignore_category: POLL_IGNORE_IMAGINARYFRIEND,
            jump_target: target,
            role_name_text: Dm.text("an imaginary friend for []", target.real_name)) as DmList;
        float volunteer_count = length(volunteers);
        if (volunteer_count == 0)
        {
            to_chat(user, span_warning("No candidates volunteered, aborting."));
            return null;
        }

        shuffle_inplace(volunteers);
        DmList friend_candidates = Dm.list();
        while (Dm.num(polled_friend_count) > 0 && length(volunteers) > 0)
        {
            mob_dead_observer lucky_ghost = pop(volunteers) as mob_dead_observer;
            if (lucky_ghost.client == null)
                continue;
            polled_friend_count = Dm.num(polled_friend_count) - 1;
            Dm.append(ref friend_candidates, lucky_ghost.client);
        }
        return friend_candidates;
    }

    /// Pick client manually
    // tg: code/modules/admin/smites/imaginary_friend_special.dm:79
    public virtual async DmTask<object> pick_client(client user = null)
    {
        object picked_client = await tgui_input_list(user, "Pick the player to put in control", "New Imaginary Friend", sort_list(GLOB.clients) as DmList);
        if (picked_client == null)
            return null;

        client friend_candidate_client = picked_client as client;
        if (QDELETED(friend_candidate_client))
        {
            to_chat(user, span_warning("Selected player no longer has a client, aborting."));
            return null;
        }

        if (isliving(friend_candidate_client.mob))
        {
            object end_them_choice = await tgui_alert(user,
                Dm.text("This player already has a living mob ([]). Do you still want to turn them into an Imaginary Friend?", friend_candidate_client.mob),
                "Remove player from mob?",
                Dm.list(CHOICE_END_THEM, CHOICE_CANCEL));
            if (Dm.eq(end_them_choice, CHOICE_CANCEL))
                return null;
        }

        if (QDELETED(friend_candidate_client))
        {
            to_chat(user, span_warning("Selected player no longer has a client, aborting."));
            return null;
        }

        return Dm.list(friend_candidate_client);
    }

    // tg: code/modules/admin/smites/imaginary_friend_special.dm:107
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);

        // Run this check before and after polling, we don't wanna poll for something which already stopped existing
        if (QDELETED(target))
        {
            to_chat(user, span_warning("The target mob no longer exists, aborting."));
            return;
        }

        DmList friend_candidates;
        if (Dm.truthy(ghost_polling))
            friend_candidates = await poll_ghosts(user, target) as DmList;
        else
            friend_candidates = await pick_client(user) as DmList;

        if (QDELETED(target))
        {
            to_chat(user, span_warning("The target mob no longer exists, aborting."));
            return;
        }

        if (friend_candidates == null || length(friend_candidates) == 0)
        {
            to_chat(user, span_warning("No provided imaginary friend candidates, aborting."));
            return;
        }

        DmList final_clients = Dm.list();
        foreach (client candidate in Dm.each_cast<client>(friend_candidates))
        {
            if (QDELETED(candidate))
                continue;
            Dm.append(ref final_clients, candidate);
        }

        if (length(final_clients) == 0)
        {
            to_chat(user, span_warning("No provided imaginary friend candidates had clients, aborting."));
            return;
        }

        foreach (client friend_candidate_client in Dm.each_cast<client>(final_clients))
        {
            mob client_mob = friend_candidate_client.mob;
            if (isliving(client_mob))
                client_mob.ghostize();

            mob_eye_imaginary_friend friend_mob = await client_mob.change_mob_type(
                new_type: typeof(mob_eye_imaginary_friend),
                location: get_turf(client_mob),
                delete_old_mob: TRUE) as mob_eye_imaginary_friend;
            await friend_mob.attach_to_owner(target);
            friend_mob.setup_appearance(Dm.truthy(random_appearance) ? null : friend_candidate_client.prefs);
        }
    }
}

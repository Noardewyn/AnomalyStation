// Translated from tgstation (snapshot 1d99bd7f): code/modules/clothing/neck/horrific_necktie.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the horrific necktie, used in hand, polls the ghosts for its spirits (or a ghost takes one from the spawners
// menu while it is worn); each spirit is a tie mob inside it whose speech only the spirits and the wearer who woke them hear. The
// var blocks are generated (D111).

// tg: code/modules/clothing/neck/horrific_necktie.dm:1
public partial class obj_item_clothing_neck_tie_disco : obj_item_clothing_neck_tie
{
    // tg: code/modules/clothing/neck/horrific_necktie.dm:19
    public override object Destroy(float? force = null)
    {
        hears_us = null;
        QDEL_LIST(possessed_souls);
        SSpoints_of_interest.remove_point_of_interest(this);
        LAZYREMOVEASSOC(ref GLOB.joinable_mobs, Dm.initial(this, nameof(name)), this);
        return base.Destroy(force);
    }

    // tg: code/modules/clothing/neck/horrific_necktie.dm:26
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        if (!Dm.truthy(length(possessed_souls)))
            Dm.append(ref dot, span_notice(I18n.T("It may be given sentience by [].", EXAMINE_HINT(I18n.T("using it in hand")))));
        return dot;
    }

    // tg: code/modules/clothing/neck/horrific_necktie.dm:31
    public override async DmTask equipped__proc(mob user = null, object slot = null, float? initial = null)
    {
        await base.equipped__proc(user, slot, initial);
        if (!Dm.truthy(Dm.bitand(slot, slot_flags)))
            return;
        // user == hears_us compares the mob with a mind, as tg does: only a necktie nobody woke yet offers itself
        if (user.client != null && (hears_us == null || (object)user == hears_us))
        {
            await SSpoints_of_interest.make_point_of_interest(this);
            LAZYADDASSOCLIST(ref GLOB.joinable_mobs, Dm.initial(this, nameof(name)), this);
        }
    }

    // tg: code/modules/clothing/neck/horrific_necktie.dm:39
    public override async DmTask<object> dropped(mob user = null, float? silent = null, params object[] __extra)
    {
        if (!QDELETED(this))
        {
            SSpoints_of_interest.remove_point_of_interest(this);
            LAZYREMOVEASSOC(ref GLOB.joinable_mobs, Dm.initial(this, nameof(name)), this);
        }
        return await base.dropped(user, silent, __extra);
    }

    // tg: code/modules/clothing/neck/horrific_necktie.dm:45
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        if (Dm.truthy(@using) || (hears_us != null && user.mind != hears_us))
            return await base.attack_self(user, modifiers, __extra);

        @using = TRUE;
        to_chat(user, span_notice(I18n.T("You plumb the depths of your Inland Empire. Whispers seem to emaninate from [], as though it had somehow come to life; could it be?", this)));

        DmList candidates = await SSpolling.poll_ghost_candidates(
            question: I18n.T("Do you want to play as the spirit of [] []?", span_danger(I18n.T("[]'s", (user as mob_living)?.real_name)), span_notice(I18n.T("horrific necktie"))),
            check_jobban: ROLE_PAI,
            poll_time: 20 * SECONDS,
            alert_pic: user,
            jump_target: user,
            role_name_text: I18n.T("Necktie of []", (user as mob_living)?.real_name),
            ignore_category: POLL_IGNORE_HORRIFIC_NECKTIE) as DmList;
        if (!Dm.truthy(length(candidates)))
        {
            to_chat(user, span_warning(I18n.T("The whispers coming from [] fade and are silent again... Was it all your imagination? Maybe you can try again later.", this)));
            @using = FALSE;
            return null;
        }
        hears_us = user.mind;
        while (!QDELETED(this) && Dm.truthy(length(candidates)))
        {
            mob speaking_tie = candidates[1] as mob;
            await create_ghost(speaking_tie);
            candidates.Remove(candidates[1]);
        }
        @using = FALSE;
        return null;
    }

    //this is also called by the spawners menu via `joinable_mobs`
    // tg: code/modules/clothing/neck/horrific_necktie.dm:77
    public override async DmTask<object> attack_ghost(mob_dead_observer hopeful_ghost = null)
    {
        object dot = await base.attack_ghost(hopeful_ghost);
        if (!Dm.truthy(Dm.bitand(GLOB.ghost_role_flags, GHOSTROLE_SPAWNER)))
        {
            to_chat(hopeful_ghost, span_warning(I18n.T("Ghost roles have been temporarily disabled!")));
            return dot;
        }
        if (!Dm.truthy(SSticker.HasRoundStarted()))
        {
            to_chat(hopeful_ghost, span_warning(I18n.T("You cannot assume control of this until after the round has started!")));
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }
        await became_player_controlled(hopeful_ghost);
        return COMPONENT_CANCEL_ATTACK_CHAIN;
    }

    ///Called by `ghost_direct_control`, lets ghosts force themselves into the tie.
    // tg: code/modules/clothing/neck/horrific_necktie.dm:89
    public virtual async DmTask became_player_controlled(mob suddenly_new_tie = null)
    {
        if (hears_us == null)
        {
            mob_living worn_by = loc as mob_living;
            if (!ismob(worn_by))
                return;
            hears_us = worn_by.mind;
        }
        await create_ghost(suddenly_new_tie);
    }

    ///Called when one of our ghosts die (like from logging out/ghosting).
    // tg: code/modules/clothing/neck/horrific_necktie.dm:98
    [SignalHandler]
    public virtual void on_deleting(datum source = null, object force = null)
    {
        possessed_souls.Remove(source);
        to_chat(hears_us.current, span_notice(I18n.T("You feel like a voice just exited your mind.")));
    }

    ///Creates the ghost itself and adds them to the list of possessed souls in the tie.
    // tg: code/modules/clothing/neck/horrific_necktie.dm:104
    public virtual async DmTask create_ghost(mob new_ghost = null)
    {
        mob_living_basic_tie new_soul = Dm.@new<mob_living_basic_tie>(this);
        new_soul.PossessByPlayer(new_ghost.ckey);
        RegisterSignal(new_soul, COMSIG_LIVING_SEND_SPEECH, nameof(on_speech_sent));
        RegisterSignal(new_soul, COMSIG_QDELETING, nameof(on_deleting));
        Dm.append(ref possessed_souls, new_soul);
        to_chat(hears_us.current, span_notice(I18n.T("You look down at [] and feel like there's another thought process entering your mind.", this)));
        await DmTask.CompletedTask;
    }

    ///Called when a voice in the tie speaks, we use this to remove all listeners except the voices and creator.
    // tg: code/modules/clothing/neck/horrific_necktie.dm:113
    [SignalHandler]
    public virtual void on_speech_sent(atom source = null, DmList listeners = null)
    {
        listeners.Cut();
        Dm.append(ref listeners, possessed_souls);
        Dm.append(ref listeners, hears_us.current);
    }
}

///The mob that inhabits the tie when posessed.
// tg: code/modules/clothing/neck/horrific_necktie.dm:117
public partial class mob_living_basic_tie : mob_living_basic
{
    // tg: code/modules/clothing/neck/horrific_necktie.dm:124
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(Dm.@new<datum_action_innate_change_name>(this).Grant(this)); // GRANT_ACTION
        return dot;
    }

    // tg: code/modules/clothing/neck/horrific_necktie.dm:128
    public override async DmTask<object> Login()
    {
        object dot = await base.Login();
        to_chat(this, span_notice(I18n.T("You are the horrific necktie of the person who summoned you, the only person who is able to hear you. Like a voice in their head, you are their reasoning, their second-in-command. Take good care of them.")));
        return dot;
    }

    // tg: code/modules/clothing/neck/horrific_necktie.dm:134
    public override async DmTask<object> Logout()
    {
        object dot = await base.Logout();
        qdel(this);
        return dot;
    }
}

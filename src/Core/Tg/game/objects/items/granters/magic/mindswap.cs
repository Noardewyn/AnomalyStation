// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/granters/magic/mindswap.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated (D111).

// tg: code/game/objects/items/granters/magic/mindswap.dm:1
public partial class obj_item_book_granter_action_spell_mindswap : obj_item_book_granter_action_spell
{
    // tg: code/game/objects/items/granters/magic/mindswap.dm:18
    // The DM override names no parameter and calls ..(), which passes the call's arguments on, so the user is passed here.
    public override async DmTask on_reading_finished(mob_living user = null)
    {
        await base.on_reading_finished(user);
        visible_message(span_notice(I18n.T("[] begins to shake and shift.", this)));
        action_name = (string)pick(
            "fireball",
            "smoke",
            "blind",
            "forcewall",
            "knock",
            "barnyard",
            "charge");
        icon_state = Dm.text("book[]", action_name);
        name = I18n.T("spellbook of []", action_name);
    }

    // tg: code/game/objects/items/granters/magic/mindswap.dm:33
    public override async DmTask recoil(mob_living user = null)
    {
        await base.recoil(user);
        var real_stored_swap = stored_swap_ref?.resolve() as mob_living;
        if (QDELETED(real_stored_swap))
        {
            stored_swap_ref = WEAKREF(user) as datum_weakref;
            to_chat(user, span_warning(I18n.T("For a moment you feel like you don't even know who you are anymore.")));
            return;
        }
        if (real_stored_swap.stat == DEAD)
        {
            stored_swap_ref = null;
            return;
        }
        if (real_stored_swap == user)
        {
            to_chat(user, span_notice(I18n.T("You stare at the book some more, but there doesn't seem to be anything else to learn...")));
            return;
        }

        var swapper = Dm.@new<datum_action_cooldown_spell_pointed_mind_transfer>(this);

        if (Dm.truthy(await swapper.swap_minds(user, real_stored_swap)))
        {
            to_chat(user, span_warning(I18n.T("You're suddenly somewhere else... and someone else?!")));
            to_chat(real_stored_swap, span_warning(I18n.T("Suddenly you're staring at [] again... where are you, who are you?!", this)));
        }
        else
        {
            // if the mind_transfer failed to transfer mobs (likely due to the target being catatonic).
            user.visible_message(span_warning(I18n.T("[] fizzles slightly as it stops glowing!", this)));
        }

        stored_swap_ref = null;
    }
}

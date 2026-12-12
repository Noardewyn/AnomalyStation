// Translated from tgstation (snapshot 1d99bd7f): code/modules/tutorials/tutorials/switch_hands.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

/// Tutorial for showing how to switch hands.
/// Fired when clicking on an item with another item with an empty inactive hand.
// tg: code/modules/tutorials/tutorials/switch_hands.dm:8
public partial class datum_tutorial_switch_hands : datum_tutorial
{
    private const float TIME_TO_START_MOVING_HAND_ICON = 0.5f * SECONDS;

    private const string STAGE_SHOULD_SWAP_HAND = "STAGE_SHOULD_SWAP_HAND";
    private const string STAGE_PICK_UP_ITEM = "STAGE_PICK_UP_ITEM";

    // tg: code/modules/tutorials/tutorials/switch_hands.dm:17
    [DmParams("user")]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);

        mob user = Dm.arg<mob>(__extra, 0);
        hand_to_watch = Dm.num(user.active_hand_index) % Dm.num(user.held_items.len) + 1;
    }

    // tg: code/modules/tutorials/tutorials/switch_hands.dm:22
    public override object Destroy(float? force = null)
    {
        if (user.client != null)
            Dm.remove(user.client.screen, hand_preview);
        QDEL_NULL(ref hand_preview);

        return base.Destroy(force);
    }

    // tg: code/modules/tutorials/tutorials/switch_hands.dm:28
    [DmParams("modifiers")]
    public override object perform(params object[] __extra)
    {
        DmList modifiers = Dm.arg<DmList>(__extra, 0);
        create_hand_preview(TutorialStart(modifiers));
        _addtimer(Dm.@new<datum_callback>(this, nameof(show_instructions)), TIME_TO_START_MOVING_HAND_ICON, file: "code/modules/tutorials/tutorials/switch_hands.dm", line: 30);

        RegisterSignal(user, COMSIG_MOB_SWAP_HANDS, nameof(on_swap_hands));
        RegisterSignal(user, COMSIG_LIVING_PICKED_UP_ITEM, nameof(on_pick_up_item));
        return null;
    }

    // tg: code/modules/tutorials/tutorials/switch_hands.dm:35
    public override object perform_completion_effects_with_delay()
    {
        UnregisterSignal(user, Dm.list(COMSIG_MOB_SWAP_HANDS, COMSIG_LIVING_PICKED_UP_ITEM));
        return 0;
    }

    // tg: code/modules/tutorials/tutorials/switch_hands.dm:39
    public virtual void create_hand_preview(object initial_screen_loc = null)
    {
        hand_preview = animate_ui_element(
            Dm.text("hand_[]", user.held_index_to_dir(hand_to_watch)),
            initial_screen_loc,
            datum_hud.ui_hand_position(Dm.num(hand_to_watch)),
            TIME_TO_START_MOVING_HAND_ICON);
    }

    // tg: code/modules/tutorials/tutorials/switch_hands.dm:47
    public virtual void show_instructions()
    {
        if (QDELETED(this))
            return;

        switch (stage)
        {
            case STAGE_SHOULD_SWAP_HAND:
                string hand_name = IS_RIGHT_INDEX(Dm.num(hand_to_watch)) ? I18n.T("right") : I18n.T("left");
                show_instruction(keybinding_message(
                    typeof(datum_keybinding_mob_swap_hands),
                    I18n.T("Press '%KEY%' to use your [] hand", hand_name),
                    I18n.T("Click '<b>SWAP</b>' to use your [] hand", hand_name)));
                break;

            case STAGE_PICK_UP_ITEM:
                show_instruction(I18n.T("Pick something up!"));
                break;
        }
    }

    // tg: code/modules/tutorials/tutorials/switch_hands.dm:62
    [SignalHandler]
    public virtual void on_swap_hands(mob_living source = null, obj_item swapped_to = null, obj_item swapped_from = null)
    {
        //FIXME: this checking breaks easily
        if (swapped_to == null)
        {
            stage = STAGE_PICK_UP_ITEM;
            show_instructions();
        }
        else if (swapped_from == null)
        {
            stage = STAGE_SHOULD_SWAP_HAND;
            show_instructions();
        }
        else
        {
            // You somehow got an item in both hands during the tutorial without switching hands.
            // Good job I guess?
            complete();
        }
    }

    // tg: code/modules/tutorials/tutorials/switch_hands.dm:78
    [SignalHandler]
    public virtual void on_pick_up_item()
    {
        if (!Dm.eq(user.active_hand_index, hand_to_watch))
            return;

        complete();
    }
}

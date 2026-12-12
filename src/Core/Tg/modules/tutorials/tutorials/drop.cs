// Translated from tgstation (snapshot 1d99bd7f): code/modules/tutorials/tutorials/drop.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

/// Tutorial for showing how to drop items.
/// Fired when clicking on an item with another item with a filled inactive hand.
// tg: code/modules/tutorials/tutorials/drop.dm:8
public partial class datum_tutorial_drop : datum_tutorial
{
    private const float TIME_TO_START_MOVING_DROP_ICON = 0.5f * SECONDS;

    private const string STAGE_DROP_ITEM = "STAGE_DROP_ITEM";
    private const string STAGE_PICK_SOMETHING_UP = "STAGE_PICK_SOMETHING_UP";

    // tg: code/modules/tutorials/tutorials/drop.dm:15
    public override object Destroy(float? force = null)
    {
        last_held_item = null;
        if (user.client != null)
            Dm.remove(user.client.screen, drop_preview);
        QDEL_NULL(ref drop_preview);
        return base.Destroy(force);
    }

    // tg: code/modules/tutorials/tutorials/drop.dm:21
    [DmParams("modifiers")]
    public override object perform(params object[] __extra)
    {
        DmList modifiers = Dm.arg<DmList>(__extra, 0);
        create_drop_preview(TutorialStart(modifiers));
        _addtimer(Dm.@new<datum_callback>(this, nameof(show_instructions)), TIME_TO_START_MOVING_DROP_ICON, file: "code/modules/tutorials/tutorials/drop.dm", line: 23);

        RegisterSignal(user, COMSIG_MOB_DROPPING_ITEM, nameof(on_dropped_item));
        RegisterSignal(user, COMSIG_MOB_SWAP_HANDS, nameof(on_swap_hands));
        RegisterSignal(user, COMSIG_LIVING_PICKED_UP_ITEM, nameof(on_pick_up_item));

        update_held_item();
        return null;
    }

    // tg: code/modules/tutorials/tutorials/drop.dm:31
    public override object perform_completion_effects_with_delay()
    {
        UnregisterSignal(user, Dm.list(COMSIG_MOB_DROPPING_ITEM, COMSIG_MOB_SWAP_HANDS, COMSIG_LIVING_PICKED_UP_ITEM));
        if (last_held_item != null)
            UnregisterSignal(last_held_item, COMSIG_MOVABLE_MOVED);

        return 0;
    }

    // tg: code/modules/tutorials/tutorials/drop.dm:38
    public virtual void create_drop_preview(object initial_screen_loc = null)
    {
        drop_preview = animate_ui_element(
            "act_drop",
            initial_screen_loc,
            ui_drop_throw,
            TIME_TO_START_MOVING_DROP_ICON);
    }

    // tg: code/modules/tutorials/tutorials/drop.dm:46
    public virtual void show_instructions()
    {
        if (QDELETED(this))
            return;

        switch (stage)
        {
            case STAGE_DROP_ITEM:
                show_instruction(keybinding_message(
                    typeof(datum_keybinding_mob_drop_item),
                    I18n.T("Press '%KEY%' to drop your current item"),
                    I18n.T("Click '<b>DROP</b>' to drop your current item")));
                break;
            case STAGE_PICK_SOMETHING_UP:
                show_instruction(I18n.T("Pick something up!"));
                break;
        }
    }

    // tg: code/modules/tutorials/tutorials/drop.dm:60
    [SignalHandler]
    public virtual void on_swap_hands(mob_living source = null, obj_item swapped_to = null, obj_item swapped_from = null)
    {
        if (swapped_to == null)
        {
            if (stage != STAGE_PICK_SOMETHING_UP)
            {
                stage = STAGE_PICK_SOMETHING_UP;
                show_instructions();
            }
        }
        else if (stage == STAGE_PICK_SOMETHING_UP)
        {
            stage = STAGE_DROP_ITEM;
            show_instructions();
        }

        update_held_item();
    }

    // tg: code/modules/tutorials/tutorials/drop.dm:74
    [SignalHandler]
    public virtual void on_dropped_item()
    {
        stage = STAGE_PICK_SOMETHING_UP;
        show_instructions();
    }

    // tg: code/modules/tutorials/tutorials/drop.dm:80
    [SignalHandler]
    public virtual void on_pick_up_item()
    {
        if (stage != STAGE_PICK_SOMETHING_UP)
        {
            dismiss();
            return;
        }

        complete();
    }

    // Exists so that if we, say, place the item on a table, we don't count that as completion
    // tg: code/modules/tutorials/tutorials/drop.dm:90
    public virtual void update_held_item()
    {
        if (last_held_item != null)
            UnregisterSignal(last_held_item, COMSIG_MOVABLE_MOVED);

        last_held_item = user.get_active_held_item() as obj;
        if (last_held_item == null)
            return;

        RegisterSignal(last_held_item, COMSIG_MOVABLE_MOVED, nameof(on_held_item_moved));
    }

    // tg: code/modules/tutorials/tutorials/drop.dm:101
    [SignalHandler]
    public virtual void on_held_item_moved()
    {
        if (stage == STAGE_PICK_SOMETHING_UP)
            return;

        dismiss();
    }
}

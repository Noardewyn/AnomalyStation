// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/lavaland_ruin_code.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the golem shell, an incomplete golem body that ten sheets of a golem's mineral finish into a shell a ghost can take (the
// free golems print it from their design disk; the servant shell comes from xenobiology). The design disks and the design are pure
// vars, generated.

// tg: code/modules/mapfluff/ruins/lavaland_ruin_code.dm:24
public partial class obj_item_golem_shell : obj_item
{
    // tg: code/modules/mapfluff/ruins/lavaland_ruin_code.dm:36
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (!isstack(tool))
            return NONE;

        var stack_food = (obj_item_stack)tool;
        Type stack_type = stack_food.merge_type;
        if (!Dm.truthy(is_path_in_list(stack_type, GLOB.golem_stack_food_directory)))
        {
            balloon_alert(user, I18n.T("incompatible mineral!"));
            return ITEM_INTERACT_BLOCKING;
        }

        if (Dm.num(stack_food.amount) < Dm.num(required_stacks))
        {
            balloon_alert(user, I18n.T("not enough minerals!"));
            return ITEM_INTERACT_BLOCKING;
        }

        if (!Dm.truthy(await do_after(user, delay: 4 * SECONDS, target: this)))
            return ITEM_INTERACT_BLOCKING;

        if (!Dm.truthy(await stack_food.use(required_stacks)))
        {
            balloon_alert(user, I18n.T("not enough minerals!"));
            return ITEM_INTERACT_BLOCKING;
        }

        Dm.@new((Type)shell_type, get_turf(this), /* creator = */ user, /* made_of = */ stack_type);
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/mapfluff/ruins/lavaland_ruin_code.dm:61
    public override async DmTask<object> crowbar_act(mob_living user = null, obj_item tool = null)
    {
        object dot = await base.crowbar_act(user, tool);

        to_chat(user, span_notice(I18n.T("You begin dislodging structurally integral chunks.")));
        playsound(this, Dm.resource("sound/items/tools/crowbar.ogg"), 70);
        if (!Dm.truthy(await do_after(user, delay: 1 * SECONDS, target: this)))
            return dot;
        if (QDELETED(this))
            return dot;
        Dm.@new<obj_item_stack_sheet_mineral_adamantine>(get_turf(this), 1); //Return less than was used to construct the shell
        to_chat(user, span_notice(I18n.T("The shell collapses in on itself!")));
        playsound(this, Dm.resource("sound/effects/rock/rock_break.ogg"), 40);
        qdel(this);
        return dot;
    }
}

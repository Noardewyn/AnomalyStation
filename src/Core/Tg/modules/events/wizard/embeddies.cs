// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/embeddies.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/embeddies.dm:12
public partial class datum_round_event_control_wizard_embedpocalypse : datum_round_event_control_wizard
{
    // tg: code/modules/events/wizard/embeddies.dm:12
    public override object can_spawn_event(object players_amt = null, float? allow_magic = null)
    {
        object eligible = base.can_spawn_event(players_amt, allow_magic);
        if (!Dm.truthy(eligible))
            return eligible;
        return GLOB.global_funny_embedding == null ? TRUE : FALSE;
    }
}

// tg: code/modules/events/wizard/embeddies.dm:21
public partial class datum_round_event_wizard_embedpocalypse : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/embeddies.dm:21
    public override async DmTask<object> start()
    {
        GLOB.global_funny_embedding = Dm.@new<datum_global_funny_embedding_pointy>();
        return null;
    }
}

// tg: code/modules/events/wizard/embeddies.dm:32
public partial class datum_round_event_wizard_embedpocalypse_sticky : datum_round_event_wizard_embedpocalypse
{
    // tg: code/modules/events/wizard/embeddies.dm:32
    public override async DmTask<object> start()
    {
        GLOB.global_funny_embedding = Dm.@new<datum_global_funny_embedding_sticky>();
        return null;
    }
}

// tg: code/modules/events/wizard/embeddies.dm:52
public partial class datum_global_funny_embedding : datum
{
    // tg: code/modules/events/wizard/embeddies.dm:52
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        RegisterSignal(SSdcs, COMSIG_GLOB_NEW_ITEM, nameof(on_new_item_in_existence));
        handle_current_items();
    }

    // tg: code/modules/events/wizard/embeddies.dm:58
    public override object Destroy(float? force = null)
    {
        object dot = base.Destroy(force);
        UnregisterSignal(SSdcs, COMSIG_GLOB_NEW_ITEM);
        return dot;
    }

    // tg: code/modules/events/wizard/embeddies.dm:63
    [SignalHandler]
    public void on_new_item_in_existence(datum source, obj_item created_item)
    {
        if (Dm.truthy(created_item.get_embed()))
            return;
        created_item.name = I18n.T("[] []", prefix, created_item.name);
        created_item.set_embed(embed_type);
    }

    // tg: code/modules/events/wizard/embeddies.dm:78
    public void handle_current_items()
    {
        foreach (var embed_item in Dm.each<obj_item>(world))
        {
            CHECK_TICK();
            if (!Dm.truthy(Dm.bitand(embed_item.flags_1, INITIALIZED_1)) || Dm.truthy(embed_item.get_embed()))
                continue;
            embed_item.set_embed(embed_type);
            embed_item.name = I18n.T("[] []", prefix, embed_item.name);
        }
    }
}

// tg: code/modules/events/wizard/embeddies.dm:36
public partial class datum_controller_global_vars : datum_controller
{
    public datum_global_funny_embedding global_funny_embedding;
}

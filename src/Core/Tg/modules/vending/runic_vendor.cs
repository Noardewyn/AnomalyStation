// Translated from tgstation (snapshot 1d99bd7f): code/modules/vending/runic_vendor.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/vending/runic_vendor.dm:3
public partial class obj_machinery_vending_runic_vendor : obj_machinery_vending
{
    // tg: code/modules/vending/runic_vendor.dm:19
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        if (Dm.truthy(mapload))
        {
            log_mapping(Dm.text("[] is not supposed to be mapped it, it decays after a set time", GetType()));
            stack_trace("Someone mapped in the meme vending machine the wizard scepter spawns, please remove it", "code/modules/vending/runic_vendor.dm", 22);
        }
        _addtimer(Dm.@new<datum_callback>(this, nameof(decay)), time_to_decay, TIMER_STOPPABLE);
        Waiting.Detach(runic_pulse());
        var yellow = Dm.eq(pick(1, 3), 3);
        products = Dm.list(Dm.kv(yellow ? typeof(obj_item_clothing_head_wizard_yellow) : typeof(obj_item_clothing_head_wizard), 1),
            Dm.kv(yellow ? typeof(obj_item_clothing_suit_wizrobe_yellow) : typeof(obj_item_clothing_suit_wizrobe), 1),
            Dm.kv(typeof(obj_item_clothing_shoes_sandal_magic), 1), Dm.kv(typeof(obj_item_toy_foam_runic_scepter), 1));
        return base.Initialize(mapload, __extra);
    }

    // tg: code/modules/vending/runic_vendor.dm:52
    public override object add_context(atom source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        object dot = base.add_context(source, context, held_item, user);
        if (held_item != null)
        {
            if (istype(held_item, typeof(obj_item_runic_vendor_scepter)))
            {
                context[SCREENTIP_CONTEXT_LMB] = I18n.T("Detonate");
                context[SCREENTIP_CONTEXT_RMB] = I18n.T("Force push");
            }
            return CONTEXTUAL_SCREENTIP_SET;
        }
        return dot;
    }

    // tg: code/modules/vending/runic_vendor.dm:64
    public override async DmTask handle_deconstruct(float? disassembled = null)
    {
        visible_message(span_warning(I18n.T("[] flickers and disappears!", this)));
        playsound(this, Dm.resource("sound/items/weapons/resonator_blast.ogg"), 25, TRUE);
        await base.handle_deconstruct(disassembled);
    }

    // tg: code/modules/vending/runic_vendor.dm:71
    public virtual async DmTask runic_explosion()
    {
        await explosion(this, light_impact_range: 2);
        await deconstruct(FALSE);
    }

    // tg: code/modules/vending/runic_vendor.dm:75
    public virtual async DmTask runic_pulse()
    {
        foreach (var tile in Dm.each<turf>(spiral_range_turfs(pulse_distance, get_turf(this))))
            foreach (var victim in Dm.each<mob_living>(tile.contents.Copy()))
            {
                var target = get_edge_target_turf(victim, get_dir(this, get_step_away(victim, this))) as atom;
                to_chat(victim, span_userdanger(I18n.T("The field repels you with tremendous force!")));
                playsound(this, Dm.resource("sound/effects/gravhit.ogg"), 50, TRUE);
                await victim.throw_at(target, 4, 4);
            }
    }

    // tg: code/modules/vending/runic_vendor.dm:86
    public override async DmTask<object> screwdriver_act(mob_living user = null, obj_item tool = null)
    {
        await runic_explosion();
        return null;
    }

    // tg: code/modules/vending/runic_vendor.dm:89
    public virtual DmTask decay() => deconstruct(FALSE);
}

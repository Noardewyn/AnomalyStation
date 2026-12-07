// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/rpgloot.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/rpgloot.dm:12
public partial class datum_round_event_wizard_rpgloot : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/rpgloot.dm:11
    public override async DmTask<object> start()
    {
        GLOB.rpgloot_controller = Dm.@new<datum_rpgloot_controller>();
        return null;
    }
}

// tg: code/modules/events/wizard/rpgloot.dm:55
public partial class datum_controller_global_vars : datum_controller
{
    public datum_rpgloot_controller rpgloot_controller;
}

// tg: code/modules/events/wizard/rpgloot.dm:68
public partial class datum_rpgloot_controller : datum
{
    // tg: code/modules/events/wizard/rpgloot.dm:72
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        RegisterSignal(SSdcs, COMSIG_GLOB_ATOM_AFTER_POST_INIT, nameof(on_new_item_in_existence));
        handle_current_items();
    }

    // tg: code/modules/events/wizard/rpgloot.dm:79
    [SignalHandler]
    public void on_new_item_in_existence(datum source, atom created_item)
    {
        if (created_item is obj_item item && !Dm.truthy(Dm.bitand(item.item_flags, SKIP_FANTASY_ON_SPAWN)))
            Waiting.NoSleep(item.AddComponent(typeof(datum_component_fantasy)));
    }

    // tg: code/modules/events/wizard/rpgloot.dm:93
    public void handle_current_items()
    {
        float upgrade_scroll_chance = 0;
        foreach (var item in Dm.each<obj_item>(world))
        {
            CHECK_TICK();
            if (!Dm.truthy(Dm.bitand(item.flags_1, INITIALIZED_1)) || QDELETED(item))
                continue;
            Waiting.NoSleep(item.AddComponent(typeof(datum_component_fantasy)));
            if (item.loc == null || item is not obj_item_storage storage_item)
                continue;
            if (prob(upgrade_scroll_chance) && storage_item.contents.len < Dm.num(storage_item.atom_storage.max_slots) && !Dm.truthy(storage_item.invisibility))
            {
                var scroll = Dm.@new<obj_item_upgradescroll>(get_turf(storage_item));
                storage_item.atom_storage?.attempt_insert(scroll, @override: TRUE, force: STORAGE_SOFT_LOCKED);
                upgrade_scroll_chance = max(0, upgrade_scroll_chance - 100);
                if (isturf(scroll.loc))
                    qdel(scroll);
            }
            upgrade_scroll_chance += 25;
        }
    }
}

// tg: code/modules/events/wizard/rpgloot.dm:26
public partial class obj_item_upgradescroll : obj_item
{
    // tg: code/modules/events/wizard/rpgloot.dm:26
    public override async DmTask apply_fantasy_bonuses(object bonus = null)
    {
        await base.apply_fantasy_bonuses(bonus);
        if (Dm.num(bonus) >= 15)
            can_backfire = FALSE;
        upgrade_amount = Dm.num(modify_fantasy_variable("upgrade_amount", upgrade_amount, round(Dm.num(bonus) / 4), minimum: 1));
    }

    // tg: code/modules/events/wizard/rpgloot.dm:32
    public override async DmTask remove_fantasy_bonuses(object bonus = null)
    {
        upgrade_amount = Dm.num(reset_fantasy_variable("upgrade_amount", upgrade_amount));
        can_backfire = TRUE;
        await base.remove_fantasy_bonuses(bonus);
    }

    // tg: code/modules/events/wizard/rpgloot.dm:37
    public override async DmTask<object> pre_attack(atom target = null, mob_living user = null, DmList modifiers = null, DmList attack_modifiers = null)
    {
        object dot = await base.pre_attack(target, user, modifiers, attack_modifiers);
        if (Dm.truthy(dot) || target is not obj_item item)
            return dot;
        await item.AddComponent(typeof(datum_component_fantasy), upgrade_amount, null, null, can_backfire, TRUE);
        uses--;
        if (!Dm.truthy(uses))
        {
            visible_message(span_warning(I18n.T("[] vanishes, its magic completely consumed from the fortification.", this)));
            qdel(this);
        }
        return TRUE;
    }
}

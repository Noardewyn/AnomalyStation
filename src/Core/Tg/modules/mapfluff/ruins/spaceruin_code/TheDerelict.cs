// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the derelict's papers, terminals and broken turret are data (their var blocks are generated); the examine it gives the power
// monitor, the vault controller that siphons the powernet's surplus until it can cycle the vault's two airlocks, the airlocks that
// cannot be opened up, and the captain's log tape that spawns unspooled.

// tg: code/modules/power/monitor.dm:4
public partial class obj_machinery_computer_monitor
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:63
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = null;
        dot = await base.examine(user, __extra);
        Dm.append(ref dot, span_notice(I18n.T("It appears to be powered via a cable connector.")));
        return dot;
    }
}

/// Vault controller for use on the derelict/KS13.
// tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:46
public partial class obj_machinery_computer_vaultcontroller : obj_machinery_computer
{
    //Checks for cable connection, charges if possible.
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:68
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (siphoned_power >= siphon_max)
            return null;
        update_cable();
        if (attached_cable != null)
            attempt_siphon();
        return null;
    }

    ///Looks for a cable connection beneath the machine.
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:76
    public virtual void update_cable()
    {
        turf T = get_turf(this);
        attached_cable = Dm.locate<obj_structure_cable>(T);
    }

    ///Initializes airlock links.
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:81
    public virtual void find_airlocks()
    {
        foreach (obj_machinery_door_airlock A in Dm.each<obj_machinery_door_airlock>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_door_airlock))))
        {
            if (Dm.eq(A.id_tag, door_id))
            {
                if (door1 == null)
                {
                    door1 = A as obj_machinery_door_airlock_vault_derelict;
                    continue;
                }
                if (door1 != null && door2 == null)
                {
                    door2 = A as obj_machinery_door_airlock_vault_derelict;
                    break;
                }
            }
        }
    }

    ///Tries to charge from powernet excess, no upper limit except max charge.
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:92
    public virtual void attempt_siphon()
    {
        float surpluspower = clamp(Dm.num(attached_cable.surplus()), 0, siphon_max - siphoned_power);
        if (surpluspower != 0)
        {
            attached_cable.add_load(surpluspower);
            siphoned_power += surpluspower;
        }
    }

    ///Handles the doors closing
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:99
    public virtual async DmTask cycle_close(obj_machinery_door_airlock A = null)
    {
        A.safe = FALSE; //Make sure its forced closed, always
        A.unbolt();
        await A.close();
        A.bolt();
    }

    ///Handles the doors opening
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:106
    public virtual async DmTask cycle_open(obj_machinery_door_airlock A = null)
    {
        A.unbolt();
        await A.open();
        A.bolt();
    }

    ///Attempts to lock the vault doors
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:112
    public virtual async DmTask lock_vault()
    {
        if (door1 != null && !Dm.truthy(door1.density))
            await cycle_close(door1);
        if (door2 != null && !Dm.truthy(door2.density))
            await cycle_close(door2);
        if (Dm.truthy(door1.density) && Dm.truthy(door1.locked) && Dm.truthy(door2.density) && Dm.truthy(door2.locked))
            locked = TRUE;
    }

    ///Attempts to unlock the vault doors
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:120
    public virtual async DmTask unlock_vault()
    {
        if (Dm.truthy(door1?.density))
            await cycle_open(door1);
        if (Dm.truthy(door2?.density))
            await cycle_open(door2);
        if (!Dm.truthy(door1.density) && Dm.truthy(door1.locked) && !Dm.truthy(door2.density) && Dm.truthy(door2.locked))
            locked = FALSE;
    }

    ///Attempts to lock/unlock vault doors, if machine is charged.
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:128
    public virtual async DmTask activate_lock()
    {
        if (siphoned_power < siphon_max)
            return;
        if (door1 == null || door2 == null)
            find_airlocks();
        if (Dm.truthy(locked))
            await unlock_vault();
        else
            await lock_vault();
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:138
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        object dot = await base.ui_interact(user, ui, __extra);
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "VaultController", name);
            await ui.open();
        }
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:144
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        switch (action)
        {
            case "togglelock":
                await activate_lock();
                break;
        }
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:152
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        data["stored"] = siphoned_power;
        data["max"] = siphon_max;
        data["doorstatus"] = locked;
        return data;
    }
}

///Airlock that can't be deconstructed, broken or hacked.
// tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:164
public partial class obj_machinery_door_airlock_vault_derelict : obj_machinery_door_airlock_vault
{
    ///Overrides screwdriver act to prevent all deconstruction and hacking. Override for extra tuff fluff
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:174
    public override async DmTask<object> screwdriver_act(mob_living user = null, obj_item tool = null)
    {
        await DmTask.CompletedTask;
        to_chat(user, span_danger(I18n.T("The robust make of [] makes it impossible to access the panel in any way!", this)));
        return ITEM_INTERACT_SUCCESS;
    }
}

// tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:189
public partial class obj_item_tape_captains_log : obj_item_tape
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/TheDerelict.dm:259
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        unspool(); // the tape spawns damaged
        return dot;
    }
}

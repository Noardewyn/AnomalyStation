// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the old station's MOD installer, a pod that mounts its stored MOD unit onto the human inside. The var block is
// generated apart from mod_unit, which holds a path until Initialize makes the unit (tg's var/obj/item/mod/control/mod_unit = /path), and
// the constructor that sets the type's overrides.

// tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:1
public partial class obj_machinery_mod_installer : obj_machinery
{
    public object mod_unit = typeof(obj_item_mod_control_pre_equipped_prototype); // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:18

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:1  (the type's overrides, hand-written with the var above)
    public obj_machinery_mod_installer()
    {
        name = "modular outerwear device installator";
        desc = "An ancient machine that mounts a MOD unit onto the occupant.";
        icon = Dm.resource("icons/obj/machines/mod_installer.dmi");
        icon_state = "mod_installer";
        base_icon_state = "mod_installer";
        layer = ABOVE_WINDOW_LAYER;
        use_power = IDLE_POWER_USE;
        anchored = 1;
        density = 1;
        obj_flags = BLOCKS_CONSTRUCTION; // Becomes undense when the door is open
        idle_power_usage = BASE_MACHINE_IDLE_CONSUMPTION * 0.5f;
        active_power_usage = BASE_MACHINE_ACTIVE_CONSUMPTION * 0.3f;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:22
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        occupant_typecache = typecacheof(typeof(mob_living_carbon_human)) as DmList;
        if (mod_unit is Type mod_path)
            mod_unit = Dm.@new(mod_path);
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:27
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref mod_unit);
        return base.Destroy(force);
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:31
    public virtual void set_busy(object status = null, object working_icon = null)
    {
        busy = Dm.num(status);
        busy_icon_state = working_icon;
        update_appearance();
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:36
    public virtual void play_install_sound()
    {
        playsound(this, Dm.resource("sound/items/tools/rped.ogg"), vol: 30, vary: FALSE);
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:39
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.truthy(busy) ? Dm.str(busy_icon_state) : Dm.text("[][]", base_icon_state, Dm.truthy(state_open) ? "_open" : null);
        return await base.update_icon_state(__extra);
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:43
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);
        if (Dm.truthy(Dm.bitand(machine_stat, NOPOWER | BROKEN)))
            return dot;
        Dm.append(ref dot, Dm.truthy(busy) || mod_unit == null ? "red" : "green");
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:49
    public virtual void start_process()
    {
        if (Dm.truthy(Dm.bitand(machine_stat, NOPOWER | BROKEN)))
            return;
        if (occupant == null || mod_unit == null || Dm.truthy(busy))
            return;
        string base_state = Dm.initial(this, (obj_machinery_mod_installer s) => s.icon_state);
        set_busy(TRUE, Dm.text("[]_raising", base_state));
        _addtimer(Dm.@new<datum_callback>(this, nameof(set_busy), TRUE, Dm.text("[]_active", base_state)), 2.5f * SECONDS, file: "code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm", line: 55);
        _addtimer(Dm.@new<datum_callback>(this, nameof(play_install_sound)), 2.5f * SECONDS, file: "code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm", line: 56);
        _addtimer(Dm.@new<datum_callback>(this, nameof(set_busy), TRUE, Dm.text("[]_falling", base_state)), 5 * SECONDS, file: "code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm", line: 57);
        _addtimer(Dm.@new<datum_callback>(this, nameof(complete_process)), 7.5f * SECONDS, file: "code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm", line: 58);
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:61
    public virtual async DmTask complete_process()
    {
        set_busy(FALSE);
        var human_occupant = occupant as mob_living_carbon_human;
        if (human_occupant == null)
            return;
        var unit = mod_unit as obj_item_mod_control;
        if (human_occupant.back != null && !Dm.truthy(await human_occupant.dropItemToGround(human_occupant.back as obj_item)))
            return;
        if (!Dm.truthy(await human_occupant.equip_to_slot_if_possible(unit, unit.slot_flags, qdel_on_fail: FALSE, disable_warning: TRUE)))
            return;
        await human_occupant.update_action_buttons(TRUE);
        playsound(this, Dm.resource("sound/machines/ping.ogg"), vol: 30, vary: FALSE);
        if (!Dm.truthy(await human_occupant.dropItemToGround(human_occupant.wear_suit as obj_item)) || !Dm.truthy(await human_occupant.dropItemToGround(human_occupant.head as obj_item)))
        {
            await finish_completion();
            return;
        }
        await unit.quick_activation();
        await finish_completion();
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:77
    public virtual async DmTask finish_completion()
    {
        mod_unit = null;
        await open_machine();
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:81
    public override async DmTask<object> open_machine(float? drop = null, float? density_to_set = null)
    {
        drop ??= TRUE;
        density_to_set ??= FALSE;
        if (Dm.truthy(state_open))
            return FALSE;
        await base.open_machine(drop, density_to_set);
        return TRUE;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:87
    public override async DmTask<object> close_machine(atom_movable target = null, float? density_to_set = null)
    {
        density_to_set ??= TRUE;
        if (!Dm.truthy(state_open))
            return FALSE;
        await base.close_machine(target, density_to_set);
        _addtimer(Dm.@new<datum_callback>(this, nameof(start_process)), 1 * SECONDS, file: "code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm", line: 93);
        return TRUE;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:96
    public override async DmTask<object> relaymove(mob_living user = null, object direction = null)
    {
        if (Dm.truthy(busy) || IS_UNCONSCIOUS_OR_CRIT(user))
        {
            if (message_cooldown <= world.time) // COOLDOWN_FINISHED, inline
            {
                message_cooldown = world.time + 5 * SECONDS; // COOLDOWN_START, inline
                balloon_alert(user, Dm.truthy(busy) ? I18n.T("it won't budge!") : I18n.T("you don't have the energy!"));
            }
            return null;
        }
        await open_machine();
        return null;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_mod.dm:109
    public override async DmTask<object> interact(mob user = null, params object[] __extra)
    {
        if (Dm.truthy(state_open))
        {
            await close_machine();
            return null;
        }
        else if (Dm.truthy(busy))
        {
            balloon_alert(user, I18n.T("it's locked!"));
            return null;
        }
        await open_machine();
        return null;
    }
}

// Translated from tgstation (snapshot 1d99bd7f): code/game/machinery/sleepers.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the sleeper (its parts, door, drop-in, maintenance, the Sleeper window that injects its chems by the occupant's
// health, the emag's scrambled buttons), the syndicate's and the Nanotrasen variants, the self-controlled and old pods, and the
// party pod with its lead acetate and spray chems. tg's sleeper has no stasis: the occupant only lies inside. The var blocks are
// generated (D111).

// tg: code/game/machinery/sleepers.dm:1
public partial class obj_machinery_sleeper : obj_machinery
{
    // tg: code/game/machinery/sleepers.dm:56
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (Dm.truthy(mapload) && !Dm.truthy(deconstructable))
        {
            // GAP(types): the board instance is circuit_value (circuit is generated as a Type, rules 3.2 V3)
            LAZYREMOVE(ref component_parts, circuit_value);
            QDEL_NULL(ref circuit_value);
            circuit = null;
        }
        occupant_typecache = GLOB.typecache_living;
        update_appearance();
        reset_chem_buttons();
        return dot;
    }

    // tg: code/game/machinery/sleepers.dm:65
    public override async DmTask<object> RefreshParts()
    {
        object dot = await base.RefreshParts();
        float matterbin_rating = 0;
        foreach (datum_stock_part_matter_bin matterbins in Dm.each<datum_stock_part_matter_bin>(component_parts))
            matterbin_rating += Dm.num(matterbins.tier);
        efficiency = Dm.num(Dm.initial(this, (obj_machinery_sleeper s) => s.efficiency)) * matterbin_rating;
        min_health = Dm.num(Dm.initial(this, (obj_machinery_sleeper s) => s.min_health)) * matterbin_rating;

        available_chems.Cut();
        foreach (datum_stock_part_servo servos in Dm.each<datum_stock_part_servo>(component_parts))
        {
            for (float i = 1; i <= Dm.num(servos.tier); i++)
                Dm.combine(ref available_chems, possible_chems[i]);
        }

        reset_chem_buttons();
        return dot;
    }

    // tg: code/game/machinery/sleepers.dm:80
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("[][]", base_icon_state, Dm.truthy(state_open) ? "-open" : Dm.truthy(panel_open) ? "-o" : "");
        return await base.update_icon_state(__extra);
    }

    // tg: code/game/machinery/sleepers.dm:84
    public override async DmTask<object> container_resist_act(mob_living user = null, params object[] __extra)
    {
        visible_message(span_notice(I18n.T("[] emerges from []!", occupant, this)),
            span_notice(I18n.T("You climb out of []!", this)));
        await open_machine();
        return null;
    }

    // tg: code/game/machinery/sleepers.dm:89
    public override async DmTask<object> Exited(atom_movable gone = null, object direction = null)
    {
        object dot = await base.Exited(gone, direction);
        if (!Dm.truthy(state_open) && gone == occupant)
            await container_resist_act(gone as mob_living);
        return dot;
    }

    // tg: code/game/machinery/sleepers.dm:94
    public override async DmTask<object> relaymove(mob_living user = null, object direction = null)
    {
        if (!Dm.truthy(state_open))
            await container_resist_act(user);
        return null;
    }

    // tg: code/game/machinery/sleepers.dm:98
    public override async DmTask<object> open_machine(float? drop = null, float? density_to_set = null)
    {
        drop ??= TRUE;
        density_to_set ??= FALSE;
        if (!Dm.truthy(state_open) && !Dm.truthy(panel_open))
            flick(Dm.text("[]-anim", Dm.initial(this, (obj_machinery_sleeper s) => s.icon_state)), this);
        return await base.open_machine(drop, density_to_set);
    }

    // tg: code/game/machinery/sleepers.dm:103
    public override async DmTask<object> close_machine(atom_movable target = null, float? density_to_set = null)
    {
        density_to_set ??= TRUE;
        if ((target == null || target is mob) && Dm.truthy(state_open) && !Dm.truthy(panel_open))
        {
            flick(Dm.text("[]-anim", Dm.initial(this, (obj_machinery_sleeper s) => s.icon_state)), this);
            await base.close_machine(target, density_to_set);
            var mob_occupant = occupant as mob_living;
            if (mob_occupant != null && mob_occupant.stat != DEAD)
                to_chat(mob_occupant, Dm.text("[]", enter_message));
        }
        return null;
    }

    // tg: code/game/machinery/sleepers.dm:111
    public override async DmTask<object> emp_act(object severity = null, params object[] __extra)
    {
        object dot = await base.emp_act(severity, __extra);
        if (Dm.truthy(Dm.bitand(dot, EMP_PROTECT_SELF)))
            return dot;
        if (Dm.truthy(is_operational) && occupant != null)
            await open_machine();
        return dot;
    }

    // tg: code/game/machinery/sleepers.dm:118
    public override async DmTask<object> mouse_drop_receive(atom dropped = null, mob user = null, object @params = null)
    {
        if (!iscarbon(dropped))
            return null;
        await close_machine(dropped as atom_movable);
        return null;
    }

    // tg: code/game/machinery/sleepers.dm:123
    public override async DmTask<object> screwdriver_act(mob_living user = null, obj_item tool = null)
    {
        await DmTask.CompletedTask;
        if (occupant != null)
        {
            to_chat(user, span_warning(I18n.T("[] is currently occupied!", this)));
            return ITEM_INTERACT_BLOCKING;
        }
        if (Dm.truthy(state_open))
        {
            to_chat(user, Dm.truthy(panel_open)
                ? span_warning(I18n.T("[] must be closed to close its maintenance hatch!", this))
                : span_warning(I18n.T("[] must be closed to open its maintenance hatch!", this)));
            return ITEM_INTERACT_BLOCKING;
        }
        return default_deconstruction_screwdriver(user, tool);
    }

    // tg: code/game/machinery/sleepers.dm:132
    public override async DmTask<object> wrench_act(mob_living user = null, obj_item tool = null)
    {
        return await default_change_direction_wrench(user, tool);
    }

    // tg: code/game/machinery/sleepers.dm:135
    public override async DmTask<object> crowbar_act(mob_living user = null, obj_item tool = null)
    {
        return await default_pry_open(user, tool, deconstruct_on_fail: TRUE);
    }

    // tg: code/game/machinery/sleepers.dm:138
    public override object can_crowbar_pry_open()
    {
        return Dm.num(!Dm.truthy(state_open) && !Dm.truthy(panel_open));
    }

    // tg: code/game/machinery/sleepers.dm:141
    public override object ui_state(mob user = null)
    {
        if (!Dm.truthy(controls_inside))
            return GLOB.notcontained_state;
        return GLOB.default_state;
    }

    // tg: code/game/machinery/sleepers.dm:146
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "Sleeper", name);
            await ui.open();
        }
        return null;
    }

    // tg: code/game/machinery/sleepers.dm:152
    public override async DmTask<object> click_alt(mob user = null, params object[] __extra)
    {
        if (Dm.truthy(state_open))
            await close_machine();
        else
            await open_machine();
        return CLICK_ACTION_SUCCESS;
    }

    // tg: code/game/machinery/sleepers.dm:159
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        Dm.append(ref dot, Dm.truthy(state_open)
            ? span_notice(I18n.T("Alt-click [] to close it.", this))
            : span_notice(I18n.T("Alt-click [] to open it.", this)));
        return dot;
    }

    // tg: code/game/machinery/sleepers.dm:163
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        Waiting.NoSleep(use_energy(idle_power_usage));
        return null;
    }

    // tg: code/game/machinery/sleepers.dm:166
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        data["occupied"] = occupant != null ? TRUE : FALSE;
        data["open"] = state_open;

        DmList chems = Dm.list();
        data["chems"] = chems;
        foreach (object chem in Dm.each(available_chems))
        {
            // tg reads the reagent's datum in GLOB.chemical_reagents_list for its name and type; that list is built only on its
            // first read (DV309), so the name comes from the type's initial value and the id is the type itself
            Dm.append(ref chems, Dm.list(Dm.list(
                Dm.kv("name", Dm.initial(chem as Type, (datum_reagent R) => R.name)),
                Dm.kv("id", chem),
                Dm.kv("allowed", chem_allowed(chem)))));
        }

        DmList occupant_data = Dm.list();
        data["occupant"] = occupant_data;
        var mob_occupant = occupant as mob_living;
        if (mob_occupant != null)
        {
            occupant_data["name"] = mob_occupant.name;
            // tg's switch on stat (sleepers.dm:185) is overwritten by the chain below in every case, so only the chain is kept.
            if (mob_occupant.stat == DEAD)
            {
                occupant_data["stat"] = "Dead";
                occupant_data["statstate"] = "bad";
            }
            else if (mob_occupant.stat == HARD_CRIT || mob_occupant.stat == SOFT_CRIT)
            {
                occupant_data["stat"] = "Critical";
                occupant_data["statstate"] = mob_occupant.stat == HARD_CRIT ? "bad" : "average";
            }
            else if (IS_UNCONSCIOUS(mob_occupant))
            {
                occupant_data["stat"] = "Unconscious";
                occupant_data["statstate"] = "average";
            }
            else
            {
                occupant_data["stat"] = "Stable";
                occupant_data["statstate"] = "good";
            }

            occupant_data["health"] = mob_occupant.health;
            occupant_data["maxHealth"] = mob_occupant.maxHealth;
            occupant_data["minHealth"] = mob_occupant.dead_threshold;
            occupant_data["bruteLoss"] = mob_occupant.get_brute_loss();
            occupant_data["oxyLoss"] = mob_occupant.get_oxy_loss();
            occupant_data["toxLoss"] = mob_occupant.get_tox_loss();
            occupant_data["fireLoss"] = mob_occupant.get_fire_loss();
            occupant_data["brainLoss"] = mob_occupant.get_organ_loss(ORGAN_SLOT_BRAIN);
            DmList reagents_data = Dm.list();
            occupant_data["reagents"] = reagents_data;
            if (mob_occupant.reagents is datum_reagents holder && holder.reagent_list?.len > 0)
            {
                foreach (datum_reagent R in Dm.each<datum_reagent>(holder.reagent_list))
                {
                    if (Dm.truthy(Dm.bitand(R.chemical_flags, REAGENT_INVISIBLE))) //Don't show hidden chems
                        continue;
                    Dm.append(ref reagents_data, Dm.list(Dm.list(
                        Dm.kv("name", R.name),
                        Dm.kv("volume", R.volume))));
                }
            }
        }

        return data;
    }

    // tg: code/game/machinery/sleepers.dm:235
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;

        var mob_occupant = occupant as mob_living;
        switch (Dm.str(action))
        {
            case "door":
                if (Dm.truthy(state_open))
                    await close_machine();
                else
                    await open_machine();
                dot = TRUE;
                break;
            case "inject":
                Type chem = Dm.text2path(Dm.str(@params?["chem"]));
                if (!Dm.truthy(is_operational) || mob_occupant == null || chem == null)
                    return dot;
                if (mob_occupant.health < min_health && !ispath(chem, typeof(datum_reagent_medicine_epinephrine)))
                    return dot;
                if (Dm.truthy(await inject_chem(chem, usr)))
                {
                    dot = TRUE;
                    if (Dm.truthy(Dm.bitand(obj_flags, EMAGGED)) && prob(5))
                        to_chat(usr, span_warning(I18n.T("Chemical system re-route detected, results may not be as expected!")));
                }
                break;
        }
        return dot;
    }

    // tg: code/game/machinery/sleepers.dm:259
    public override async DmTask<object> emag_act(mob user = null, obj_item_card_emag emag_card = null, params object[] __extra)
    {
        await DmTask.CompletedTask;
        if (Dm.truthy(Dm.bitand(obj_flags, EMAGGED)))
            return FALSE;

        balloon_alert(user, I18n.T("interface scrambled"));
        obj_flags = Dm.bitor(obj_flags, EMAGGED);

        DmList av_chem = available_chems.Copy();
        foreach (object chem in Dm.each(av_chem))
            chem_buttons[chem] = pick_n_take(av_chem); //no dupes, allow for random buttons to still be correct
        return TRUE;
    }

    // tg: code/game/machinery/sleepers.dm:271
    public virtual async DmTask<object> inject_chem(object chem = null, mob user = null)
    {
        if (Dm.@in(chem, available_chems) && Dm.truthy(chem_allowed(chem)))
        {
            //emag effect kicks in here so that the "intended" chem is used for all checks, for extra FUUU
            await (occupant.reagents as datum_reagents).add_reagent(chem_buttons[chem], 10);
            if (user != null)
                log_combat(user, occupant, Dm.text("injected [] into", chem), addition: Dm.text("via []", this));
            return TRUE;
        }
        return null;
    }

    // tg: code/game/machinery/sleepers.dm:278
    public virtual object chem_allowed(object chem = null)
    {
        var mob_occupant = occupant as mob_living;
        if (mob_occupant == null || mob_occupant.reagents is not datum_reagents holder)
            return null;
        bool amount = Dm.num(holder.get_reagent_amount(chem)) + 10 <= 20 * efficiency;
        bool occ_health = mob_occupant.health > min_health || Equals(chem, typeof(datum_reagent_medicine_epinephrine));
        return Dm.num(amount && occ_health);
    }

    // tg: code/game/machinery/sleepers.dm:286
    public virtual void reset_chem_buttons()
    {
        obj_flags = Dm.bitand(obj_flags, ~EMAGGED);
        LAZYINITLIST(ref chem_buttons);
        foreach (object chem in Dm.each(available_chems))
            chem_buttons[chem] = chem;
    }
}

// tg: code/game/machinery/sleepers.dm:323
public partial class obj_machinery_sleeper_party : obj_machinery_sleeper
{
    // tg: code/game/machinery/sleepers.dm:360
    public override async DmTask<object> inject_chem(object chem = null, mob user = null)
    {
        var holder_of_occupant = occupant.reagents as datum_reagents;
        if (Dm.truthy(Dm.bitand(obj_flags, EMAGGED)))
            await holder_of_occupant.add_reagent(typeof(datum_reagent_toxin_leadacetate), 4);
        else if (prob(20)) //You're injecting chemicals into yourself from a recalled, decrepit medical machine. What did you expect?
            await holder_of_occupant.add_reagent(typeof(datum_reagent_toxin_leadacetate), rand(1, 3));
        if (Dm.@in(chem, spray_chems))
        {
            var holder = Dm.@new<datum_reagents>();
            await holder.add_reagent(chem_buttons[chem], 10); //I hope this is the correct way to do this.
            await holder.trans_to(occupant, 10, methods: VAPOR);
            playsound(loc as atom, Dm.resource("sound/effects/spray2.ogg"), 50, TRUE, -6);
            if (user != null)
                log_combat(user, occupant, Dm.text("sprayed [] into", chem), addition: Dm.text("via []", this));
            return TRUE;
        }
        return await base.inject_chem(chem, user);
    }
}

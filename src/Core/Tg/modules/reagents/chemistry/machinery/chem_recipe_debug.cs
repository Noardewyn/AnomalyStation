// Translated from tgstation (snapshot 1d99bd7f): code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Collections.Immutable;
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the admins' chemical reaction tester and its ChemRecipeDebug window.
// DEVIATION(DV1051): the tester is for admins, so every act of its window is held to R_DEBUG (the machine takes anyone's ui otherwise; tg's
// state is the default one); the values the window sends are numbers within a bound; `required_container` of the generated var block is a type
// (the var that holds the reaction's default container), and the tester's own made container is `required_container_item`; the soup pot's
// ingredients and a reaction without a result are as tg's; a "Next Reaction" that runs past the end starts again at the first (tg's index
// reaches 0, which is no entry); an act that has no reaction to work on is refused (tg runtimes).

public partial class obj_machinery_chem_recipe_debug : obj_machinery
{
    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:4
    private const int USE_REACTION_TEMPERATURE = 0;
    private const int USE_USER_TEMPERATURE = 1;
    private const int USE_MINIMUM_TEMPERATURE = 2;
    private const int USE_OPTIMAL_TEMPERATURE = 3;
    private const int USE_OVERHEAT_TEMPERATURE = 4;
    private const int PLAY_NEXT_REACTION = 0;
    private const int PLAY_PREVIOUS_REACTION = 1;
    private const int PLAY_USER_REACTION = 2;
    /// Maximum volume of reagents this machine & its required container can hold
    private const int MAXIMUM_HOLDER_VOLUME = 9000;

    /// The largest value an edit of a reaction or of the environment takes.
    private const float CHEM_DEBUG_MAX_VALUE = 100000;

    /// The container the tester made for the reaction under test (the generated var `required_container` is a type).
    public obj_item_reagent_containers required_container_item;

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:51  var/static/list/all_reaction_list (rules 10.6: a TgState field)
    private static ref DmList all_reaction_list => ref TgState.Current.chem_recipe_debug__all_reaction_list;

    // the ui names of the reaction vars an edit reaches (tg's ui_to_var, with the field each names)
    private static readonly System.Collections.Immutable.ImmutableArray<(string Label, Func<datum_chemical_reaction, float> Get, Action<datum_chemical_reaction, float> Set)> Vars = new (string Label, Func<datum_chemical_reaction, float> Get, Action<datum_chemical_reaction, float> Set)[]
    {
        ("Required Temp", r => r.required_temp, (r, v) => r.required_temp = v),
        ("Optimal Temp", r => r.optimal_temp, (r, v) => r.optimal_temp = v),
        ("Overheat Temp", r => r.overheat_temp, (r, v) => r.overheat_temp = v),
        ("Optimal Min Ph", r => r.optimal_ph_min, (r, v) => r.optimal_ph_min = v),
        ("Optimal Max Ph", r => r.optimal_ph_max, (r, v) => r.optimal_ph_max = v),
        ("Ph Range", r => r.determin_ph_range, (r, v) => r.determin_ph_range = v),
        ("Temp Exp Factor", r => r.temp_exponent_factor, (r, v) => r.temp_exponent_factor = v),
        ("Ph Exp Factor", r => r.ph_exponent_factor, (r, v) => r.ph_exponent_factor = v),
        ("Thermic Constant", r => r.thermic_constant, (r, v) => r.thermic_constant = v),
        ("H Ion Release", r => r.H_ion_release, (r, v) => r.H_ion_release = v),
        ("Rate Up Limit", r => r.rate_up_lim, (r, v) => r.rate_up_lim = v),
        ("Purity Min", r => r.purity_min, (r, v) => r.purity_min = v),
    }.ToImmutableArray();

    // the initial value of a reaction var (tg's initial(edit_reaction.var))
    private static readonly System.Collections.Immutable.ImmutableArray<Func<datum_chemical_reaction, float>> Initials = new Func<datum_chemical_reaction, float>[]
    {
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.required_temp),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.optimal_temp),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.overheat_temp),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.optimal_ph_min),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.optimal_ph_max),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.determin_ph_range),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.temp_exponent_factor),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.ph_exponent_factor),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.thermic_constant),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.H_ion_release),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.rate_up_lim),
        r => Dm.initial(r.GetType(), (datum_chemical_reaction p) => p.purity_min),
    }.ToImmutableArray();

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:70
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);

        create_reagents(MAXIMUM_HOLDER_VOLUME);
        target_reagents = reagents as datum_reagents;
        RegisterSignal(reagents as datum, COMSIG_REAGENTS_REACTION_STEP, nameof(on_reaction_step));
        register_context();

        if (all_reaction_list == null)
        {
            all_reaction_list = Dm.list();
            foreach (object reaction in Dm.each(GLOB.chemical_reactions_list))
            {
                var datum = GLOB.chemical_reactions_list[reaction] as datum_chemical_reaction;
                if (datum != null)
                    all_reaction_list[extract_reaction_name(datum)] = datum;
            }
        }
        return dot;
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:84
    public override object Destroy(float? force = null)
    {
        reactions_to_test.Cut();
        target_reagents = null;
        edit_reaction = null;
        QDEL_NULL(ref container);
        QDEL_NULL(ref required_container_item);
        return base.Destroy(force);
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:91
    public override object add_context(atom source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        object dot = base.add_context(source, context, held_item, user);
        if (held_item == null || Dm.truthy(Dm.bitand(held_item.item_flags, ABSTRACT)) || Dm.truthy(Dm.bitand(held_item.flags_1, HOLOGRAM_1)))
            return NONE;

        if (!QDELETED(container))
        {
            if (is_reagent_container(held_item) && Dm.truthy(held_item.is_open_container()))
            {
                context[SCREENTIP_CONTEXT_LMB] = "Replace container";
                return CONTEXTUAL_SCREENTIP_SET;
            }
        }
        else if (is_reagent_container(held_item) && Dm.truthy(held_item.is_open_container()))
        {
            context[SCREENTIP_CONTEXT_LMB] = "Insert container";
            return CONTEXTUAL_SCREENTIP_SET;
        }
        return dot;
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:100
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        if (!QDELETED(container))
            Dm.append(dot, span_notice(Dm.text("A container of [] capacity is inside.", Dm.text("[]u", (container.reagents as datum_reagents).maximum_volume))));
        else
            Dm.append(dot, span_notice("No container is present. A new will be created when ejecting."));
        return dot;
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:107
    public override async DmTask<object> Exited(atom_movable gone = null, object direction = null)
    {
        object dot = await base.Exited(gone, direction);
        if (gone == container)
            container = null;
        return dot;
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:112
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item held_item = null, DmList modifiers = null, params object[] __extra)
    {
        if (Dm.truthy(Dm.bitand(held_item.item_flags, ABSTRACT)) || Dm.truthy(Dm.bitand(held_item.flags_1, HOLOGRAM_1)))
            return NONE;

        if (is_reagent_container(held_item) && Dm.truthy(held_item.is_open_container()))
        {
            if (!QDELETED(container))
                await try_put_in_hand(container, user);
            if (!Dm.truthy(await user.transferItemToLoc(held_item, this)))
                return ITEM_INTERACT_FAILURE;
            container = held_item as obj_item_reagent_containers;
            return ITEM_INTERACT_SUCCESS;
        }
        return NONE;
    }

    /// Extracts a human readable name for this chemical reaction
    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:131
    public virtual string extract_reaction_name(datum_chemical_reaction reaction = null)
    {
        string reaction_name = Dm.text("[]", reaction);
        reaction_name = copytext(reaction_name, findlasttext(reaction_name, "/") + 1);
        reaction_name = Dm.str(replacetext(reaction_name, "_", " "));
        return Dm.str(full_capitalize(reaction_name));
    }

    ///Retrives the target temperature to be imposed on the test reaction based on temp_mode
    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:142
    public virtual object decode_target_temperature()
    {
        if (temp_mode == USE_REACTION_TEMPERATURE)
            return null; //simply means don't alter the reaction temperature
        else if (temp_mode == USE_USER_TEMPERATURE)
            return forced_temp;
        else if (reactions_to_test.len > 0)
        {
            var test_reaction = reactions_to_test[current_reaction_index != 0 ? current_reaction_index : 1] as datum_chemical_reaction;
            switch ((int)temp_mode)
            {
                case USE_MINIMUM_TEMPERATURE:
                    return test_reaction.required_temp;
                case USE_OPTIMAL_TEMPERATURE:
                    return test_reaction.optimal_temp;
                case USE_OVERHEAT_TEMPERATURE:
                    return test_reaction.overheat_temp;
            }
        }
        return null;
    }

    /// Adjusts the temperature, ph & purity of the holder
    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:164
    public virtual void adjust_environment(object seconds_per_tick = null)
    {
        object target_temperature = decode_target_temperature();
        if (target_temperature != null)
            target_reagents.adjust_thermal_energy((Dm.num(target_temperature) - target_reagents.chem_temp) * 0.4f * Dm.num(seconds_per_tick) * Dm.num(target_reagents.heat_capacity()));

        if (Dm.truthy(use_forced_purity))
            target_reagents.set_all_reagents_purity(forced_purity);

        if (Dm.truthy(use_forced_ph))
        {
            foreach (datum_reagent reagent in Dm.each_cast<datum_reagent>(target_reagents.reagent_list))
                reagent.ph = clamp(forced_ph, CHEMICAL_MIN_PH, CHEMICAL_MAX_PH);
        }

        Waiting.NoSleep(target_reagents.update_total());
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:182
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (!Dm.truthy(target_reagents.is_reacting))
        {
            adjust_environment(seconds_per_tick);
            Waiting.NoSleep(target_reagents.handle_reactions());
        }

        //send updates to ui. faster than SStgui.update_uis
        foreach (datum_tgui ui in Dm.each<datum_tgui>(open_uis))
            Waiting.NoSleep(ui.send_update());
        return null;
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:192
    [SignalHandler]
    public virtual void on_reaction_step(datum_reagents holder = null, object num_reactions = null, object seconds_per_tick = null)
    {
        adjust_environment(seconds_per_tick);

        //send updates to ui. faster than SStgui.update_uis
        foreach (datum_tgui ui in Dm.each<datum_tgui>(open_uis))
            Waiting.NoSleep(ui.send_update());
    }

    // the index of a ui reaction var in Vars, or -1 (tg's decode_var, which gives the var name)
    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:204
    private int decode_var(object variable)
    {
        if (edit_reaction == null || variable is not string label)
            return -1;
        for (int i = 0; i < Vars.Length; i++)
        {
            if (Vars[i].Label == label)
                return i;
        }
        return -1;
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:232
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "ChemRecipeDebug", name);
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:238
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_DEBUG);
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:238
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList dot = Dm.list();

        dot["forced_temp"] = forced_temp;
        dot["temp_mode"] = temp_mode;
        dot["forced_ph"] = forced_ph;
        dot["use_forced_ph"] = use_forced_ph;
        dot["forced_purity"] = forced_purity;
        dot["use_forced_purity"] = use_forced_purity;
        dot["volume_multiplier"] = volume_multiplier;

        datum_chemical_reaction current_reaction = null;
        if (reactions_to_test.len > 0)
            current_reaction = reactions_to_test[current_reaction_index != 0 ? current_reaction_index : 1] as datum_chemical_reaction;
        if (current_reaction == null)
            dot["current_reaction_name"] = "N/A";
        else
            dot["current_reaction_name"] = extract_reaction_name(current_reaction);
        dot["current_reaction_mode"] = current_reaction_mode;

        DmList active_reactions = Dm.list();
        float flashing = DISABLE_FLASHING; //for use with alertAfter - since there is no alertBefore, I set the after to 0 if true, or to the max value if false
        foreach (datum_equilibrium equilibrium in Dm.each_cast<datum_equilibrium>(target_reagents.reaction_list))
        {
            if (!Dm.truthy(length(equilibrium.reaction.results)))//Incase of no result reactions
                continue;
            var reagent = target_reagents.has_reagent(equilibrium.reaction.results[1]) as datum_reagent; //Reactions are named after their primary products
            if (reagent == null)
                continue;

            //check for danger levels primirarly overheating
            bool overheat = false;
            bool danger = false;
            float purity_alert = 2; //same as flashing
            if (reagent.purity < equilibrium.reaction.purity_min)
            {
                purity_alert = ENABLE_FLASHING;//Because 0 is seen as null
                danger = true;
            }
            if (flashing != ENABLE_FLASHING)//So that the pH meter flashes for ANY reactions out of optimal
            {
                if (equilibrium.reaction.optimal_ph_min > target_reagents.ph || equilibrium.reaction.optimal_ph_max < target_reagents.ph)
                    flashing = ENABLE_FLASHING;
            }
            if (Dm.truthy(equilibrium.reaction.is_cold_recipe))
            {
                if (equilibrium.reaction.overheat_temp > target_reagents.chem_temp && equilibrium.reaction.overheat_temp != NO_OVERHEAT)
                {
                    danger = true;
                    overheat = true;
                }
            }
            else
            {
                if (equilibrium.reaction.overheat_temp < target_reagents.chem_temp)
                {
                    danger = true;
                    overheat = true;
                }
            }

            //create ui data
            Dm.append(ref active_reactions, Dm.list(Dm.list(
                Dm.kv("name", reagent.name),
                Dm.kv("danger", danger ? TRUE : FALSE),
                Dm.kv("overheat", overheat ? TRUE : FALSE),
                Dm.kv("purityAlert", purity_alert),
                Dm.kv("quality", equilibrium.reaction_quality),
                Dm.kv("inverse", reagent.inverse_chem_val),
                Dm.kv("minPure", equilibrium.reaction.purity_min),
                Dm.kv("reactedVol", equilibrium.reacted_vol),
                Dm.kv("targetVol", round(equilibrium.target_vol, 1)))));

            //additional data for competitive reactions
            if (Dm.truthy(Dm.bitand(equilibrium.reaction.reaction_flags, REACTION_COMPETITIVE))) //We have a compeitive reaction - concatenate the results for the different reactions
            {
                foreach (DmList entry in Dm.each_cast<DmList>(active_reactions))
                {
                    if (Dm.eq(entry["name"], reagent.name)) //If we have multiple reaction methods for the same result - combine them
                    {
                        entry["reactedVol"] = equilibrium.reacted_vol;
                        entry["targetVol"] = round(equilibrium.target_vol, 1);//Use the first result reagent to name the reaction detected
                        entry["quality"] = (Dm.num(entry["quality"]) + equilibrium.reaction_quality) / 2;
                    }
                }
            }
        }
        dot["activeReactions"] = active_reactions;

        dot["isFlashing"] = flashing;
        dot["isReacting"] = target_reagents.is_reacting;

        DmList reaction_data = null;
        if (edit_reaction != null)
        {
            string reaction_name;
            if (Dm.truthy(length(edit_reaction.results))) //soups can have no results
            {
                var reagent_type = edit_reaction.results[1] as Type;
                reaction_name = Dm.str(Dm.initial(reagent_type, (datum_reagent p) => p.name));
            }
            else
                reaction_name = Dm.text("[]", edit_reaction);
            int at = decode_var(edit_var);
            reaction_data = Dm.list(
                Dm.kv("name", reaction_name),
                Dm.kv("editVar", edit_var),
                Dm.kv("editValue", at >= 0 ? Vars[at].Get(edit_reaction) : null));
        }
        dot["editReaction"] = reaction_data;

        DmList beaker_data = null;
        if (!QDELETED(container) || Dm.truthy(target_reagents.total_volume))
        {
            beaker_data = Dm.list();
            beaker_data["maxVolume"] = target_reagents.maximum_volume;
            beaker_data["pH"] = round(target_reagents.ph, 0.01f);
            beaker_data["currentVolume"] = target_reagents.total_volume;
            beaker_data["currentTemp"] = round(target_reagents.chem_temp, 1);
            beaker_data["purity"] = round(Dm.num(target_reagents.get_average_purity()), 0.001f);
            DmList beakerContents = Dm.list();
            if (Dm.truthy(length(target_reagents.reagent_list)))
            {
                foreach (datum_reagent reagent in Dm.each_cast<datum_reagent>(target_reagents.reagent_list))
                    Dm.append(ref beakerContents, Dm.list(Dm.list(Dm.kv("name", reagent.name), Dm.kv("volume", round(Dm.num(reagent.volume), (float)CHEMICAL_VOLUME_ROUNDING)))));
            }

            //as of now we only decode soup pots. If more exotic containers are made make sure to add them here
            if (!QDELETED(required_container_item) && required_container_item is obj_item_reagent_containers_cup_soup_pot pot)
            {
                foreach (obj_item item in Dm.each_cast<obj_item>(pot.added_ingredients))
                {
                    //increment count if item already exists
                    bool entry_found = false;
                    foreach (DmList entry in Dm.each_cast<DmList>(beakerContents))
                    {
                        if (Dm.eq(entry["name"], item.name))
                        {
                            entry["volume"] = Dm.num(entry["volume"]) + 1;
                            entry_found = true;
                            break;
                        }
                    }
                    //new entry if non existent
                    if (!entry_found)
                        Dm.append(ref beakerContents, Dm.list(Dm.list(Dm.kv("name", item.name), Dm.kv("volume", 1))));
                }
            }

            beaker_data["contents"] = beakerContents;
        }
        dot["beaker"] = beaker_data;

        await DmTask.CompletedTask;
        return dot;
    }

    // a number a window sent, within the bound, or null
    private static float? number_of(object value)
    {
        float? number = light_debug_number(value);
        return number != null ? clamp(number.Value, -CHEM_DEBUG_MAX_VALUE, CHEM_DEBUG_MAX_VALUE) : null;
    }

    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:313
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        // the state checks the rights when the window updates, not at an act that comes after a deadmin
        if (!Dm.truthy(check_rights_for(ui.user.client, R_DEBUG)))
            return null;

        switch (Dm.str(action))
        {
            case "forced_temp":
            {
                float? target = number_of(@params["target"]);
                if (target == null)
                    return null;
                forced_temp = target.Value;
                return TRUE;
            }

            case "temp_mode":
            {
                switch (Dm.str(@params["target"]))
                {
                    case "Reaction Temp":
                        temp_mode = USE_REACTION_TEMPERATURE;
                        return TRUE;
                    case "Forced Temp":
                        temp_mode = USE_USER_TEMPERATURE;
                        return TRUE;
                    case "Minimum Temp":
                        temp_mode = USE_MINIMUM_TEMPERATURE;
                        return TRUE;
                    case "Optimal Temp":
                        temp_mode = USE_OPTIMAL_TEMPERATURE;
                        return TRUE;
                    case "Overheat Temp":
                        temp_mode = USE_OVERHEAT_TEMPERATURE;
                        return TRUE;
                }
                return null;
            }

            case "forced_ph":
            {
                float? target = number_of(@params["target"]);
                if (target == null)
                    return null;
                forced_ph = target.Value;
                return TRUE;
            }

            case "toggle_forced_ph":
                use_forced_ph = Dm.truthy(use_forced_ph) ? FALSE : TRUE;
                return TRUE;

            case "forced_purity":
            {
                float? target = number_of(@params["target"]);
                if (target == null)
                    return null;
                forced_purity = target.Value;
                return TRUE;
            }

            case "toggle_forced_purity":
                use_forced_purity = Dm.truthy(use_forced_purity) ? FALSE : TRUE;
                return TRUE;

            case "volume_multiplier":
            {
                float? target = number_of(@params["target"]);
                if (target == null)
                    return null;
                volume_multiplier = target.Value;
                return TRUE;
            }

            case "pick_reaction":
            {
                object mode = await tgui_alert(ui.user, "Play all or a specific reaction?", "Select Reaction", Dm.list("All", "Specific"));
                if (!Dm.truthy(check_rights_for(ui.user.client, R_DEBUG)))
                    return null;
                if (Dm.eq(mode, "All"))
                {
                    reactions_to_test.Cut();
                    foreach (object reaction in Dm.each(all_reaction_list))
                        Dm.append(ref reactions_to_test, all_reaction_list[reaction]);
                    current_reaction_index = 0;
                    return TRUE;
                }

                object selected_reaction = await tgui_input_list(ui.user, "Select Reaction", "Reaction", all_reaction_list);
                if (!Dm.truthy(selected_reaction) || !Dm.truthy(check_rights_for(ui.user.client, R_DEBUG)))
                    return null;

                var reaction_chosen = all_reaction_list[selected_reaction] as datum_chemical_reaction;
                if (reaction_chosen == null)
                    return null;

                reactions_to_test.Cut();
                Dm.append(ref reactions_to_test, reaction_chosen);
                current_reaction_index = 0;
                return TRUE;
            }

            case "reaction_mode":
            {
                switch (Dm.str(@params["target"]))
                {
                    case "Next Reaction":
                        current_reaction_mode = PLAY_NEXT_REACTION;
                        return TRUE;
                    case "Previous Reaction":
                        current_reaction_mode = PLAY_PREVIOUS_REACTION;
                        return TRUE;
                    case "Pick Reaction":
                        current_reaction_mode = PLAY_USER_REACTION;
                        return TRUE;
                }
                return null;
            }

            case "start_reaction":
            {
                datum_chemical_reaction test_reaction = null;

                //pick the reaction based on the reaction mode
                float len = reactions_to_test.len;
                if (len > 1)
                {
                    switch ((int)current_reaction_mode)
                    {
                        case PLAY_NEXT_REACTION:
                            current_reaction_index = (current_reaction_index % len) + 1;
                            break;
                        case PLAY_PREVIOUS_REACTION:
                            current_reaction_index = Math.Max(current_reaction_index - 1, 1);
                            break;
                        case PLAY_USER_REACTION:
                        {
                            DmList reaction_names = Dm.list();
                            foreach (datum_chemical_reaction reaction in Dm.each_cast<datum_chemical_reaction>(reactions_to_test))
                                Dm.append(ref reaction_names, extract_reaction_name(reaction));
                            if (!Dm.truthy(length(reaction_names)))
                                return null;

                            object selected_reaction = await tgui_input_list(ui.user, "Select Reaction", "Reaction", reaction_names);
                            if (!Dm.truthy(selected_reaction) || !Dm.truthy(check_rights_for(ui.user.client, R_DEBUG)))
                                return null;
                            for (float i = 1; i <= length(reaction_names); i++)
                            {
                                if (Dm.eq(selected_reaction, reaction_names[i]))
                                {
                                    current_reaction_index = i;
                                    break;
                                }
                            }
                            break;
                        }
                    }
                    if (current_reaction_index < 1 || current_reaction_index > len)
                        current_reaction_index = 1;
                    test_reaction = reactions_to_test[current_reaction_index] as datum_chemical_reaction;
                }
                else if (len == 1)
                {
                    current_reaction_index = 1;
                    test_reaction = reactions_to_test[1] as datum_chemical_reaction;
                }
                if (test_reaction == null)
                    return null;

                //clear the previous reaction stuff
                await target_reagents.force_stop_reacting();
                await target_reagents.clear_reagents();

                //If the reaction requires a specific container initialize & do other stuff accordingly
                target_reagents = reagents as datum_reagents;
                if (!QDELETED(required_container_item))
                {
                    UnregisterSignal(required_container_item.reagents as datum, COMSIG_REAGENTS_REACTION_STEP);
                    QDEL_NULL(ref required_container_item);
                }
                if (test_reaction.required_container != null)
                {
                    required_container_item = await Dm.new_async(test_reaction.required_container, this) as obj_item_reagent_containers;
                    required_container_item.create_reagents(MAXIMUM_HOLDER_VOLUME);
                    target_reagents = required_container_item.reagents as datum_reagents;
                    RegisterSignal(target_reagents, COMSIG_REAGENTS_REACTION_STEP, nameof(on_reaction_step));
                }

                //append everything required
                DmList reagent_list = Dm.list();
                if (Dm.truthy(length(test_reaction.required_catalysts)))
                    Dm.append(ref reagent_list, test_reaction.required_catalysts);
                if (Dm.truthy(length(test_reaction.required_reagents)))
                    Dm.append(ref reagent_list, test_reaction.required_reagents);
                //now add the required reagents
                object target_temperature;
                switch ((int)temp_mode)
                {
                    case USE_REACTION_TEMPERATURE:
                        target_temperature = DEFAULT_REAGENT_TEMPERATURE;
                        break;
                    default:
                        target_temperature = decode_target_temperature();
                        break;
                }
                foreach (object _reagent in Dm.each(reagent_list))
                {
                    float vol_mul = volume_multiplier;
                    if (Dm.truthy(length(test_reaction.required_catalysts)) && Dm.truthy(test_reaction.required_catalysts[_reagent]))
                        vol_mul = 1; //catalysts don't need to be present in large amounts

                    //add the required reagents with the precise conditions
                    await target_reagents.add_reagent(
                        _reagent,
                        Dm.num(reagent_list[_reagent]) * vol_mul,
                        reagtemp: target_temperature == null ? null : Dm.num(target_temperature),
                        added_purity: Dm.truthy(use_forced_purity) ? forced_purity : null,
                        added_ph: Dm.truthy(use_forced_ph) ? forced_ph : null,
                        no_react: TRUE);
                }

                //add solid ingredients for soups
                if (test_reaction is datum_chemical_reaction_food_soup soup_reaction && required_container_item is obj_item_reagent_containers_cup_soup_pot pot)
                {
                    foreach (object item in Dm.each(soup_reaction.required_ingredients))
                    {
                        // a bound on what an admin's reaction asks for (the recipes' own lists are a handful of items)
                        for (float i = 1; i <= Math.Min(Dm.num(soup_reaction.required_ingredients[item]), 50); i++)
                            LAZYADD(ref pot.added_ingredients, await Dm.new_async(item as Type, pot));
                    }
                }

                await target_reagents.handle_reactions();
                return TRUE;
            }

            case "edit_reaction":
            {
                object selected_reaction = await tgui_input_list(ui.user, "Select Reaction", "Reaction", all_reaction_list);
                if (!Dm.truthy(selected_reaction) || !Dm.truthy(check_rights_for(ui.user.client, R_DEBUG)))
                    return null;

                var reaction = all_reaction_list[selected_reaction] as datum_chemical_reaction;
                if (reaction == null)
                    return null;

                edit_reaction = reaction;
                edit_var = "Required Temp";
                return TRUE;
            }

            case "edit_var":
            {
                object target = @params["target"];
                if (target == null || decode_var(target) < 0)
                    return null;
                edit_var = Dm.str(target);
                return TRUE;
            }

            case "edit_value":
            {
                float? target = number_of(@params["target"]);
                int at = decode_var(edit_var);
                if (target == null || at < 0)
                    return null;
                Vars[at].Set(edit_reaction, target.Value);
                return TRUE;
            }

            case "reset_value":
            {
                int at = decode_var(edit_var);
                if (at < 0)
                    return null;
                Vars[at].Set(edit_reaction, Initials[at](edit_reaction));
                return TRUE;
            }

            case "export":
            {
                if (edit_reaction == null)
                    return null;
                string export = Dm.str(Dm.text("[]\n", edit_reaction));
                export += Dm.str(Dm.text("\tis_cold_recipe = []\n", edit_reaction.is_cold_recipe));
                foreach ((string label, Func<datum_chemical_reaction, float> get, _) in Vars)
                    export += Dm.str(Dm.text("\t[] = []\n", var_name_of(label), get(edit_reaction)));

                string dest = Dm.str(Dm.text("[]/chem_parse.txt", GLOB.log_directory));
                text2file(export, dest);
                await tgui_alert(ui.user, Dm.text("Saved to []", dest));
                return null;
            }

            case "eject":
            {
                //initialize a new container for us
                if (QDELETED(container))
                {
                    if (QDELETED(required_container_item))
                        container = await Dm.new_async(typeof(obj_item_reagent_containers_cup_beaker_bluespace), this) as obj_item_reagent_containers;
                    else
                        container = await Dm.new_async(required_container_item.GetType(), this) as obj_item_reagent_containers;
                }

                //transfer all reagents & ingredients if we are using a soup pot
                await (container.reagents as datum_reagents).clear_reagents();
                await target_reagents.trans_to(container, target_reagents.total_volume);
                if (container is obj_item_reagent_containers_cup_soup_pot pot && required_container_item is obj_item_reagent_containers_cup_soup_pot holder)
                {
                    foreach (obj_item item in Dm.each_cast<obj_item>(pot.added_ingredients).ToList())
                        qdel(item);
                    foreach (obj_item item in Dm.each_cast<obj_item>(holder.added_ingredients).ToList())
                    {
                        await item.forceMove(pot);
                        LAZYADD(ref pot.added_ingredients, item);
                    }
                }
                await try_put_in_hand(container, ui.user as mob_living);

                return TRUE;
            }
        }
        return null;
    }

    // the var name of a ui label (tg's ui_to_var)
    private static string var_name_of(string label) => label switch
    {
        "Required Temp" => "required_temp", "Optimal Temp" => "optimal_temp", "Overheat Temp" => "overheat_temp", "Optimal Min Ph" => "optimal_ph_min",
        "Optimal Max Ph" => "optimal_ph_max", "Ph Range" => "determin_ph_range", "Temp Exp Factor" => "temp_exponent_factor", "Ph Exp Factor" => "ph_exponent_factor",
        "Thermic Constant" => "thermic_constant", "H Ion Release" => "H_ion_release", "Rate Up Limit" => "rate_up_lim", _ => "purity_min",
    };
}

public sealed partial class TgState
{
    // tg: code/modules/reagents/chemistry/machinery/chem_recipe_debug.dm:51  var/static/list/all_reaction_list
    internal DmList chem_recipe_debug__all_reaction_list;
}

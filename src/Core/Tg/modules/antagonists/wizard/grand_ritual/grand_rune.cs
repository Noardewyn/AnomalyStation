// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/grand_rune.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class obj_effect_grand_rune : obj_effect
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:72
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        potency = __extra.Length > 0 ? Dm.num(__extra[0]) : 0;
        invoke_time = get_invoke_time();
        if (magic_words == null || magic_words.len == 0)
            magic_words = (DmList)Dm.pick(Dm.list(
                Dm.list("*scream", "*scream", "*scream"),
                Dm.list("Abra...", "Cadabra...", "Alakazam!"),
                Dm.list("Azarath!", "Metrion!", "Zinthos!!"),
                Dm.list("Bibbity!", "Bobbity!", "Boo!"),
                Dm.list("Bish", "Bash", "Bosh!"),
                Dm.list("Eenie... ", "Meenie... ", "Minie'Mo!!"),
                Dm.list("Esaelp!", "Ouy Knaht!", "Em Esucxe!!"),
                Dm.list("Fus", "Roh", "Dah!!"),
                Dm.list("git checkout origin master", "git reset --hard HEAD~2", "git push origin master --force!!"),
                Dm.list("Hocus Pocus!", "Flim Flam!", "Wabbajack!"),
                Dm.list("I wish I may...", "I wish I might...", "Have this wish I wish tonight!"),
                Dm.list("Klaatu!", "Barada!", "Nikto!!"),
                Dm.list("Let expanse contract!", "Let eon become instant!", "Throw wide the gates!!"),
                Dm.list("Levios!", "Graviole!", "Explomb!!"),
                Dm.list("Micrato", "Raepij", "Sathonich!"),
                Dm.list("Noctu!", "Orfei!", "Aude! Fraetor!"),
                Dm.list("Quas!", "Wex!", "Exort!"),
                Dm.list("Sim!", "Sala!", "Bim!"),
                Dm.list("Seven shadows cast, seven fates foretold!", "Let their words echo in your empty soul!", "Ruination is come!!"),
                Dm.list("Swiftcast! Hastega! Abjurer's Ward II! Extend IV! Tenser's Advanced Enhancement! Protection from Good! Enhance Effect III! Arcane Re...",
                    "...inforcement IV! Turn Vermin X! Protection from Evil II! Mage's Shield! Venerious's Mediocre Enhancement II! Expand Power! Banish Hu...",
                    "...nger II! Protection from Neutral! Surecastaga! Refresh! Refresh II! Sharpcast X! Aetherial Manipulation! Ley Line Absorption! Invoke Grand Ritual!!"),
                Dm.list("Ten!", "Chi!", "Jin!"),
                Dm.list("Ultimate School of Magic!", "Ultimate Ritual!", "Macrocosm!!"),
                Dm.list("Y-abbaa", "Dab'Bah", "Doom!!")
            ));
        var siliconImage = Dm.image(icon: "icons/effects/eldritch.dmi", loc: this);
        siliconImage.@override = TRUE;
        add_alt_appearance(typeof(datum_atom_hud_alternate_appearance_basic_silicons), "wizard_rune", siliconImage);
        announce_rune();
        ADD_TRAIT(this, TRAIT_MOPABLE, INNATE_TRAIT);
        return result;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:85
    public void announce_rune()
    {
        var areaName = (get_area(this) as area)?.name;
        if (potency >= GRAND_RITUAL_IMMINENT_FINALE_POTENCY)
            priority_announce(I18n.T("Major anomalous fluctuations to local spacetime detected in: [].", areaName), I18n.T("Anomaly Alert"));
        else if (potency >= GRAND_RITUAL_RUNES_WARNING_POTENCY)
            priority_announce(I18n.T("Unusual anomalous energy fluctuations detected in: [].", areaName), I18n.T("Anomaly Alert"));
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:94
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        var lines = await base.examine(user, __extra) as DmList;
        if (times_invoked >= 3)
            lines.Add(span_notice(I18n.T("Its power seems to have been expended.")));
        else if (Dm.truthy(user?.mind?.has_antag_datum(typeof(datum_antagonist_wizard))))
            lines.Add(span_notice(I18n.T("Invoke this rune [] more times to complete the ritual.", 3 - times_invoked)));
        return lines;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:103
    public override async DmTask<object> can_interact(mob user = null, float? require_adjacent_turf = null)
    {
        if (!Dm.truthy(await base.can_interact(user, require_adjacent_turf)))
            return FALSE;
        if (!Dm.truthy(user?.mind?.has_antag_datum(typeof(datum_antagonist_wizard))) || Dm.truthy(is_in_use) || times_invoked >= 3)
            return FALSE;
        return TRUE;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:115
    public override async DmTask<object> interact(mob user = null, params object[] __extra)
    {
        if (!Dm.truthy(await can_interact(user)))
            return FALSE;
        await base.interact(user, __extra);
        if (user is mob_living living)
            Waiting.WaitforFalse(invoke_rune(living));
        return TRUE;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:121
    public virtual async DmTask invoke_rune(mob_living user)
    {
        if (Dm.truthy(is_in_use) || times_invoked >= 3)
            return;
        is_in_use = TRUE;
        try
        {
            await add_channel_effect(user);
            user.balloon_alert(user, I18n.T("invoking rune..."));
            if (!Dm.truthy(await do_after(user, invoke_time, this)))
            {
                user.balloon_alert(user, I18n.T("interrupted!"));
                return;
            }
            times_invoked++;
            var offerings = Dm.list();
            foreach (var wheel in Dm.each<obj_item_food_cheese_wheel>(range(1, this)))
                if (!HAS_TRAIT(wheel, TRAIT_HAUNTED))
                    offerings.Add(wheel);
            offerings = shuffle(offerings) as DmList;
            var sacrificed = offerings.Copy(1, (int)min(round(offerings.len * times_invoked * 0.4f), max(offerings.len, 3)));
            foreach (var wheel in Dm.each<obj_item_food_cheese_wheel>(sacrificed))
            {
                await wheel.AddComponent(typeof(datum_component_haunted_item), spell_colour, 10 * SECONDS, 0,
                    span_revenwarning(I18n.T("[] begins to float and twirl into the air as it becomes enveloped in otherworldly energies...", wheel)));
                _addtimer(Dm.@new<datum_callback>(wheel, nameof(wheel.consume_cheese)), 10 * SECONDS);
            }
            cheese_sacrificed += sacrificed.len;
            await user.say(magic_words[times_invoked], forced: "grand ritual invocation");

            foreach (var light in Dm.each<obj_machinery_light>(orange(4, loc)))
                light.flicker();

        }
        finally
        {
            remove_channel_effect(user);
            is_in_use = FALSE;
        }
        if (times_invoked >= 3)
        {
            await on_invocation_complete(user);
            return;
        }
        flick(Dm.text("[]_flash", icon_state), this);
        playsound(this, "sound/effects/magic/staff_animation.ogg", 75, TRUE);
        Waiting.WaitforFalse(invoke_rune(user));
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:171
    public async DmTask add_channel_effect(mob_living user)
    {
        await user.AddElement(typeof(datum_element_forced_gravity), 0);
        user.add_filter("channeling_glow", 2, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", spell_colour), Dm.kv("size", 2)));
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:176
    public void remove_channel_effect(mob_living user)
    {
        user.RemoveElement(typeof(datum_element_forced_gravity), 0);
        user.remove_filter("channeling_glow");
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:184
    public async DmTask on_invocation_complete(mob_living user)
    {
        playsound(this, "sound/effects/magic/staff_change.ogg", 75, TRUE);
        Waiting.WaitforFalse(summon_round_event(user));
        await trigger_side_effects();
        tear_reality();
        SEND_SIGNAL(COMSIG_GRAND_RUNE_COMPLETE, Dm.list(this, cheese_sacrificed));
        flick(Dm.text("[]_activate", icon_state), this);
        _addtimer(Dm.@new<datum_callback>(this, nameof(remove_rune)), 6);
        SSblackbox.record_feedback("amount", "grand_runes_invoked", 1);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:222
    public async DmTask trigger_side_effects()
    {
        if (potency > 0)
        {
            var effects = Dm.list();
            var location = get_turf(this);
            foreach (var path in Dm.each<Type>(subtypesof(typeof(datum_grand_side_effect))))
            {
                var effect = (datum_grand_side_effect)Dm.@new(path);
                if (Dm.truthy(effect.can_trigger(location)))
                    effects.Add(effect);
            }
            if (effects.len > 0)
                await ((datum_grand_side_effect)Dm.pick(effects)).trigger(potency.Value, location);
        }
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:239
    public void tear_reality()
    {
        int limit = potency switch { >= 0 and <= 2 => 1, >= 3 and <= 5 => 2, >= 6 and <= 7 => 3, _ => 0 };
        var count = rand(0, limit);
        for (int attempts = 0; count > 0 && attempts < 100; attempts++)
        {
            var tile = get_safe_random_station_turf_equal_weight();
            if (tile == null)
                continue;
            var nearby = range(1, tile) as DmList;
            if (Dm.locate_type(typeof(obj_effect_heretic_influence), nearby) != null ||
                Dm.locate_type(typeof(obj_effect_visible_heretic_influence), nearby) != null)
                continue;
            var tear = Dm.@new<obj_effect_heretic_influence>(tile);
            if (prob(50))
                tear.after_drain();
            count--;
        }
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:195
    public void remove_rune()
    {
        Dm.@new(remains_typepath, get_turf(this));
        qdel(this);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:200
    public DmList eligible_events(object players)
    {
        var candidates = Dm.list();

        foreach (var control in Dm.each<datum_round_event_control>(SSevents.control))
        {
            if (Dm.truthy(control.can_spawn_event(players, TRUE)) && control.min_wizard_trigger_potency <= potency && control.max_wizard_trigger_potency >= potency)
                candidates.Add(control);
        }
        return candidates;
    }

    public virtual async DmTask summon_round_event(mob_living user)
    {
        var candidates = eligible_events(get_active_player_count(TRUE, TRUE, TRUE));
        if (candidates.len == 0)
        {
            visible_message(span_notice(I18n.T("[] makes a sad whizzing noise.", this)));
            return;
        }
        var selected = (datum_round_event_control)Dm.pick(candidates);
        await selected.run_event(event_cause: "a Grand Ritual Rune");
        to_chat(user, span_notice(I18n.T("Your released magic afflicts the crew: []!", selected.name)));
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:180
    public virtual float get_invoke_time() => (7 + (potency ?? 0) * 2) * SECONDS;
}

public partial class obj_effect_grand_rune_finale : obj_effect_grand_rune
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:287
    public override async DmTask invoke_rune(mob_living user)
    {
        if (!Dm.truthy(is_in_use) && times_invoked < 3)
            announce_stage();
        await base.invoke_rune(user);
    }

    private void announce_stage()
    {
        if (!Dm.truthy(finale_effect?.dire_warning) || dire_warnings_given != times_invoked)
            return;
        var areaName = (get_area(this) as area)?.name;
        var message = dire_warnings_given switch
        {
            0 => I18n.T("Large anomalous energy spike detected in: [].", areaName),
            1 => I18n.T("Automatic causality stabilisation failed, recommend urgent intervention in: [].", areaName),
            _ => I18n.T("Imminent local reality failure in: []. All crew please prepare to evacuate.", areaName),
        };
        priority_announce(message, I18n.T("Anomaly Alert"));
        dire_warnings_given++;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:308
    public override async DmTask<object> interact(mob user = null, params object[] __extra)
    {
        if (!Dm.truthy(await can_interact(user)))
            return FALSE;
        if (!Dm.truthy(chosen_effect))
        {
            await select_finale(user);
            return null;
        }
        // DEVIATION(DV1019): after "Continuation" there is no finale_effect, and the rune invokes as a plain one.
        if (finale_effect != null && !Dm.truthy(finale_effect.available_after(STATION_TIME_PASSED())))
        {
            to_chat(user, span_warning(I18n.T("The chosen grand finale will only be available in <b>[]</b>!", DisplayTimeText(finale_effect.minimum_time - STATION_TIME_PASSED()))));
            return null;
        }
        return await base.interact(user, __extra);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:322
    public async DmTask select_finale(mob user)
    {
        var options = Dm.list();
        var effects = Dm.list();
        foreach (var path in Dm.each<Type>(subtypesof(typeof(datum_grand_finale))))
        {
            var effect = (datum_grand_finale)Dm.@new(path);
            var choice = effect.get_radial_choice();
            if (choice == null)
                continue;
            options[choice.name] = choice;
            effects[choice.name] = effect;
        }
        var continuation = Dm.@new<datum_radial_menu_choice>();
        continuation.name = "Continuation";
        continuation.image = Dm.image(icon: "icons/mob/actions/actions_cult.dmi", icon_state: "draw");
        continuation.info = I18n.T("The ultimate use of your gathered power! They will never expect you to continue to do exactly the same kind of thing you've been doing this whole time!");
        options[continuation.name] = continuation;
        var choiceName = await show_radial_menu(user, user, options, require_near: TRUE, tooltips: TRUE);
        if (!Dm.truthy(choiceName) || Dm.truthy(chosen_effect) || !Dm.truthy(await can_interact(user)))
            return;
        var effectChosen = effects[choiceName] as datum_grand_finale;
        if (effectChosen != null && !Dm.truthy(effectChosen.available_after(STATION_TIME_PASSED())))
        {
            to_chat(user, span_warning(I18n.T("The chosen grand finale will only be available in <b>[]</b>!", DisplayTimeText(effectChosen.minimum_time - STATION_TIME_PASSED()))));
            to_chat(user, span_warning(I18n.T("Be patient, or select another option.")));
            return;
        }
        if (effectChosen == null && !Dm.eq(choiceName, continuation.name))
            return;
        chosen_effect = TRUE;
        finale_effect = effectChosen;
        invoke_time = get_invoke_time();
        if (finale_effect == null)
            return;
        if (finale_effect.glow_colour is string colour)
            spell_colour = colour;
        add_filter("finale_picked_glow", 2, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", spell_colour), Dm.kv("size", 2)));
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:359
    public override async DmTask summon_round_event(mob_living user)
    {
        if (user.client != null)
            Dm.Deferred("code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:360", "client.give_award(grand_ritual_finale), shared achievements (D332)");
        if (finale_effect == null)
            await base.summon_round_event(user);
        else
        {
            SSblackbox.record_feedback("tally", "grand_ritual_finale", 1, finale_effect);
            await finale_effect.trigger(user);
        }
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:366
    public override float get_invoke_time() => finale_effect?.ritual_invoke_time ?? base.get_invoke_time();
}


public partial class obj_effect_grand_rune_finale_cheesy : obj_effect_grand_rune_finale
{
    // tg: code/modules/antagonists/wizard/grand_ritual/grand_rune.dm:384
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        finale_effect = Dm.@new<datum_grand_finale_cheese>();
        chosen_effect = TRUE;
        add_filter("finale_picked_glow", 2, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", spell_colour), Dm.kv("size", 2)));
        return result;
    }
}

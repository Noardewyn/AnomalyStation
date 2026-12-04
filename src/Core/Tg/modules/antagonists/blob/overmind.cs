// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/overmind.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but create_spore (the blob's minions, B5: a row of docs/ai/specs/live-partial.txt): the blob's global lists, the
// overmind's start (its strain, the shuttle held by the hostile environment, the processing), its placement timers, the biohazard
// alert with the status displays and the Tombstone, critical mass, victory and defeat, its points and core health, its speech (the
// blob telepathy, the blob B3), examine, the status tab, and its eye's movement rule. The var blocks are generated (D111).

//Few global vars to track the blob
public partial class datum_controller_global_vars
{
    // tg: code/modules/antagonists/blob/overmind.dm:2  GLOBAL_LIST_EMPTY(blobs) //complete list of all blobs made.
    public DmList blobs;

    // tg: code/modules/antagonists/blob/overmind.dm:2  (GLOBAL_MANAGED(blobs, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalblobs()
    {
        blobs = Dm.list();
        Dm.append(ref gvars_datum_init_order, "blobs");
    }

    // tg: code/modules/antagonists/blob/overmind.dm:3  GLOBAL_LIST_EMPTY(blob_cores)
    public DmList blob_cores;

    // tg: code/modules/antagonists/blob/overmind.dm:3  (GLOBAL_MANAGED(blob_cores, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalblob_cores()
    {
        blob_cores = Dm.list();
        Dm.append(ref gvars_datum_init_order, "blob_cores");
    }

    // tg: code/modules/antagonists/blob/overmind.dm:4  GLOBAL_LIST_EMPTY(overminds)
    public DmList overminds;

    // tg: code/modules/antagonists/blob/overmind.dm:4  (GLOBAL_MANAGED(overminds, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobaloverminds()
    {
        overminds = Dm.list();
        Dm.append(ref gvars_datum_init_order, "overminds");
    }

    // tg: code/modules/antagonists/blob/overmind.dm:5  GLOBAL_LIST_EMPTY(blob_nodes)
    public DmList blob_nodes;

    // tg: code/modules/antagonists/blob/overmind.dm:5  (GLOBAL_MANAGED(blob_nodes, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalblob_nodes()
    {
        blob_nodes = Dm.list();
        Dm.append(ref gvars_datum_init_order, "blob_nodes");
    }
}

public static partial class GlobalProcs
{
    /// Clean up blob references after overmind is destroyed - called asynchronously to avoid blocking Destroy()
    // tg: code/modules/antagonists/blob/overmind.dm:8
    public static void cleanup_overmind_blobs(mob_eye_blob dead_overmind = null)
    {
        // Clear overmind reference from global blobs
        foreach (obj_structure_blob blob_structure in Dm.each_cast<obj_structure_blob>(GLOB.blobs))
        {
            if (blob_structure != null && blob_structure.overmind == dead_overmind)
            {
                blob_structure.overmind = null;
                blob_structure.update_appearance(); //reset anything that was ours
            }
        }
    }
}

// tg: code/modules/antagonists/blob/overmind.dm:16
public partial class mob_eye_blob : mob_eye
{
    // tg: code/modules/antagonists/blob/overmind.dm:67
    [DmParams("mapload", "starting_points")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object starting_points = Dm.arg(__extra, 0);
        starting_points ??= OVERMIND_STARTING_POINTS;
        ADD_TRAIT(this, TRAIT_BLOB_ALLY, INNATE_TRAIT);
        Waiting.NoSleep(validate_location());
        blob_points = Dm.num(starting_points);
        manualplace_min_time += world.time;
        autoplace_max_time += world.time;
        Dm.append(ref GLOB.overminds, this);
        string new_name = I18n.T("[] ([])", Dm.initial(this, (mob_eye_blob p) => p.name), rand(1, 999));
        name = new_name;
        real_name = new_name;
        last_attack = world.time;
        Type BS = pick(GLOB.valid_blobstrains) as Type;
        Waiting.NoSleep(set_strain(BS));
        color = blobstrain.complementary_color;
        if (blob_core != null)
            blob_core.update_appearance();
        SSshuttle.registerHostileEnvironment(this);
        object dot = base.Initialize(mapload, Dm.forward(__extra, starting_points));
        START_PROCESSING(SSobj, this);
        Dm.combine(ref GLOB.blob_telepathy_mobs, this);
        return dot;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:88
    public virtual async DmTask validate_location()
    {
        turf T = get_turf(this) as turf;
        if (Dm.truthy(is_valid_turf(T)))
            return;

        if (Dm.truthy(LAZYLEN(GLOB.blobstart)))
        {
            DmList blobstarts = shuffle(GLOB.blobstart) as DmList;
            foreach (object _T in Dm.each(blobstarts))
            {
                if (Dm.truthy(is_valid_turf(_T as turf)))
                {
                    T = _T as turf;
                    break;
                }
            }
        }
        else // no blob starts so look for an alternate
        {
            for (float i = 1, i__end = 16; i <= i__end; i++)
            {
                turf picked_safe = get_safe_random_station_turf_equal_weight() as turf;
                if (Dm.truthy(is_valid_turf(picked_safe)))
                {
                    T = picked_safe;
                    break;
                }
            }
        }

        if (T == null)
            throw Dm.CRASH("No blobspawnpoints and blob spawned in nullspace.", "code/modules/antagonists/blob/overmind.dm", 107);
        await forceMove(T);
    }

    // tg: code/modules/antagonists/blob/overmind.dm:110
    public virtual async DmTask<object> set_strain(object new_strain = null)
    {
        if (!ispath(new_strain))
            return FALSE;

        float had_strain = FALSE;
        if (blobstrain is datum_blobstrain_reagent)
        {
            await blobstrain.on_lose();
            qdel(blobstrain);
            had_strain = TRUE;
        }

        blobstrain = await Dm.new_async((Type)new_strain, this) as datum_blobstrain_reagent;
        await blobstrain.on_gain();

        if (Dm.truthy(had_strain))
        {
            to_chat(this, span_notice(I18n.T("Your strain is now: <b><font color=\"[]\">[]</b></font>!", blobstrain.color, blobstrain.name)));
            to_chat(this, span_notice(I18n.T("The <b><font color=\"[]\">[]</b></font> strain []", blobstrain.color, blobstrain.name, blobstrain.description)));
            if (Dm.truthy(blobstrain.effectdesc))
                to_chat(this, span_notice(I18n.T("The <b><font color=\"[]\">[]</b></font> strain []", blobstrain.color, blobstrain.name, blobstrain.effectdesc)));
        }
        if (Dm.truthy(_listen_lookup?[COMSIG_BLOB_SELECTED_STRAIN]))
            _SendSignal(COMSIG_BLOB_SELECTED_STRAIN, Dm.list(this, blobstrain));
        return null;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:130
    public override object can_z_move(object direction = null, turf start = null, turf destination = null, float? z_move_flags = null, mob_living rider = null)
    {
        z_move_flags ??= NONE;
        if (Dm.truthy(placed)) // The blob can't expand vertically (yet)
            return FALSE;
        object dot = base.can_z_move(direction, start, destination, z_move_flags, rider);
        if (!Dm.truthy(dot))
            return dot;
        turf target_turf = dot as turf;
        if (!Dm.truthy(is_valid_turf(target_turf))) // Allows unplaced blobs to travel through station z-levels
        {
            if (Dm.truthy(Dm.bitand(z_move_flags, ZMOVE_FEEDBACK)))
                to_chat(this, span_warning(I18n.T("Your destination is invalid. Move somewhere else and try again.")));
            return null;
        }
        return dot;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:142
    public virtual object is_valid_turf(turf tile = null)
    {
        area area = get_area(tile) as area;
        if ((area != null && !Dm.truthy(Dm.bitand(area.area_flags, BLOBS_ALLOWED))) || tile == null || !Dm.truthy(is_station_level(tile.z)) || isgroundlessturf(tile))
            return FALSE;
        return TRUE;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:148
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        return Waiting.WaitforFalse(process__body(), null); // the slot's set waitfor = FALSE (processing.dm:48)
    }

    private async DmTask<object> process__body()
    {
        if (blob_core == null)
        {
            if (!Dm.truthy(placed))
            {
                if (Dm.truthy(manualplace_min_time) && world.time >= manualplace_min_time)
                {
                    to_chat(this, span_boldnotice(I18n.T("You may now place your blob core.")));
                    to_chat(this, span_bolddanger(I18n.T("You will automatically place your blob core in [].", DisplayTimeText(autoplace_max_time - world.time))));
                    manualplace_min_time = 0;
                }
                if (Dm.truthy(autoplace_max_time) && world.time >= autoplace_max_time)
                    await place_blob_core(BLOB_RANDOM_PLACEMENT);
            }
            else
            {
                // If we get here, it means yes: the blob is kill
                SSticker.news_report = BLOB_DESTROYED;

                // Clear the biohazard emergency display when blob is defeated - async to avoid blocking
                Waiting.DetachSync(() => clear_biohazard_display());

                qdel(this);
            }
        }
        else if (!Dm.truthy(victory_in_progress) && (blobs_legit.len >= blobwincount))
            await begin_victory();

        else if (!Dm.truthy(free_strain_rerolls) && (last_reroll_time + BLOB_POWER_REROLL_FREE_TIME < world.time))
        {
            to_chat(this, span_boldnotice(I18n.T("You have gained another free strain re-roll.")));
            free_strain_rerolls = 1;
        }

        if (!Dm.truthy(victory_in_progress) && max_count < blobs_legit.len)
            max_count = blobs_legit.len;

        if (Dm.truthy(announcement_time) && (world.time >= Dm.num(announcement_time) || blobs_legit.len >= announcement_size) && !Dm.truthy(has_announced))
        {
            priority_announce(I18n.T("Confirmed outbreak of level 5 biohazard aboard []. All personnel must contain the outbreak.", station_name()), I18n.T("Biohazard Alert"), ANNOUNCER_OUTBREAK5);
            SSshuttle.shuttle_purchase_requirements_met[SHUTTLE_UNLOCK_TOMBSTONE] = TRUE;

            // Set status displays to biohazard alert
            send_status_display_biohazard_alert();

            has_announced = TRUE;
        }
        return null;
    }

    /// Create a blob spore and link it to us
    // tg: code/modules/antagonists/blob/overmind.dm:185  create_spore: a row of docs/ai/specs/live-partial.txt (the blob's minions)

    /// Add something to our list of mobs and wait for it to die
    // tg: code/modules/antagonists/blob/overmind.dm:191
    public virtual void register_new_minion(mob_living minion = null)
    {
        Dm.combine(ref blob_mobs, minion);
    }

    /// Clear biohazard emergency display when blob is defeated
    // tg: code/modules/antagonists/blob/overmind.dm:195
    public virtual void clear_biohazard_display()
    {
        clear_status_display_biohazard();
    }

    /// Announce the blob's victory! Tell everyone that they're about to explode and/or turn into biomass soup and give the overmind a victory lap.
    // tg: code/modules/antagonists/blob/overmind.dm:199
    public virtual async DmTask begin_victory()
    {
        victory_in_progress = TRUE;
        priority_announce(I18n.T("Biohazard has reached critical mass. Station loss is imminent."), I18n.T("Biohazard Alert"));
        SSsecurity_level.set_level(SEC_LEVEL_DELTA);

        // Set status displays to biohazard alert - critical level
        send_status_display_biohazard_alert();
        if (Dm.truthy(end_round_on_victory)) // Assuming they actually *are* about to turn the station into soup...
        {
            max_blob_points = INFINITY;
            blob_points = INFINITY;
        }
        else
            to_chat(this, span_blob(I18n.T("You've reached critical mass, but something feels terribly wrong, stopping you from expanding further. All you can do now is fight as long as you can...")));
        _addtimer(Dm.@new<datum_callback>(this, nameof(victory)), 45 * SECONDS, file: "code/modules/antagonists/blob/overmind.dm", line: 211);
    }

    /// Actually *do* the blob's victory: give them their greentext and, depending on the end_round_on_victory variable, decide if everyone dies or if it's just a jumpscare.
    // tg: code/modules/antagonists/blob/overmind.dm:214
    public virtual async DmTask victory()
    {
        // Set victory flags immediately
        datum_antagonist_blob B = mind.has_antag_datum(typeof(datum_antagonist_blob)) as datum_antagonist_blob;
        if (B != null)
        {
            datum_objective_blob_takeover main_objective = Dm.locate<datum_objective_blob_takeover>(B.objectives);
            if (main_objective != null)
                main_objective.completed = TRUE;
        }

        if (Dm.truthy(end_round_on_victory))
        {
            to_chat(world, span_blobannounce(I18n.T("[] consumed the station in an unstoppable tide!", real_name)));
            SSticker.news_report = BLOB_WIN;
            SSticker.force_ending = FORCE_END_ROUND;

            // Handle the heavy victory operations (where everyone dies) asynchronously
            Waiting.Detach(victory_sequence());
        }
        else
        {
            // Is the station going boom? No. But is the station still going to get yelled at? Yes.
            priority_announce(I18n.T("Experimental, classified, and very expensive emergency countermeasures have been activated to prevent total station loss, but the initial failure to contain the viral biohazard will be noted on the station's performance report. Expect further penalties."),
                I18n.T("Emergency Biohazard Countermeasure Alert"));
        }
    }

    /// Kill everyone who's still on the station area and not already part of the blob's faction, and cover every station area with blob icons. Everyone's soup now.
    // tg: code/modules/antagonists/blob/overmind.dm:236
    public virtual async DmTask victory_sequence()
    {
        sound_to_playing_players(Dm.resource("sound/announcer/alarm/nuke_alarm.ogg"), 70);
        await sleep(10 * SECONDS);
        foreach (mob_living live_guy in Dm.each_cast<mob_living>(GLOB.mob_living_list))
        {
            turf guy_turf = get_turf(live_guy) as turf;
            if (guy_turf == null || !Dm.truthy(is_station_level(guy_turf.z)))
                continue;

            if ((Dm.@in(live_guy, GLOB.overminds)) || Dm.truthy(Dm.bitand(live_guy.pass_flags, PASSBLOB)))
                continue;

            area blob_area = get_area(guy_turf) as area;
            if (!Dm.truthy(Dm.bitand(blob_area.area_flags, BLOBS_ALLOWED)))
                continue;

            if (!Dm.truthy(live_guy.has_faction(ROLE_BLOB)))
            {
                playsound(live_guy, Dm.resource("sound/effects/splat.ogg"), 50, TRUE);
                if (live_guy.stat != DEAD)
                    live_guy.investigate_log("has died from blob takeover.", INVESTIGATE_DEATHS);
                await live_guy.death();
                await create_spore(guy_turf, spore_type: typeof(mob_living_basic_blob_minion_spore));
            }
            else
                await live_guy.fully_heal();
        }

        // GAP (the blob's design Q8): the areas take the blob's look on the server; the client does not draw an area's
        // appearance yet (not-translated.md, the blob's row).
        foreach (object area_type in Dm.each(GLOB.the_station_areas))
        {
            area check_area = GLOB.areas_by_type[area_type] as area;
            if (!Dm.truthy(Dm.bitand(check_area.area_flags, BLOBS_ALLOWED)))
                continue;
            check_area.color = blobstrain.color;
            check_area.name = I18n.T("blob");
            check_area.icon = Dm.resource("icons/mob/nonhuman-player/blob.dmi");
            check_area.icon_state = "blob_shield";
            check_area.layer = BELOW_MOB_LAYER;
            check_area.SetInvisibility(INVISIBILITY_NONE);
            check_area.blend_mode = 0;
        }
    }

    // tg: code/modules/antagonists/blob/overmind.dm:272
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref blobstrain);

        // Clear references immediately without iterating to avoid blocking
        all_blobs = null;
        resource_blobs = null;
        factory_blobs = null;
        node_blobs = null;
        blob_mobs = null;
        Dm.remove(ref GLOB.overminds, this);
        QDEL_LIST_ASSOC_VAL(strain_choices);

        SSshuttle.clearHostileEnvironment(this);
        STOP_PROCESSING(SSobj, this);
        Dm.remove(ref GLOB.blob_telepathy_mobs, this);

        // Handle blob cleanup asynchronously to avoid blocking Destroy()
        Waiting.DetachSync(() => cleanup_overmind_blobs(this));

        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/blob/overmind.dm:293
    public override async DmTask<object> Login()
    {
        object dot = await base.Login();
        if (!Dm.truthy(dot) || client == null)
            return FALSE;
        to_chat(this, span_blobannounce(I18n.T("You are the overmind!")));
        if (!Dm.truthy(placed) && autoplace_max_time <= world.time)
        {
            to_chat(this, span_bolddanger(I18n.T("You will automatically place your blob core in [].", DisplayTimeText(autoplace_max_time - world.time))));
            to_chat(this, span_bolddanger(I18n.T("You [] manually place your blob core by pressing the Place Blob Core button in the bottom right corner of the screen.", Dm.truthy(manualplace_min_time) ? I18n.T("will be able to") : I18n.T("can"))));
        }
        update_health_hud();
        add_points(0);
        return dot;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:304
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        if (blobstrain != null)
            Dm.append(ref dot, I18n.T("Its strain is <font color=\"[]\">[]</font>.", blobstrain.color, blobstrain.name));
        return dot;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:309
    public override object update_health_hud(object healthpercent = null)
    {
        if (blob_core == null)
            return FALSE;
        float current_health = round(Dm.num(Dm.div(blob_core.get_integrity(), blob_core.max_integrity)) * 100);
        string new_maptext = MAPTEXT(Dm.text("<div align='center' valign='middle' style='position:relative; top:0px; left:6px'><font color='#82ed00'>[]%</font></div>", current_health));
        // DEVIATION(DV927): an overmind with no player has no HUD (tg's overmind always has one by the time it processes), so the
        // health readout is skipped instead of raising.
        if (hud_used?.screen_objects?[HUD_MOB_HEALTH] is atom_movable_screen health_screen)
            health_screen.maptext = new_maptext;
        foreach (mob_living_basic_blob_minion_blobbernaut blobbernaut in Dm.each<mob_living_basic_blob_minion_blobbernaut>(blob_mobs))
        {
            atom_movable_screen overmind_hud = blobbernaut.hud_used?.screen_objects[HUD_BLOBBERNAUT_OVERMIND] as atom_movable_screen;
            if (overmind_hud != null)
                overmind_hud.maptext = new_maptext;
        }
        return null;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:320
    public virtual void add_points(object points = null)
    {
        blob_points = clamp(blob_points + Dm.num(points), 0, max_blob_points);
        // DEVIATION(DV927): an overmind with no player has no HUD, so the power readout is skipped instead of raising.
        if (hud_used?.screen_objects?[HUD_BLOB_POWER_DISPLAY] is atom_movable_screen power_screen)
            power_screen.maptext = MAPTEXT(Dm.text("<div align='center' valign='middle' style='position:relative; top:0px; left:6px'><font color='#e36600'>[]</font></div>", round(blob_points)));
    }

    // tg: code/modules/antagonists/blob/overmind.dm:324
    public override async DmTask<object> say(object message = null, object bubble_type = null, DmList spans = null, float? sanitize = null, object language = null, float? ignore_spam = null, object forced = null, float? filterproof = null, float? message_range = null, datum_saymode saymode = null, DmList message_mods = null)
    {
        if (!Dm.truthy(message))
            return null;

        if (client != null)
        {
            // tg: :340-342  if(client.prefs.muted & MUTE_IC): the admin mutes are M10's admin tools; nobody is muted
            if (!(Dm.truthy(ignore_spam) || Dm.truthy(forced)) && Dm.truthy(client.handle_spam_prevention(message, MUTE_IC)))
                return null;
        }

        if (Dm.truthy(stat))
            return null;

        await blob_talk(message);
        return null;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:352
    public virtual async DmTask blob_talk(object message = null)
    {
        message = trim(copytext_char(GlobalProcs.sanitize(message), 1, MAX_MESSAGE_LEN));

        if (!Dm.truthy(message))
            return;

        DmList message_mods = Dm.list();
        object adjusted_message = check_for_custom_say_emote(message, message_mods);
        log_sayverb_talk(message, message_mods, tag: "blob hivemind telepathy");
        object messagepart = generate_messagepart(adjusted_message, message_mods: message_mods);
        string rendered = span_big(span_blob(I18n.T("<b>\\[Blob Telepathy\\] [](<font color=\"[]\">[]</font>)</b> []", name, blobstrain.color, blobstrain.name, messagepart)));
        relay_to_list_and_observers(rendered, GLOB.blob_telepathy_mobs, this, MESSAGE_TYPE_RADIO);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:366
    [DmParams("B")]
    public override async DmTask<object> blob_act(obj_structure_blob attacking_blob = null)
    {
        return null;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:369
    public override object get_status_tab_items()
    {
        DmList dot = base.get_status_tab_items() as DmList ?? Dm.list();
        if (blob_core != null)
        {
            Dm.append(ref dot, Dm.text("Core Health: []", blob_core.get_integrity()));
            Dm.append(ref dot, Dm.text("Power Stored: []/[]", blob_points, max_blob_points));
            Dm.append(ref dot, Dm.text("Blobs to Win: []/[]", blobs_legit.len, blobwincount));
        }
        if (Dm.truthy(free_strain_rerolls))
            Dm.append(ref dot, Dm.text("You have [] Free Strain Reroll\\s Remaining", free_strain_rerolls));
        if (!Dm.truthy(placed))
        {
            if (Dm.truthy(manualplace_min_time))
                Dm.append(ref dot, Dm.text("Time Before Manual Placement: []", max(round((manualplace_min_time - world.time) * 0.1f, 0.1f), 0)));
            Dm.append(ref dot, Dm.text("Time Before Automatic Placement: []", max(round((autoplace_max_time - world.time) * 0.1f, 0.1f), 0)));
        }
        return dot;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:382
    [DmParams("NewLoc", "Dir")]
    public override async DmTask<object> Move(atom newloc = null, object direct = null, float? glide_size_override = null, float? update_dir = null)
    {
        direct ??= 0;
        if (Dm.truthy(placed))
        {
            obj_structure_blob B = Dm.locate<obj_structure_blob>(range(OVERMIND_MAX_CAMERA_STRAY, newloc));
            if (B != null)
                await forceMove(newloc);
            else
                return FALSE;
        }
        else
        {
            area check_area = get_area(newloc) as area;
            if (isgroundlessturf(newloc) || check_area is area_shuttle) //if unplaced, can't go on shuttles or groundless tiles
                return FALSE;
            await forceMove(newloc);
            return TRUE;
        }
        return null;
    }

    // tg: code/modules/antagonists/blob/overmind.dm:396
    public override async DmTask mind_initialize()
    {
        await base.mind_initialize();
        datum_antagonist_blob blob = mind.has_antag_datum(typeof(datum_antagonist_blob)) as datum_antagonist_blob;
        if (blob == null)
            await mind.add_antag_datum(typeof(datum_antagonist_blob));
    }
}

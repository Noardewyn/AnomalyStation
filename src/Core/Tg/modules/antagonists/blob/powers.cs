// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/powers.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but the blobbernaut's ghost poll (create_blobbernaut, pick_blobbernaut_candidate, on_poll_concluded: rows of
// docs/ai/specs/live-partial.txt, with the blob's minions): the price check, the core's placement (by hand, forced and random),
// the jumps, the special structures, the strong and reflective upgrades, relocation, removal, expansion and attack, the rally and
// the strain reroll. The var blocks are generated (D111).

// tg: code/modules/antagonists/blob/powers.dm:3
public partial class mob_eye_blob : mob_eye
{
    // tg: code/modules/antagonists/blob/powers.dm:1  #define BLOB_REROLL_RADIUS 60 (file-local, #undef at :410)
    private const int BLOB_REROLL_RADIUS = 60;

    /** Simple price check */
    // tg: code/modules/antagonists/blob/powers.dm:4
    public virtual object can_buy(float? cost = null)
    {
        cost ??= 15;
        if (blob_points < cost)
        {
            to_chat(this, span_warning(I18n.T("You cannot afford this, you need at least [] resources!", cost)));
            balloon_alert(this, I18n.T("need [] more resource\\s!", Dm.num(cost) - blob_points));
            return FALSE;
        }
        add_points(-cost);
        return TRUE;
    }

    /** Places the core itself */
    // tg: code/modules/antagonists/blob/powers.dm:13
    public virtual async DmTask place_blob_core(float? placement_override = null, float? pop_override = null)
    {
        placement_override ??= BLOB_NORMAL_PLACEMENT;
        pop_override ??= FALSE;
        if (Dm.truthy(placed) && placement_override != BLOB_FORCE_PLACEMENT)
            return;

        if (placement_override == BLOB_NORMAL_PLACEMENT)
        {
            if (!Dm.truthy(pop_override) && !Dm.truthy(check_core_visibility()))
                return;
            turf placement = get_turf(this) as turf;
            if (Dm.truthy(placement.density))
            {
                to_chat(this, span_warning(I18n.T("This spot is too dense to place a blob core on!")));
                return;
            }
            if (!Dm.truthy(is_valid_turf(placement)))
            {
                to_chat(this, span_warning(I18n.T("You cannot place your core here!")));
                return;
            }
            if (!Dm.truthy(check_objects_tile(placement)))
                return;
            if (!Dm.truthy(pop_override) && world.time <= manualplace_min_time && world.time <= autoplace_max_time)
            {
                to_chat(this, span_warning(I18n.T("It is too early to place your blob core!")));
                return;
            }
        }
        else
        {
            if (placement_override == BLOB_RANDOM_PLACEMENT)
            {
                turf force_tile = pick(GLOB.blobstart) as turf;
                await forceMove(force_tile); //got overrided? you're somewhere random, motherfucker
            }
        }

        if (Dm.truthy(placed) && blob_core != null)
            await blob_core.forceMove(loc as atom);
        else
        {
            obj_structure_blob_special_core core = Dm.@new<obj_structure_blob_special_core>(get_turf(this), this, 1);
            core.overmind = this;
            Dm.append(ref blobs_legit, this);
            blob_core = core;
            core.update_appearance();
        }

        update_health_hud();
        placed = TRUE;
        announcement_time = world.time + OVERMIND_ANNOUNCEMENT_MAX_TIME;
    }

    /** Checks proximity for mobs */
    // tg: code/modules/antagonists/blob/powers.dm:51
    public virtual object check_core_visibility()
    {
        foreach (mob_living player in Dm.each<mob_living>(range(7, this)))
        {
            if (Dm.truthy(player.has_faction(ROLE_BLOB)))
                continue;
            if (player.client != null)
            {
                to_chat(this, span_warning(I18n.T("There is someone too close to place your blob core!")));
                return FALSE;
            }
        }

        foreach (mob_living player in Dm.each<mob_living>(view(13, this)))
        {
            if (Dm.truthy(player.has_faction(ROLE_BLOB)))
                continue;
            if (player.client != null)
            {
                to_chat(this, span_warning(I18n.T("Someone could see your blob core from here!")));
                return FALSE;
            }
        }

        return TRUE;
    }

    /** Checks for previous blobs or denose objects on the tile. */
    // tg: code/modules/antagonists/blob/powers.dm:70
    public virtual object check_objects_tile(turf placement = null)
    {
        foreach (obj @object in Dm.each<obj>(placement))
        {
            if (@object is obj_structure_blob)
            {
                if (@object is obj_structure_blob_normal)
                    qdel(@object);
                else
                {
                    to_chat(this, span_warning(I18n.T("There is already a blob here!")));
                    return FALSE;
                }
            }
            else
            {
                if (Dm.truthy(@object.density))
                {
                    to_chat(this, span_warning(I18n.T("This spot is too dense to place a blob core on!")));
                    return FALSE;
                }
            }
        }

        return TRUE;
    }

    /** Moves the core elsewhere. */
    // tg: code/modules/antagonists/blob/powers.dm:86
    public virtual async DmTask transport_core()
    {
        if (blob_core != null)
            await forceMove(blob_core.drop_location() as atom);
    }

    /** Jumps to a node */
    // tg: code/modules/antagonists/blob/powers.dm:91
    public virtual async DmTask jump_to_node()
    {
        if (!Dm.truthy(length(GLOB.blob_nodes)))
            return;

        DmList nodes = Dm.list();
        for (float index = 1, index__end = length(GLOB.blob_nodes); index <= index__end; index++)
        {
            obj_structure_blob_special_node blob = GLOB.blob_nodes[index] as obj_structure_blob_special_node;
            nodes[I18n.T("Blob Node #[] ([])", index, get_area_name(blob))] = blob;
        }

        object node_name = await tgui_input_list(this, I18n.T("Choose a node to jump to"), I18n.T("Node Jump"), nodes);
        if (node_name == null || nodes[node_name] == null)
            return;

        obj_structure_blob_special_node chosen_node = nodes[node_name] as obj_structure_blob_special_node;
        if (chosen_node != null)
            await forceMove(chosen_node.loc as atom);
    }

    /** Places important blob structures */
    // tg: code/modules/antagonists/blob/powers.dm:109
    public virtual object create_special(object price = null, object blobstrain = null, object min_separation = null, object needs_node = null, turf tile = null)
    {
        if (tile == null)
            tile = get_turf(this) as turf;
        obj_structure_blob blob = Dm.locate<obj_structure_blob>(tile);
        if (blob == null)
        {
            to_chat(this, span_warning(I18n.T("There is no blob here!")));
            balloon_alert(this, I18n.T("no blob here!"));
            return null;
        }
        if (!(blob is obj_structure_blob_normal))
        {
            to_chat(this, span_warning(I18n.T("Unable to use this blob, find a normal one.")));
            balloon_alert(this, I18n.T("need normal blob!"));
            return null;
        }
        if (Dm.truthy(needs_node))
        {
            area area = get_area(this) as area;
            if (!Dm.truthy(Dm.bitand(area.area_flags, BLOBS_ALLOWED))) //factory and resource blobs must be legit
            {
                to_chat(this, span_warning(I18n.T("This type of blob must be placed on the station!")));
                balloon_alert(this, I18n.T("can't place off-station!"));
                return null;
            }
            if (Dm.truthy(nodes_required) && Dm.locate<obj_structure_blob_special_node>(orange(BLOB_NODE_PULSE_RANGE, tile)) == null && Dm.locate<obj_structure_blob_special_core>(orange(BLOB_CORE_PULSE_RANGE, tile)) == null)
            {
                to_chat(this, span_warning(I18n.T("You need to place this blob closer to a node or core!")));
                balloon_alert(this, I18n.T("too far from node or core!"));
                return null;
            }
        }
        if (Dm.truthy(min_separation))
        {
            foreach (obj_structure_blob other_blob in Dm.each<obj_structure_blob>(orange(min_separation, tile)))
            {
                if (Dm.eq(other_blob.type, blobstrain))
                {
                    to_chat(this, span_warning(I18n.T("There is a similar blob nearby, move more than [] tiles away from it!", min_separation)));
                    other_blob.balloon_alert(this, I18n.T("too close!"));
                    return null;
                }
            }
        }
        if (!Dm.truthy(can_buy(Dm.num(price))))
            return null;

        return blob.change_to(blobstrain, this);
    }

    /** Toggles requiring nodes */
    // tg: code/modules/antagonists/blob/powers.dm:143
    public virtual void toggle_node_req()
    {
        nodes_required = Dm.not(nodes_required);
        if (Dm.truthy(nodes_required))
            to_chat(this, span_warning(I18n.T("You now require a nearby node or core to place factory and resource blobs.")));
        else
            to_chat(this, span_warning(I18n.T("You no longer require a nearby node or core to place factory and resource blobs.")));
    }

    /** Creates a shield to reflect projectiles */
    // tg: code/modules/antagonists/blob/powers.dm:151
    public virtual void create_shield(turf tile = null)
    {
        obj_structure_blob_shield shield = Dm.locate<obj_structure_blob_shield>(tile);
        if (shield == null)
        {
            shield = create_special(BLOB_UPGRADE_STRONG_COST, typeof(obj_structure_blob_shield), 0, FALSE, tile) as obj_structure_blob_shield;
            shield?.balloon_alert(this, I18n.T("upgraded to []!", shield.name));
            return;
        }

        if (shield is obj_structure_blob_shield_reflective)
        {
            to_chat(this, span_warning(I18n.T("This shield blob is already as resilient as you can make it!")));
            return;
        }

        if (Dm.num(shield.get_integrity()) < shield.max_integrity * 0.5f)
        {
            to_chat(this, span_warning(I18n.T("This shield blob is too damaged to be modified properly!")));
            return;
        }

        if (!Dm.truthy(can_buy(BLOB_UPGRADE_REFLECTOR_COST)))
            return;

        to_chat(this, span_warning(I18n.T("You secrete a reflective ooze over the shield blob, allowing it to reflect projectiles at the cost of reduced resistance to explosions.")));
        shield = shield.change_to(typeof(obj_structure_blob_shield_reflective), this) as obj_structure_blob_shield;
        shield.balloon_alert(this, I18n.T("upgraded to []!", shield.name));
    }

    /** Moves the core */
    // tg: code/modules/antagonists/blob/powers.dm:227
    public virtual async DmTask relocate_core()
    {
        turf tile = get_turf(this) as turf;
        obj_structure_blob_special_node blob = Dm.locate<obj_structure_blob_special_node>(tile);

        if (blob == null)
        {
            to_chat(this, span_warning(I18n.T("You must be on a blob node!")));
            return;
        }

        if (blob_core == null)
        {
            to_chat(this, span_userdanger(I18n.T("You have no core and are about to die! May you rest in peace.")));
            return;
        }

        area area = get_area(tile) as area;
        if (isspaceturf(tile) || area != null && !Dm.truthy(Dm.bitand(area.area_flags, BLOBS_ALLOWED)))
        {
            to_chat(this, span_warning(I18n.T("You cannot relocate your core here!")));
            return;
        }

        if (!Dm.truthy(can_buy(BLOB_POWER_RELOCATE_COST)))
            return;

        turf old_turf = get_turf(blob_core) as turf;
        float old_dir = blob_core.dir;
        await blob_core.forceMove(tile);
        await blob_core.setDir(blob.dir);
        await blob.forceMove(old_turf);
        await blob.setDir(old_dir);
    }

    /** Searches the tile for a blob and removes it. */
    // tg: code/modules/antagonists/blob/powers.dm:255
    public virtual void remove_blob(turf tile = null)
    {
        obj_structure_blob blob = Dm.locate<obj_structure_blob>(tile);

        if (blob == null)
        {
            to_chat(this, span_warning(I18n.T("There is no blob there!")));
            return;
        }

        if (blob.point_return < 0)
        {
            to_chat(this, span_warning(I18n.T("Unable to remove this blob.")));
            return;
        }

        if (max_blob_points < blob.point_return + blob_points)
        {
            to_chat(this, span_warning(I18n.T("You have too many resources to remove this blob!")));
            return;
        }

        if (Dm.truthy(blob.point_return))
        {
            add_points(blob.point_return);
            to_chat(this, span_notice(I18n.T("Gained [] resources from removing \\the [].", blob.point_return, blob)));
            blob.balloon_alert(this, I18n.T("+[] resource\\s", blob.point_return));
        }

        qdel(blob);
    }

    /** Expands to nearby tiles */
    // tg: code/modules/antagonists/blob/powers.dm:278
    public virtual async DmTask expand_blob(turf tile = null)
    {
        if (world.time < last_attack)
            return;
        DmList possible_blobs = Dm.list();

        foreach (obj_structure_blob blob in Dm.each<obj_structure_blob>(range(tile, 1)))
            Dm.append(ref possible_blobs, blob);

        if (!Dm.truthy(length(possible_blobs)))
        {
            to_chat(this, span_warning(I18n.T("There is no blob adjacent to the target tile!")));
            return;
        }

        if (!Dm.truthy(can_buy(BLOB_EXPAND_COST)))
            return;

        float attack_success = 0;
        foreach (mob_living player in Dm.each<mob_living>(tile))
        {
            if (!Dm.truthy(player.can_blob_attack()))
                continue;
            if (Dm.truthy(player.has_faction(ROLE_BLOB))) //no friendly/dead fire
                continue;
            if (player.stat != DEAD)
                attack_success = TRUE;
            await blobstrain.attack_living(player, possible_blobs);
        }

        obj_structure_blob blob__1 = Dm.locate<obj_structure_blob>(tile);

        if (blob__1 != null)
        {
            if (Dm.truthy(attack_success)) //if we successfully attacked a turf with a blob on it, only give an attack refund
            {
                blob__1.blob_attack_animation(tile, this);
                add_points(BLOB_ATTACK_REFUND);
            }
            else
            {
                to_chat(this, span_warning(I18n.T("There is a blob there!")));
                add_points(BLOB_EXPAND_COST); //otherwise, refund all of the cost
            }
        }
        else
            await directional_attack(tile, possible_blobs, attack_success);

        if (Dm.truthy(attack_success))
            last_attack = world.time + CLICK_CD_MELEE;
        else
            last_attack = world.time + CLICK_CD_RAPID;
    }

    /** Finds cardinal and diagonal attack directions */
    // tg: code/modules/antagonists/blob/powers.dm:322
    public virtual async DmTask directional_attack(turf tile = null, DmList possible_blobs = null, float? attack_success = null)
    {
        attack_success ??= FALSE;
        DmList cardinal_blobs = Dm.list();
        DmList diagonal_blobs = Dm.list();

        foreach (obj_structure_blob blob in Dm.each<obj_structure_blob>(possible_blobs))
        {
            if (Dm.@in(get_dir(blob, tile), GLOB.cardinals))
                Dm.append(ref cardinal_blobs, blob);
            else
                Dm.append(ref diagonal_blobs, blob);
        }

        obj_structure_blob attacker = null;
        if (Dm.truthy(length(cardinal_blobs)))
        {
            attacker = pick(cardinal_blobs) as obj_structure_blob;
            if (!Dm.truthy(await attacker.expand(tile, this)))
                add_points(BLOB_ATTACK_REFUND); //assume it's attacked SOMETHING, possibly a structure
        }
        else
        {
            attacker = pick(diagonal_blobs) as obj_structure_blob;
            if (Dm.truthy(attack_success))
            {
                attacker.blob_attack_animation(tile, this);
                playsound(attacker, Dm.resource("sound/effects/splat.ogg"), 50, TRUE);
                add_points(BLOB_ATTACK_REFUND);
            }
            else
                add_points(BLOB_EXPAND_COST); //if we're attacking diagonally and didn't hit anything, refund
        }
        return;
    }

    /** Rally spores to a location */
    // tg: code/modules/antagonists/blob/powers.dm:348
    public virtual void rally_spores(turf tile = null)
    {
        to_chat(this, I18n.T("You rally your spores."));
        DmList surrounding_turfs = Dm.sub(CORNER_BLOCK_OFFSET(tile, 3, 3, -1, -1), tile) as DmList; // TURF_NEIGHBORS (__DEFINES/turfs.dm:47), inline
        if (!Dm.truthy(length(surrounding_turfs)))
            return;
        foreach (mob_living_basic blob_mob in Dm.each_cast<mob_living_basic>(blob_mobs))
        {
            if (!isturf(blob_mob.loc) || get_dist(blob_mob, tile) > 35 || Dm.truthy(blob_mob.key))
                continue;
            ((datum_ai_controller)blob_mob.ai_controller).clear_blackboard_key(BB_CURRENT_TARGET);
            ((datum_ai_controller)blob_mob.ai_controller).set_blackboard_key(BB_TRAVEL_DESTINATION, pick(surrounding_turfs));
        }
    }

    /** Opens the reroll menu to change strains */
    // tg: code/modules/antagonists/blob/powers.dm:360
    public virtual async DmTask strain_reroll()
    {
        if (!Dm.truthy(free_strain_rerolls) && blob_points < BLOB_POWER_REROLL_COST)
        {
            to_chat(this, span_warning(I18n.T("You need at least [] resources to reroll your strain again!", BLOB_POWER_REROLL_COST)));
            return;
        }

        await open_reroll_menu();
    }

    /** Controls changing strains */
    // tg: code/modules/antagonists/blob/powers.dm:368
    public virtual async DmTask open_reroll_menu()
    {
        if (strain_choices == null)
        {
            strain_choices = Dm.list();

            DmList new_strains = Dm.sub(GLOB.valid_blobstrains.Copy(), blobstrain.type) as DmList;
            for (float unused = 1, unused__end = BLOB_POWER_REROLL_CHOICES; unused <= unused__end; unused++)
            {
                if (!Dm.truthy(length(new_strains))) // DEVIATION(DV913): fewer live strains than BLOB_POWER_REROLL_CHOICES; offer what is left
                    break;
                Type strain = pick_n_take(new_strains) as Type;

                image strain_icon = image(Dm.resource("icons/mob/nonhuman-player/blob.dmi"), icon_state: "blob_core");
                strain_icon.color = Dm.initial(strain, (datum_blobstrain p) => p.color);

                string info_text = span_boldnotice(I18n.T("[]", Dm.initial(strain, (datum_blobstrain p) => p.name)));
                info_text += Dm.text("<br>[]", span_notice(I18n.T("[]", Dm.initial(strain, (datum_blobstrain p) => p.analyzerdescdamage))));
                if (Dm.initial(strain, (datum_blobstrain p) => p.analyzerdesceffect) != null)
                    info_text += Dm.text("<br>[]", span_notice(I18n.T("[]", Dm.initial(strain, (datum_blobstrain p) => p.analyzerdesceffect))));

                datum_radial_menu_choice choice = Dm.@new<datum_radial_menu_choice>();
                choice.image = strain_icon;
                choice.info = info_text;

                strain_choices[Dm.initial(strain, (datum_blobstrain p) => p.name)] = choice;
            }
        }

        object strain_result = await show_radial_menu(this, this, strain_choices, radius: BLOB_REROLL_RADIUS, tooltips: TRUE);
        if (strain_result == null)
            return;

        if (!Dm.truthy(free_strain_rerolls) && !Dm.truthy(can_buy(BLOB_POWER_REROLL_COST)))
            return;

        foreach (object _other_strain in Dm.each(GLOB.valid_blobstrains))
        {
            Type other_strain = _other_strain as Type;
            if (Dm.eq(Dm.initial(other_strain, (datum_blobstrain p) => p.name), strain_result))
            {
                await set_strain(other_strain);

                if (Dm.truthy(free_strain_rerolls))
                    free_strain_rerolls -= 1;

                last_reroll_time = world.time;
                strain_choices = null;

                return;
            }
        }
    }
}

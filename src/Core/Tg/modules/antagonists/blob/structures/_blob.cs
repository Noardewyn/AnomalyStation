// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/structures/_blob.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the blob structure base (its growth, pulse, damage, resistances, analyzer and examine reports), the normal blob
// and the special base of cores, nodes, factories and resource blobs with their claim, pulse, expansion and reinforcement. The var
// blocks are generated (D111).

//I will need to recode parts of this but I am way too tired atm //I don't know who left this comment but they never did come back
// tg: code/modules/antagonists/blob/structures/_blob.dm:2
public partial class obj_structure_blob : obj_structure
{
    // tg: code/modules/antagonists/blob/structures/_blob.dm:40
    [DmParams("mapload", "owner_overmind")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object owner_overmind = Dm.arg(__extra, 0);
        object dot = base.Initialize(mapload, Dm.forward(__extra, owner_overmind));
        ADD_TRAIT(this, TRAIT_CHASM_DESTROYED, INNATE_TRAIT);
        register_context();
        if (Dm.truthy(owner_overmind))
        {
            overmind = owner_overmind as mob_eye_blob;
            Dm.append(ref overmind.all_blobs, this);
        }
        Dm.append(ref GLOB.blobs, this); //Keep track of the blob in the normal list either way
        Waiting.NoSleep(setDir(pick(GLOB.cardinals)));
        update_appearance();
        if (Dm.truthy(atmosblock))
            air_update_turf(TRUE, TRUE);
        Waiting.NoSleep(ConsumeTile());
        if (!QDELETED(this)) //Consuming our tile can in rare cases cause us to del
            Waiting.NoSleep(AddElement(typeof(datum_element_swabable), CELL_LINE_TABLE_BLOB, CELL_VIRUS_TABLE_GENERIC, 2, 2));
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:56
    public override object add_context(atom source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        object dot = base.add_context(source, context, held_item, user);

        if (!isovermind(user))
            return dot;

        if (this is obj_structure_blob_normal)
            context[SCREENTIP_CONTEXT_CTRL_LMB] = I18n.T("Create strong blob");
        if (this is obj_structure_blob_shield && !(this is obj_structure_blob_shield_reflective))
            context[SCREENTIP_CONTEXT_CTRL_LMB] = I18n.T("Create reflective blob");

        if (point_return >= 0)
            context[SCREENTIP_CONTEXT_ALT_LMB] = I18n.T("Remove blob");

        return CONTEXTUAL_SCREENTIP_SET;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:72
    public virtual void creation_action() //When it's created by the overmind, do this.
    {
        return;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:75
    public override object Destroy(float? force = null)
    {
        if (Dm.truthy(atmosblock))
        {
            atmosblock = FALSE;
            air_update_turf(TRUE, FALSE);
        }
        if (overmind != null)
        {
            Dm.remove(ref overmind.all_blobs, this);
            Dm.remove(ref overmind.blobs_legit, this); //if it was in the legit blobs list, it isn't now
            overmind = null;
        }
        Dm.remove(ref GLOB.blobs, this); //it's no longer in the all blobs list either
        playsound(this.loc, Dm.resource("sound/effects/splat.ogg"), 50, TRUE); //Expand() is no longer broken, no check necessary.
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:87
    [DmParams()]
    public override async DmTask<object> blob_act(obj_structure_blob attacking_blob = null)
    {
        return null;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:90
    [DmParams("neighbour")]
    public override async DmTask<object> Adjacent(atom neighbor = null, atom target = null, atom_movable mover = null, params object[] __extra)
    {
        object dot = await base.Adjacent(neighbor, target, mover, __extra);
        if (Dm.truthy(dot))
        {
            float result = 0;
            float direction = get_dir(this, neighbor);
            DmList dirs = Dm.list(Dm.kv(Dm.text("[]", NORTHWEST), Dm.list(NORTH, WEST)), Dm.kv(Dm.text("[]", NORTHEAST), Dm.list(NORTH, EAST)), Dm.kv(Dm.text("[]", SOUTHEAST), Dm.list(SOUTH, EAST)), Dm.kv(Dm.text("[]", SOUTHWEST), Dm.list(SOUTH, WEST)));
            foreach (object A in Dm.each(dirs))
            {
                if (Dm.eq(direction, text2num(A)))
                {
                    foreach (object B in Dm.each(dirs[A]))
                    {
                        object C = Dm.locate<obj_structure_blob>(get_step(this, Dm.num(B)));
                        if (Dm.truthy(C))
                            result++;
                    }
                }
            }
            Dm.remove(ref dot, result - 1);
        }
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:104
    public override object block_superconductivity()
    {
        return atmosblock;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:107
    [DmParams("T", "vertical")]
    public override object can_atmos_pass__proc(turf target_turf = null, float? vertical = null)
    {
        vertical ??= FALSE;
        return Dm.not(atmosblock);
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:110
    [DmParams()]
    public override async DmTask<object> update_icon(float? updates = null, params object[] __extra) //Updates color based on overmind color if we have an overmind.
    {
        object dot = await base.update_icon(updates, __extra);
        if (overmind != null)
        {
            await add_atom_colour(overmind.blobstrain.color, FIXED_COLOUR_PRIORITY);
            area A = get_area(this) as area;
            if (!Dm.truthy(Dm.bitand(A.area_flags, BLOBS_ALLOWED)))
                await add_atom_colour(BlendRGB(overmind.blobstrain.color, COLOR_WHITE, 0.5f), FIXED_COLOUR_PRIORITY); //lighten it to indicate an off-station blob
        }
        else
            await remove_atom_colour(FIXED_COLOUR_PRIORITY);
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:120
    public virtual async DmTask<object> Be_Pulsed()
    {
        if (pulse_timestamp <= world.time) // COOLDOWN_FINISHED(src, pulse_timestamp)
        {
            await ConsumeTile();
            if (heal_timestamp <= world.time) // COOLDOWN_FINISHED(src, heal_timestamp)
            {
                atom_integrity = min(max_integrity, Dm.num(atom_integrity) + health_regen);
                heal_timestamp = world.time + 20; // COOLDOWN_START(src, heal_timestamp, 20)
            }
            update_appearance();
            pulse_timestamp = world.time + 10; // COOLDOWN_START(src, pulse_timestamp, 10)
            return TRUE; //we did it, we were pulsed!
        }
        return FALSE; //oh no we failed
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:131
    public virtual async DmTask ConsumeTile()
    {
        foreach (atom thing in Dm.each<atom>(loc))
        {
            if (!Dm.truthy(thing.can_blob_attack()))
                continue;
            if (isliving(thing) && overmind != null && !HAS_TRAIT(thing, TRAIT_BLOB_ALLY)) // Make sure to inject strain-reagents with automatic attacks when needed.
            {
                await overmind.blobstrain.attack_living((mob_living)thing);
                continue; // Don't smack them twice though
            }
            await thing.blob_act(this);
        }
        if (iswallturf(loc))
            await ((atom)loc).blob_act(this); //don't ask how a wall got on top of the core, just eat it
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:142
    public virtual object blob_attack_animation(atom A = null, object controller = null) //visually attacks an atom
    {
        obj_effect_temp_visual_blob O = Dm.@new<obj_effect_temp_visual_blob>(this.loc);
        Waiting.NoSleep(O.setDir(dir));
        area my_area = get_area(this) as area;
        if (Dm.truthy(controller))
        {
            mob_eye_blob BO = controller as mob_eye_blob;
            O.color = BO.blobstrain.color;
            if (!Dm.truthy(Dm.bitand(my_area.area_flags, BLOBS_ALLOWED)))
                O.color = BlendRGB(O.color, COLOR_WHITE, 0.5f); //lighten it to indicate an off-station blob
            O.alpha = 200;
        }
        else if (overmind != null)
        {
            O.color = overmind.blobstrain.color;
            if (!Dm.truthy(Dm.bitand(my_area.area_flags, BLOBS_ALLOWED)))
                O.color = BlendRGB(O.color, COLOR_WHITE, 0.5f); //lighten it to indicate an off-station blob
        }
        if (A != null)
            Waiting.NoSleep(O.do_attack_animation(A)); //visually attack the whatever
        return O; //just in case you want to do something to the animation.
    }

    /// Can this blob structure make further blobs? For special cases (e.g. blobs not going past crit mass count if not ending the round)
    // tg: code/modules/antagonists/blob/structures/_blob.dm:161
    public virtual object can_make_blob(mob_eye_blob controller = null)
    {
        // If it's not being done with a controller, it's being done automatically. Because it's not player-controlled, it's not worth worrying about.
        if (controller == null)
            return TRUE;
        // If it's not supposed to end the round and it's at the win count, don't make more. (400 tiles is still a lot to fight through...)
        if (!Dm.truthy(controller.end_round_on_victory) && (controller.blobs_legit.len >= controller.blobwincount))
        {
            balloon_alert(controller, I18n.T("max tiles reached!"));
            return FALSE;
        }
        // Otherwise, it's probably fine.
        return TRUE;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:172
    public virtual async DmTask<object> expand(turf T = null, mob_eye_blob controller = null, float? expand_reaction = null)
    {
        expand_reaction ??= 1;
        if (T == null)
        {
            DmList dirs = Dm.list(1, 2, 4, 8);
            for (float i = 1, i__end = 4; i <= i__end; i++)
            {
                object dirn = pick(dirs);
                dirs.Remove(dirn);
                T = get_step(this, Dm.num(dirn));
                if (!Dm.truthy(Dm.locate<obj_structure_blob>(T)))
                    break;
                else
                    T = null;
            }
        }
        if (T == null)
            return null;
        float make_blob = TRUE; //can we make a blob?

        if (!Dm.truthy(can_make_blob(controller)))
            make_blob = FALSE;

        if (isspaceturf(T) && !Dm.truthy(Dm.locate<obj_structure_lattice>(T)) && prob(80))
        {
            make_blob = FALSE;
            playsound(this.loc, Dm.resource("sound/effects/splat.ogg"), 50, TRUE); //Let's give some feedback that we DID try to spawn in space, since players are used to it
            balloon_alert(controller, I18n.T("failed to expand!"));
        }

        await ConsumeTile(); //hit the tile we're in, making sure there are no border objects blocking us
        if (!Dm.truthy(await T.CanPass(this, get_dir(T, this)))) //is the target turf impassable
        {
            make_blob = FALSE;
            await T.blob_act(this); //hit the turf if it is
        }
        foreach (atom A in Dm.each<atom>(T))
        {
            if (!Dm.truthy(await A.CanPass(this, get_dir(T, this)))) //is anything in the turf impassable
                make_blob = FALSE;
            if (!Dm.truthy(A.can_blob_attack()))
                continue;
            if (isliving(A) && overmind != null && controller == null) // Make sure to inject strain-reagents with automatic attacks when needed.
            {
                await overmind.blobstrain.attack_living((mob_living)A);
                continue; // Don't smack them twice though
            }
            await A.blob_act(this); //also hit everything in the turf
        }

        if (Dm.truthy(make_blob)) //well, can we?
        {
            obj_structure_blob B = Dm.@new<obj_structure_blob_normal>(this.loc, (controller is var or__1 && Dm.truthy(or__1) ? or__1 : overmind));
            B.set_density(TRUE);
            if (Dm.truthy(await T.Enter(B))) //NOW we can attempt to move into the tile
            {
                B.set_density(Dm.initial(B, (obj_structure_blob p) => p.density));
                await B.forceMove(T);
                area Ablob = get_area(B) as area;
                if (Dm.truthy(Dm.bitand(Ablob.area_flags, BLOBS_ALLOWED))) //Is this area allowed for winning as blob?
                    Dm.append(ref overmind.blobs_legit, B);
                else if (controller != null)
                    B.balloon_alert(overmind, I18n.T("off-station, won't count!"));
                B.update_appearance();
                if (B.overmind != null && Dm.truthy(expand_reaction))
                    await B.overmind.blobstrain.expand_reaction(this, B, T, controller);
                return B;
            }
            else
            {
                blob_attack_animation(T, controller);
                await T.blob_act(this); //if we can't move in hit the turf again
                qdel(B); //we should never get to this point, since we checked before moving in. destroy the blob so we don't have two blobs on one tile
                return null;
            }
        }
        else
            blob_attack_animation(T, controller); //if we can't, animate that we attacked
        return null;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:233
    [DmParams("severity")]
    public override async DmTask<object> emp_act(object severity = null, params object[] __extra)
    {
        object dot = await base.emp_act(severity, __extra);
        if (Dm.truthy(Dm.bitand(dot, EMP_PROTECT_SELF)))
            return dot;
        if (Dm.gt(severity, 0))
        {
            if (overmind != null)
                await overmind.blobstrain.emp_reaction(this, severity);
            if (prob(100 - Dm.num(severity) * 30))
                Dm.@new<obj_effect_temp_visual_emp>(get_turf(this));
        }
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:243
    public override async DmTask<object> zap_act(object power = null, object zap_flags = null)
    {
        if (overmind != null)
        {
            if (Dm.truthy(overmind.blobstrain.tesla_reaction(this, power)))
                await take_damage(Dm.num(power) * 1.25e-3f, BURN, ENERGY);
        }
        else
            await take_damage(Dm.num(power) * 1.25e-3f, BURN, ENERGY);
        Dm.remove(ref power, Dm.num(power) * 2.5e-3f); //You don't get to do it for free
        return await base.zap_act(power, zap_flags); //You don't get to do it for free
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:252
    public override async DmTask<object> extinguish()
    {
        object dot = await base.extinguish();
        if (overmind != null)
            await overmind.blobstrain.extinguish_reaction(this);
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:257
    public override object hulk_damage()
    {
        return 15;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:260
    public override object analyzer_act(mob_living user = null, obj_item tool = null)
    {
        user.changeNext_move(CLICK_CD_MELEE);
        to_chat(user, I18n.T("<b>The analyzer beeps once, then reports:</b><br>"));
        Dm.output_to(user, sound(Dm.resource("sound/machines/ping.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
        if (overmind != null)
        {
            to_chat(user, I18n.T("<b>Progress to Critical Mass:</b> []", span_notice(I18n.T("[]/[].", overmind.blobs_legit.len, overmind.blobwincount))));
            to_chat(user, ((DmList)chemeffectreport(user)).Join("\n"));
        }
        else
            to_chat(user, I18n.T("<b>Blob core neutralized. Critical mass no longer attainable.</b>"));
        to_chat(user, ((DmList)typereport(user)).Join("\n"));
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:272
    public virtual object chemeffectreport(mob user = null)
    {
        DmList dot = null;
        dot = Dm.list();
        if (overmind != null)
        {
            Dm.append(ref dot, Dm.list(I18n.T("<b>Material: <font color=\"[]\">[]</font>[]</b>", overmind.blobstrain.color, overmind.blobstrain.name, span_notice(I18n.T("."))),
                I18n.T("<b>Material Effects:</b> []", span_notice(I18n.T("[]", overmind.blobstrain.analyzerdescdamage))),
                I18n.T("<b>Material Properties:</b> []", span_notice(I18n.T("[]", (overmind.blobstrain.analyzerdesceffect is var or__1 && Dm.truthy(or__1) ? or__1 : I18n.T("N/A")))))));
        }
        else
            Dm.append(ref dot, I18n.T("<b>No Material Detected!</b>"));
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:282
    public virtual object typereport(mob user = null)
    {
        return Dm.list(I18n.T("<b>Blob Type:</b> []", span_notice(I18n.T("[]", uppertext(Dm.initial(this, (obj_structure_blob p) => p.name))))),
                            I18n.T("<b>Health:</b> []", span_notice(I18n.T("[]/[]", atom_integrity, max_integrity))),
                            I18n.T("<b>Effects:</b> []", span_notice(I18n.T("[]", scannerreport()))));
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:289
    public override async DmTask<object> attack_animal(mob user = null, DmList modifiers = null)
    {
        if (Dm.truthy(user.has_faction(ROLE_BLOB))) //sorry, but you can't kill the blob as a blobbernaut
            return null;
        await base.attack_animal(user, modifiers);
        return null;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:294
    public override object play_attack_sound(object damage_amount = null, string damage_type = null, object damage_flag = null, params object[] __extra)
    {
        damage_type ??= BRUTE;
        damage_flag ??= 0;
        switch (damage_type)
        {
            case BRUTE:
                if (Dm.truthy(damage_amount))
                    playsound(this.loc, Dm.resource("sound/effects/blob/attackblob.ogg"), 50, TRUE);
                else
                    playsound(this, Dm.resource("sound/items/weapons/tap.ogg"), 50, TRUE);
                break;
            case BURN:
                playsound(this.loc, Dm.resource("sound/items/tools/welder.ogg"), 100, TRUE);
                break;
        }
        return null;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:304
    [DmParams("damage_amount", "damage_type", "damage_flag", "attack_dir")]
    public override async DmTask<object> run_atom_armor(object damage_amount = null, object damage_type = null, object damage_flag = null, object attack_dir = null, float? armour_penetration = null)
    {
        damage_flag ??= 0;
        switch (Dm.str(damage_type))
        {
            case BRUTE:
                damage_amount = Dm.num(damage_amount) * brute_resist;
                break;
            case BURN:
                damage_amount = Dm.num(damage_amount) * fire_resist;
                break;
            default:
                return 0;
        }
        object armor_protection = 0;
        if (Dm.truthy(damage_flag))
            armor_protection = get_armor_rating(damage_flag);
        damage_amount = round(Dm.num(damage_amount) * (100 - Dm.num(armor_protection)) * 0.01f, 0.1f);
        if (overmind != null && Dm.truthy(damage_flag))
            damage_amount = await overmind.blobstrain.damage_reaction(this, damage_amount, damage_type, damage_flag);
        return damage_amount;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:320
    [DmParams("damage_amount", "damage_type", "damage_flag", "sound_effect", "attack_dir")]
    public override async DmTask<object> take_damage(object damage_amount = null, string damage_type = null, object damage_flag = null, float? sound_effect = null, object attack_dir = null, float? armour_penetration = null)
    {
        damage_type ??= BRUTE;
        damage_flag ??= 0;
        sound_effect ??= 1;
        object dot = await base.take_damage(damage_amount, damage_type, damage_flag, sound_effect, attack_dir, armour_penetration);
        if (Dm.truthy(dot) && Dm.num(atom_integrity) > 0)
            update_appearance();
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:325
    public override async DmTask atom_destruction(object damage_flag = null)
    {
        if (overmind != null)
            await overmind.blobstrain.death_reaction(this, damage_flag);
        await base.atom_destruction(damage_flag);
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:330
    public virtual object change_to(object type = null, object controller = null)
    {
        if (!ispath(type))
            throw Dm.CRASH("change_to(): invalid type for blob", "code/modules/antagonists/blob/structures/_blob.dm", 332);
        obj_structure_blob B = Dm.@new((Type)type, this.loc, controller) as obj_structure_blob;
        B.creation_action();
        B.update_appearance();
        Waiting.NoSleep(B.setDir(dir));
        qdel(this);
        return B;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:340
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        datum_atom_hud hud_to_check = GLOB.huds[DATA_HUD_MEDICAL_ADVANCED] as datum_atom_hud;
        if (HAS_TRAIT(user, TRAIT_RESEARCH_SCANNER) || Dm.truthy(hud_to_check.hud_users[user]))
        {
            Dm.append(ref dot, I18n.T("<b>Your HUD displays an extensive report...</b><br>"));
            if (overmind != null)
                Dm.append(ref dot, overmind.blobstrain.examine(user));
            else
                Dm.append(ref dot, I18n.T("<b>Core neutralized. Critical mass no longer attainable.</b>"));
            Dm.append(ref dot, chemeffectreport(user));
            Dm.append(ref dot, typereport(user));
        }
        else
        {
            if ((user == overmind || isobserver(user)) && overmind != null)
                Dm.append(ref dot, overmind.blobstrain.examine(user));
            Dm.append(ref dot, I18n.T("It seems to be made of [].", get_chem_name()));
        }
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:356
    public virtual object scannerreport()
    {
        return I18n.T("A generic blob. Looks like someone forgot to override this proc, adminhelp this.");
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:359
    public virtual object get_chem_name()
    {
        if (overmind != null)
            return overmind.blobstrain.name;
        return I18n.T("some kind of organic tissue");
    }
}

// tg: code/modules/antagonists/blob/structures/_blob.dm:364
public partial class obj_structure_blob_normal : obj_structure_blob
{
    // tg: code/modules/antagonists/blob/structures/_blob.dm:373
    [DmParams("mapload", "owner_overmind")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object owner_overmind = Dm.arg(__extra, 0);
        object dot = base.Initialize(mapload, Dm.forward(__extra, owner_overmind));
        update_integrity(initial_integrity);
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:377
    public override object scannerreport()
    {
        if (Dm.num(atom_integrity) <= 15)
            return I18n.T("Currently weak to brute damage.");
        return I18n.T("N/A");
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:382
    [DmParams()]
    public override object update_name(float? updates = null)
    {
        object dot = base.update_name(updates);
        name = I18n.T("[][]", (Dm.num(atom_integrity) <= 15) ? I18n.T("fragile ") : (overmind != null ? null : I18n.T("dead ")), Dm.initial(this, (obj_structure_blob_normal p) => p.name));
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:386
    [DmParams()]
    public override object update_desc(float? updates = null)
    {
        object dot = base.update_desc(updates);
        if (Dm.num(atom_integrity) <= 15)
            desc = I18n.T("A thin lattice of slightly twitching tendrils.");
        else if (overmind != null)
            desc = I18n.T("A thick wall of writhing tendrils.");
        else
            desc = I18n.T("A thick wall of lifeless tendrils.");
        return dot;
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:395
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("blob[]", (Dm.num(atom_integrity) <= 15) ? "_damaged" : null);

        /// - [] TODO: Move this elsewhere
        if (Dm.num(atom_integrity) <= 15)
            brute_resist = BLOB_BRUTE_RESIST;
        else if (overmind != null)
            brute_resist = BLOB_BRUTE_RESIST * 0.5f;
        else
            brute_resist = BLOB_BRUTE_RESIST * 0.5f;
        return await base.update_icon_state(__extra);
    }
}

// tg: code/modules/antagonists/blob/structures/_blob.dm:407
public partial class obj_structure_blob_special : obj_structure_blob // Generic type for nodes/factories/cores/resource
{
    // tg: code/modules/antagonists/blob/structures/_blob.dm:422
    public virtual void reinforce_area(object seconds_per_tick = null) // Used by cores and nodes to upgrade their surroundings
    {
        if (Dm.truthy(strong_reinforce_range))
        {
            foreach (obj_structure_blob_normal B in Dm.each<obj_structure_blob_normal>(range(strong_reinforce_range, this)))
            {
                if (SPT_PROB(BLOB_REINFORCE_CHANCE, seconds_per_tick))
                    B.change_to(typeof(obj_structure_blob_shield_core), overmind);
            }
        }
        if (Dm.truthy(reflector_reinforce_range))
        {
            foreach (obj_structure_blob_shield B in Dm.each<obj_structure_blob_shield>(range(reflector_reinforce_range, this)))
            {
                if (SPT_PROB(BLOB_REINFORCE_CHANCE, seconds_per_tick))
                    B.change_to(typeof(obj_structure_blob_shield_reflective_core), overmind);
            }
        }
    }

    // tg: code/modules/antagonists/blob/structures/_blob.dm:432
    public virtual async DmTask pulse_area(mob_eye_blob pulsing_overmind = null, float? claim_range = null, float? pulse_range = null, float? expand_range = null)
    {
        claim_range ??= 10;
        pulse_range ??= 3;
        expand_range ??= 2;
        if (QDELETED(pulsing_overmind))
            pulsing_overmind = overmind;
        await Be_Pulsed();
        float expanded = FALSE;
        if (prob(70 * ((float)1 / BLOB_EXPAND_CHANCE_MULTIPLIER)) && Dm.truthy(await expand()))
            expanded = TRUE;
        DmList blobs_to_affect = Dm.list();
        foreach (obj_structure_blob B in Dm.each<obj_structure_blob>(urange(claim_range, this, 1)))
            Dm.append(ref blobs_to_affect, B);
        shuffle_inplace(blobs_to_affect);
        foreach (object L in Dm.each(blobs_to_affect))
        {
            obj_structure_blob B = L as obj_structure_blob;
            if (B.overmind == null && prob(30))
            {
                B.overmind = pulsing_overmind; //reclaim unclaimed, non-core blobs.
                B.update_appearance();
            }
            float distance = get_dist(get_turf(this), get_turf(B));
            float expand_probablity = max(20 - distance * 8, 1);
            if (Dm.truthy(await B.Adjacent(this)))
                expand_probablity = 20;
            if (distance <= expand_range)
            {
                float can_expand = TRUE;
                if (blobs_to_affect.len >= 120 && !(B.heal_timestamp <= world.time)) // COOLDOWN_FINISHED(B, heal_timestamp)
                    can_expand = FALSE;
                if (Dm.truthy(can_expand) && B.pulse_timestamp <= world.time && prob(expand_probablity * BLOB_EXPAND_CHANCE_MULTIPLIER)) // COOLDOWN_FINISHED(B, pulse_timestamp)
                {
                    if (!Dm.truthy(expanded))
                    {
                        obj_structure_blob newB = await B.expand(null, null, Dm.not(expanded)) as obj_structure_blob; //expansion falls off with range but is faster near the blob causing the expansion
                        if (newB != null)
                            expanded = TRUE;
                    }
                }
            }
            if (distance <= pulse_range)
                await B.Be_Pulsed();
        }
    }
}

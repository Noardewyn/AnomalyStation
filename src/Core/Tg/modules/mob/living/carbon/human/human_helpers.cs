// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/carbon/human/human_helpers.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the M2 subset (the types this file declares first in .dme order, rules 2.3, and the roots of its slots, from the
// M2 contracts step; P2's translations), and the visible name (M2 F1): update_visible_name, get_visible_name, get_face_name
// and get_id_name of the human; the assignment and authentication names (M9 slice G); randomize_human_appearance (syndicate N1c,
// D316: the lone operative); calculate_fitness (gaps SL1, D333); the scars' formatting and loading, the full copy of a human
// and the item heal of robotic limbs; the persistent scars (increment_scar_slot, load_persistent_scars, save_persistent_scars).

// tg: code/modules/mob/living/carbon/human/human_helpers.dm:9
public partial class mob_living_carbon_human : mob_living_carbon
{
    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:2  (M7x slice E)
    public override object canBeHandcuffed()
    {
        if (num_hands < 2)
            return FALSE;
        return TRUE;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:9
    public virtual object get_assignment(string if_no_id = null, string if_no_job = null, float? hand_first = null)
    {
        if_no_id ??= "No id";
        if_no_job ??= "No job";
        hand_first ??= TRUE;
        object dot = null;
        obj_item_card_id id = get_idcard(hand_first) as obj_item_card_id;
        if (HAS_TRAIT(this, TRAIT_UNKNOWN_APPEARANCE))
            return if_no_id;
        if (id != null)
            dot = id.assignment;
        else
        {
            if (wear_id is obj_item_modular_computer pda)
                dot = pda.saved_job;
            else
                return if_no_id;
        }
        if (!Dm.truthy(dot))
            return if_no_job;
        return dot;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:26
    public virtual object get_authentification_name(string if_no_id = null)
    {
        if_no_id ??= "Unknown";
        obj_item_card_id id = get_idcard(FALSE) as obj_item_card_id;
        if (HAS_TRAIT(this, TRAIT_UNKNOWN_APPEARANCE))
            return if_no_id;
        if (id != null)
            return id.registered_name;
        if (wear_id is obj_item_modular_computer pda)
            return pda.saved_identification;
        return if_no_id;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:38
    [SignalHandler]
    public virtual void update_visible_name()
    {
        name = (string)get_visible_name();
    }

    /// Combines get_id_name() and get_face_name() to determine a mob's name variable. Made into a separate proc as it'll be useful elsewhere
    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:43
    public override object get_visible_name(float? add_id_name = null, float? force_real_name = null)
    {
        add_id_name ??= TRUE;
        force_real_name ??= FALSE;
        DmList identity = Dm.list(null, null, null);
        if (Dm.truthy(this._listen_lookup?[COMSIG_HUMAN_GET_VISIBLE_NAME]))
            this._SendSignal(COMSIG_HUMAN_GET_VISIBLE_NAME, Dm.list(this, identity));
        object signal_face = LAZYACCESS(identity, VISIBLE_NAME_FACE);
        object signal_id = LAZYACCESS(identity, VISIBLE_NAME_ID);
        object force_set = LAZYACCESS(identity, VISIBLE_NAME_FORCED);
        if (Dm.truthy(force_set)) // our name is overriden by something
            return signal_face; // no need to null-check, because force_set will always set a signal_face

        object face_name = (signal_face == null ? get_face_name("") : signal_face);
        object id_name = (signal_id == null ? get_id_name("", honorifics: add_id_name) : signal_id);

        // We need to account for real name
        if (Dm.truthy(force_real_name))
        {
            object disguse_name = get_visible_name(add_id_name: add_id_name, force_real_name: FALSE);
            return Dm.text("[][]", real_name, Dm.eq(disguse_name, real_name) ? "" : Dm.text(" (as [])", disguse_name));
        }

        // We're just some unknown guy
        if (HAS_TRAIT(this, TRAIT_UNKNOWN_APPEARANCE) || HAS_TRAIT(this, TRAIT_INVISIBLE_MAN))
            return "Unknown";

        // We have a face and an ID
        if (Dm.truthy(face_name) && Dm.truthy(id_name))
        {
            object normal_id_name = get_id_name(""); // need to check base ID name to avoid "John (as Captain John)"
            if (Dm.eq(normal_id_name, face_name))
                return id_name; // (this turns "John" into "Captain John")
            if (Dm.truthy(add_id_name))
                return Dm.text("[] (as [])", face_name, id_name);
        }

        // Just go down the list of stuff we recorded
        return (face_name is var or__1 && Dm.truthy(or__1) ? or__1 : (id_name is var or__2 && Dm.truthy(or__2) ? or__2 : "Unknown"));
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:83
    public override object get_face_name(string if_no_face = null)
    {
        if_no_face ??= "Unknown";
        if (!Dm.truthy(real_name) || Dm.truthy(is_face_obscured()))
            return if_no_face;
        return real_name;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:107
    public override object get_id_name(string if_no_id = null, float? honorifics = null)
    {
        if_no_id ??= "Unknown";
        honorifics ??= FALSE;
        if (HAS_TRAIT(this, TRAIT_UNKNOWN_APPEARANCE))
        {
            DmList identity = Dm.list(null, null, null);
            if (Dm.truthy(this._listen_lookup?[COMSIG_HUMAN_GET_FORCED_NAME]))
                this._SendSignal(COMSIG_HUMAN_GET_FORCED_NAME, Dm.list(this, identity));
            return (Dm.truthy(identity[VISIBLE_NAME_FORCED]) ? identity[VISIBLE_NAME_FACE] : if_no_id);
        }

        // either results in an ID card, a generic card, or null
        obj_item_card id = (wear_id?.GetID() ?? (wear_id as obj_item_card)) as obj_item_card;
        object name = id?.get_displayed_name(honorifics);
        return Dm.truthy(name) ? name : if_no_id;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:88
    public virtual object is_face_obscured()
    {
        if (HAS_TRAIT(this, TRAIT_UNKNOWN_APPEARANCE))
            return TRUE; //We're Unknown, no face information for you
        if (Dm.truthy(Dm.bitand(obscured_slots, HIDEFACE)))
            return TRUE;
        obj_item_bodypart head = get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart;
        if (head == null || HAS_TRAIT(head, TRAIT_DISFIGURED) || HAS_TRAIT(this, TRAIT_INVISIBLE_MAN)) //disfigured. use id-name if possible
            return TRUE;
        return FALSE;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:124  (M7x slice B: the gun's trigger check)
    public override object can_use_guns(obj_item G = null)
    {
        object dot = base.can_use_guns(G);
        if (G.trigger_guard == TRIGGER_GUARD_NORMAL)
        {
            if (Dm.truthy(check_chunky_fingers()))
            {
                balloon_alert(this, I18n.T("fingers are too big!"));
                return FALSE;
            }
        }
        if (HAS_TRAIT(this, TRAIT_NOGUNS))
        {
            to_chat(this, span_warning(I18n.T("You can't bring yourself to use a ranged weapon!")));
            return FALSE;
        }
        return dot;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:134
    public virtual object check_chunky_fingers()
    {
        if (HAS_TRAIT_NOT_FROM(this, TRAIT_CHUNKYFINGERS, RIGHT_ARM_TRAIT) && HAS_TRAIT_NOT_FROM(this, TRAIT_CHUNKYFINGERS, LEFT_ARM_TRAIT))
            return TRUE;
        return IS_LEFT_INDEX(active_hand_index) ? HAS_TRAIT_FROM(this, TRAIT_CHUNKYFINGERS, LEFT_ARM_TRAIT) : HAS_TRAIT_FROM(this, TRAIT_CHUNKYFINGERS, RIGHT_ARM_TRAIT);
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:143  (gaps ST2: the eyepatch's tint reads it)
    public virtual object get_eye_scars()
    {
        obj_item_organ_eyes eyes = get_organ_slot(ORGAN_SLOT_EYES) as obj_item_organ_eyes;
        if (eyes != null)
            return eyes.scarring;
        return null;
    }

    /// When we're joining the game in [/mob/dead/new_player/proc/create_character], we increment our scar slot then store the slot in our mind datum.
    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:149
    public virtual void increment_scar_slot()
    {
        string check_ckey = Dm.truthy(ckey) ? ckey : client?.ckey;
        if (!Dm.truthy(check_ckey) || mind == null || !Dm.truthy(client?.prefs.read_preference(typeof(datum_preference_toggle_persistent_scars))))
            return;

        string path = scars_savefile_path(check_ckey);
        object index = mind.current_scar_slot_index;
        if (!Dm.truthy(index))
        {
            if (Dm.truthy(fexists(path)))
            {
                var F = Dm.@new<datum_json_savefile>(path);
                index = F.get_entry("current_scar_index") is object saved && Dm.truthy(saved) ? saved : 1;
            }
            else
                index = 1;
        }

        float slot = Dm.num(index) % PERSISTENT_SCAR_SLOTS + 1;
        mind.current_scar_slot_index = slot != 0 ? slot : 1;
    }

    // tg's data/player_saves/[ckey[1]]/[ckey]/scars.sav. DEVIATION: BYOND's binary /savefile there is a JSON savefile
    // (datum_json_savefile) at the same path, with the same keys: the port has no /savefile, and nothing else reads the file.
    private static string scars_savefile_path(string check_ckey) =>
        Dm.text("data/player_saves/[]/[]/scars.sav", Dm.textchar(check_ckey, 1), check_ckey);

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:166
    public virtual object format_scars()
    {
        DmList missing_bodyparts = get_missing_limbs() as DmList;
        if (!Dm.truthy(all_scars) && !Dm.truthy(Dm.length(missing_bodyparts)))
            return null;
        string scars = "";
        foreach (object i in Dm.each(missing_bodyparts))
        {
            datum_scar scaries = Dm.@new<datum_scar>();
            scars += Dm.text("[]", scaries.format_amputated(i));
        }
        foreach (datum_scar iter_scar in Dm.each<datum_scar>(all_scars))
        {
            if (!Dm.truthy(iter_scar.fake))
                scars += Dm.text("[];", iter_scar.format());
        }
        return scars;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:180
    public virtual object load_scar(object scar_line = null, object specified_char_index = null)
    {
        DmList scar_data = splittext(scar_line, "|");
        if (LAZYLEN(scar_data) != SCAR_SAVE_LENGTH)
            return null; // invalid, should delete
        float? version = text2num(scar_data[SCAR_SAVE_VERS]);
        if (!Dm.truthy(version) || version != SCAR_CURRENT_VERSION) // get rid of scars using a incompatable version
            return null;
        if (Dm.truthy(specified_char_index) && !Dm.eq(mind?.original_character_slot_index, specified_char_index))
            return null;
        if (text2num(scar_data[SCAR_SAVE_BIOLOGY]) == null)
            return null;
        obj_item_bodypart the_part = get_bodypart(Dm.text("[]", scar_data[SCAR_SAVE_ZONE])) as obj_item_bodypart;
        datum_scar scaries = Dm.@new<datum_scar>();
        return scaries.load(the_part, scar_data[SCAR_SAVE_VERS], scar_data[SCAR_SAVE_DESC], scar_data[SCAR_SAVE_PRECISE_LOCATION], text2num(scar_data[SCAR_SAVE_SEVERITY]), text2num(scar_data[SCAR_SAVE_BIOLOGY]), text2num(scar_data[SCAR_SAVE_CHAR_SLOT]), text2num(scar_data[SCAR_SAVE_CHECK_ANY_BIO]));
    }

    /// Read all the scars we have for the designated character/scar slots, verify they're good/dump them if they're old/wrong format, create them on the user, and write the scars that passed muster back to the file
    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:196
    public virtual object load_persistent_scars()
    {
        if (!Dm.truthy(ckey) || !Dm.truthy(mind?.original_character_slot_index) || !Dm.truthy(client?.prefs.read_preference(typeof(datum_preference_toggle_persistent_scars))))
            return null;

        string path = scars_savefile_path(ckey);
        float loaded_char_slot = client.prefs.default_slot;

        if (!Dm.truthy(loaded_char_slot) || !Dm.truthy(fexists(path)))
            return FALSE;
        var F = Dm.@new<datum_json_savefile>(path);
        if (F == null)
            return null;

        object char_index = mind.original_character_slot_index;
        object scar_index = Dm.truthy(mind.current_scar_slot_index) ? mind.current_scar_slot_index
            : Dm.truthy(F.get_entry("current_scar_index")) ? F.get_entry("current_scar_index") : 1;

        object scar_string = F.get_entry(Dm.text("scar[]-[]", char_index, scar_index));
        string valid_scars = "";

        foreach (object scar_line in Dm.each(splittext(sanitize_text(scar_string), ";")))
        {
            if (Dm.truthy(load_scar(scar_line, char_index)))
                valid_scars += Dm.text("[];", scar_line);
        }

        F.set_entry(Dm.text("scar[]-[]", char_index, scar_index), sanitize_text(valid_scars));
        F.save();
        return null;
    }

    /// Save any scars we have to our designated slot, then write our current slot so that the next time we call [/mob/living/carbon/human/proc/increment_scar_slot] (the next round we join), we'll be there
    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:222
    public virtual async DmTask save_persistent_scars(float? nuke = null)
    {
        nuke ??= FALSE;
        if (!Dm.truthy(ckey) || !Dm.truthy(mind?.original_character_slot_index) || !Dm.truthy(client?.prefs.read_preference(typeof(datum_preference_toggle_persistent_scars))))
            return;

        string path = scars_savefile_path(ckey);
        var F = Dm.@new<datum_json_savefile>(path);
        object char_index = mind.original_character_slot_index;
        object scar_index = Dm.truthy(mind.current_scar_slot_index) ? mind.current_scar_slot_index
            : Dm.truthy(F.get_entry("current_scar_index")) ? F.get_entry("current_scar_index") : 1;

        if (Dm.truthy(nuke))
        {
            F.set_entry(Dm.text("scar[]-[]", char_index, scar_index), "");
            F.save();
            return;
        }

        foreach (datum_wound iter_wound in Dm.each<datum_wound>(all_wounds))
            await iter_wound.remove_wound(); // so we can get the scars for open wounds

        object valid_scars = format_scars();
        F.set_entry(Dm.text("scar[]-[]", char_index, scar_index), sanitize_text(valid_scars));
        // tg keeps sanitize_integer's default range (0 to 1) here, so a slot past 1 is written as 0
        F.set_entry("current_scar_index", sanitize_integer(scar_index));
        F.save();
    }

    ///copies over clothing preferences like underwear to another human
    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:244  (the syndicate campaign G1c, D316: the fake identity kit's manifest picture)
    public virtual void copy_clothing_prefs(mob_living_carbon_human destination = null)
    {
        destination.underwear = underwear;
        destination.underwear_color = underwear_color;
        destination.undershirt = undershirt;
        destination.socks = socks;
        destination.jumpsuit_style = jumpsuit_style;
    }

    /// Fully randomizes everything according to the given flags.
    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:253  (syndicate N1c, D316: the lone operative's body)
    public virtual async DmTask randomize_human_appearance(float? randomize_flags = null)
    {
        randomize_flags ??= ALL;
        var preferences = await Dm.new_async<datum_preferences>(await Dm.new_async<datum_client_interface>());

        foreach (datum_preference preference in Dm.each<datum_preference>(get_preferences_in_priority_order()))
        {
            if (!Dm.truthy(preference.included_in_randomization_flags(randomize_flags)))
                continue;

            if (Dm.truthy(preference.is_randomizable()))
                preference.apply_to_human(this, preference.create_random_value(preferences), preferences);
        }

        await fully_replace_character_name(real_name, generate_random_mob_name());
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:271
    public virtual async DmTask set_mob_height(float? new_height = null, float? update_dna = null)
    {
        new_height ??= HUMAN_HEIGHT_MEDIUM;
        update_dna ??= TRUE;
        base_mob_height = new_height.Value;
        await update_mob_height();
        if (Dm.truthy(update_dna))
            dna?.update_ui_block(typeof(datum_dna_block_identity_height));
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:284
    public virtual async DmTask update_mob_height()
    {
        float old_height = mob_height;
        obj_item_bodypart_chest chest = get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart_chest;
        mob_height = Dm.num((chest?.update_mob_heights(this) is var or__1 && Dm.truthy(or__1) ? or__1 : base_mob_height));
        if (old_height != mob_height)
        {
            await regenerate_icons();
            readjust_atom_huds();
        }
        // SEND_SIGNAL(src, COMSIG_HUMAN_HEIGHT_UPDATED, old_height) (rules 11.1 (e), a statement)
        if (Dm.truthy(this._listen_lookup?[COMSIG_HUMAN_HEIGHT_UPDATED]))
            this._SendSignal(COMSIG_HUMAN_HEIGHT_UPDATED, Dm.list(this, old_height));
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:297
    public virtual object get_base_mob_height()
    {
        return base_mob_height;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:308
    public virtual async DmTask<object> make_full_human_copy(turf location = null, client quirk_client = null)
    {
        mob_living_carbon_human clone = await Dm.new_async<mob_living_carbon_human>(location);

        await clone.fully_replace_character_name(null, dna.real_name);
        copy_clothing_prefs(clone);
        clone.age = age;
        clone.voice = voice;
        clone.pitch = pitch;
        await dna.copy_dna(clone.dna, COPY_DNA_SE | COPY_DNA_SPECIES | COPY_DNA_MUTATIONS);

        await clone.dress_up_as_job(SSjob.get_job(job) as datum_job);

        foreach (datum_quirk original_quircks in Dm.each<datum_quirk>(quirks))
            await clone.add_quirk(original_quircks.type, override_client: client, announce: FALSE);

        foreach (object personality_type in Dm.each(personalities))
            await clone.add_personality(personality_type);

        await clone.updateappearance(mutcolor_update: TRUE, mutations_overlay_update: TRUE);

        return clone;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:332  (gaps SL1, D333: the fitness a novice athlete sees on examine)
    public override object calculate_fitness()
    {
        float fitness_modifier = 1;
        if (HAS_TRAIT(this, TRAIT_HULK))
            fitness_modifier *= 2;
        if (HAS_TRAIT(this, TRAIT_STRENGTH))
            fitness_modifier *= 1.5f;
        if (HAS_TRAIT(this, TRAIT_ROD_SUPLEX))
            fitness_modifier *= 2; // To be able to suplex a rod, you must possess an incredible amount of power
        if (HAS_TRAIT(this, TRAIT_EASILY_WOUNDED))
            fitness_modifier /= 2;
        if (HAS_TRAIT(this, TRAIT_GAMER))
            fitness_modifier /= 1.5f;
        if (HAS_TRAIT(this, TRAIT_GRABWEAKNESS))
            fitness_modifier /= 1.5f;

        object athletics_level = (mind?.get_skill_level(typeof(datum_skill_athletics)) is var or__1 && Dm.truthy(or__1) ? or__1 : 1);

        float min_damage = 0;
        float max_damage = 0;
        foreach (object body_zone in Dm.each(GLOB.limb_zones))
        {
            obj_item_bodypart part = get_bodypart((string)body_zone) as obj_item_bodypart;
            if (part == null || part.unarmed_damage_high <= 0 || HAS_TRAIT(part, TRAIT_PARALYSIS))
                continue;
            min_damage += part.unarmed_damage_low;
            max_damage += part.unarmed_damage_high;
        }

        float damage = ((min_damage / 4) + (max_damage / 4)) / 2; // We expect you to have 4 functional limbs- if you have fewer you're probably not going to be so good at lifting

        return ceil(damage * (ceil(Dm.num(athletics_level) / 2)) * fitness_modifier * maxHealth);
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:362
    public virtual async DmTask<object> item_heal(mob user = null, object brute_heal = null, object burn_heal = null, object heal_message_brute = null, object heal_message_burn = null, object required_bodytype = null)
    {
        obj_item_bodypart affecting = get_bodypart(check_zone(user.zone_selected) as string) as obj_item_bodypart;
        if (affecting == null || !Dm.truthy(Dm.bitand(affecting.bodytype, required_bodytype)))
        {
            to_chat(user, span_warning(I18n.T("[] is already in good condition!", affecting)));
            return FALSE;
        }

        bool brute_damaged = affecting.brute_dam > 0;
        bool burn_damaged = affecting.burn_dam > 0;

        bool nothing_to_heal = ((Dm.num(brute_heal) <= 0 || !brute_damaged) && (Dm.num(burn_heal) <= 0 || !burn_damaged));
        if (nothing_to_heal)
        {
            to_chat(user, span_notice(I18n.T("[] is already in good condition!", affecting)));
            return FALSE;
        }

        await update_damage_overlays();
        string message;
        if ((brute_damaged && Dm.num(brute_heal) > 0) && (burn_damaged && Dm.num(burn_heal) > 0))
            message = I18n.T("[] and [] on", heal_message_brute, heal_message_burn);
        else if (brute_damaged && Dm.num(brute_heal) > 0)
            message = I18n.T("[] on", heal_message_brute);
        else
            message = I18n.T("[] on", heal_message_burn);
        await affecting.heal_damage(brute_heal, burn_heal, required_bodytype: required_bodytype);
        user.visible_message(span_notice(I18n.T("[] fixes some of the [] []'s [].", user, message, this, affecting.name)),
            span_notice(I18n.T("You fix some of the [] [] [].", message, this == user ? I18n.T("your") : I18n.T("[]'s", this), affecting.name)));
        return TRUE;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:391
    public virtual async DmTask set_eye_color(object color_left = null, object color_right = null)
    {
        if (!Dm.truthy(color_right))
            color_right = color_left;
        eye_color_left = (string)color_left;
        eye_color_right = (string)color_right;
        // Doesn't assign eye color if they already have one from their type
        obj_item_organ_eyes eyes = get_organ_by_type(typeof(obj_item_organ_eyes)) as obj_item_organ_eyes;
        if (eyes is obj_item_organ_eyes && !Dm.truthy(Dm.initial(eyes, (obj_item_organ_eyes p) => p.eye_color_left)) && !Dm.truthy(Dm.initial(eyes, (obj_item_organ_eyes p) => p.eye_color_right)))
        {
            eyes.eye_color_left = color_left;
            eyes.eye_color_right = color_right;
            await eyes.refresh(this, FALSE);
        }
    }
}

// tg: code/modules/mob/living/carbon/human/human_helpers.dm:80
public partial class mob_living_carbon : mob_living
{
    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:80
    public virtual object get_face_name(string if_no_face = null)
    {
        if_no_face ??= "Unknown";
        return real_name;
    }

    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:104
    public virtual object get_id_name(string if_no_id = null, float? honorifics = null)
    {
        if_no_id ??= "Unknown";
        honorifics ??= FALSE;
        return null;
    }
}

// M4a P5: tg's human get_idcard (the access chain is /mob/living/get_access's COMSIG_MOB_RETRIEVE_ACCESS, answered by the
// worn or held ID card, cards_ids.dm:245; M3's dev access list, DV23, is retired).
public partial class mob_living_carbon_human : mob_living_carbon
{
    // tg: code/modules/mob/living/carbon/human/human_helpers.dm:117
    public override object get_idcard(object hand_first = null)
    {
        hand_first ??= TRUE;
        object dot = base.get_idcard(hand_first);
        if (Dm.truthy(dot) && Dm.truthy(hand_first))
            return dot;
        //Check inventory slots
        object worn = wear_id?.GetID();
        return Dm.truthy(worn) ? worn : belt?.GetID();
    }
}

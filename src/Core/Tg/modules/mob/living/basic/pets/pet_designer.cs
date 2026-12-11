// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/pets/pet_designer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
// Pet Day's pet customization: the PetBuilder window a player opens from the lobby, and the pet in its carrier the player spawns with.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// GLOBAL_LIST_INIT(pet_options, ...) and GLOBAL_LIST_EMPTY(customized_pets) (__DEFINES/__globals.dm), expanded inline (rules 10.6, 11.1 (b))
public partial class datum_controller_global_vars : datum_controller
{
    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:7
    public DmList pet_options;

    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:7
    public virtual void InitGlobalpet_options()
    {
        pet_options = Dm.list(
            ("Dog", Dm.list(typeof(mob_living_basic_pet_dog_corgi), typeof(mob_living_basic_pet_dog_pug), typeof(mob_living_basic_pet_dog_bullterrier), typeof(mob_living_basic_pet_dog_corgi_puppy), typeof(mob_living_basic_pet_dog_corgi_exoticcorgi))),
            ("Cat", Dm.list(typeof(mob_living_basic_pet_cat_tabby), typeof(mob_living_basic_pet_cat), typeof(mob_living_basic_pet_cat_kitten))),
            ("Fox", Dm.list(typeof(mob_living_basic_pet_fox))),
            ("Vermin", Dm.list(typeof(mob_living_basic_mothroach), typeof(mob_living_basic_spider_maintenance), typeof(mob_living_basic_mouse))),
            ("Bird", Dm.list(typeof(mob_living_basic_parrot))));
    }

    // tg: code/_globalvars/lists/mobs.dm  GLOBAL_LIST_EMPTY(customized_pets): the players' pet customizations by their client's ref
    public DmList customized_pets;

    public virtual void InitGlobalcustomized_pets()
    {
        customized_pets = Dm.list();
    }
}

// tg: code/modules/mob/living/basic/pets/pet_designer.dm:33
public partial class datum_pet_customization : datum
{
    // tg's var/static lists, kept per world (translation-rules 10.6)
    public static ref DmList custom_pet_carriers => ref TgState.Current.datum_pet_customization__custom_pet_carriers;
    public static ref DmList pet_possible_emotes => ref TgState.Current.datum_pet_customization__pet_possible_emotes;
    public static ref DmList possible_colors => ref TgState.Current.datum_pet_customization__possible_colors;

    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:68
    [DmParams("player_client")]
    public override async DmTask New(params object[] __extra)
    {
        client player_client = Dm.arg(__extra, 0) as client;
        await base.New();
        if (custom_pet_carriers == null)
        {
            DmList carriers = await setup_pet_carriers(); // a ref property cannot be held across the await
            custom_pet_carriers = carriers;
        }
        pet_carrier = possible_colors[1];
        GLOB.customized_pets[REF(player_client)] = this;
    }

    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:75
    public virtual async DmTask<DmList> setup_pet_carriers()
    {
        DmList list_to_return = Dm.list();

        var demo_carrier = await Dm.new_async(typeof(obj_item_pet_carrier)) as obj_item_pet_carrier;
        demo_carrier.open = FALSE;
        demo_carrier.update_appearance();

        foreach (string color in Dm.each<string>(possible_colors))
        {
            await demo_carrier.set_greyscale(possible_colors[color]);
            // DEVIATION(DV1336): tg's icon2base64(getFlatIcon(demo_carrier, no_anim = TRUE)) is the carrier's GAGS icon and its state,
            // which the client draws (D104: the server renders no pictures), as DV150's strip window does
            list_to_return[color] = Dm.list(("icon", demo_carrier.icon is DmResource resource ? resource.Path : demo_carrier.icon), ("icon_state", demo_carrier.icon_state));
        }
        qdel(demo_carrier);
        return list_to_return;
    }

    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:88
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "PetBuilder");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:94
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        data["pet_name"] = custom_name;
        data["pet_path"] = selected_path;
        data["pet_gender"] = pet_gender;
        data["pet_trick_name"] = pet_trick_name;
        data["pet_specie"] = pet_specie;
        data["pet_types"] = Dm.list();
        data["pet_options"] = Dm.list();
        foreach (string pet_option in Dm.each<string>(GLOB.pet_options))
        {
            Dm.append(data["pet_types"] as DmList, pet_option);
            Dm.append(data["pet_options"] as DmList, retrieve_pet_options(pet_option, GLOB.pet_options[pet_option] as DmList));
        }
        data["pet_carrier"] = pet_carrier;

        data["carrier_options"] = Dm.list();
        foreach (string carrier_option in Dm.each<string>(custom_pet_carriers))
        {
            DmList picture = custom_pet_carriers[carrier_option] as DmList;
            Dm.append(data["carrier_options"] as DmList, Dm.list(Dm.list(
                ("carrier_color", carrier_option),
                ("carrier_icon", picture["icon"]),
                ("carrier_icon_state", picture["icon_state"]))));
        }

        data["pet_possible_emotes"] = Dm.list();
        foreach (Type emote in Dm.each<Type>(pet_possible_emotes))
            Dm.append(data["pet_possible_emotes"] as DmList, Dm.initial(emote, (datum_emote e) => e.key));

        return data;
    }

    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:121
    public override object ui_state(mob user = null)
    {
        return GLOB.always_state;
    }

    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:124
    public virtual DmList retrieve_pet_options(string pet_specie, DmList input_list)
    {
        DmList pet_options = Dm.list();
        foreach (Type pet_type in Dm.each<Type>(input_list))
        {
            Dm.append(pet_options, Dm.list(Dm.list(
                ("pet_specie", pet_specie),
                ("pet_name", Dm.initial(pet_type, (mob_living m) => m.name)),
                ("pet_icon", Dm.initial(pet_type, (mob_living m) => m.icon) is DmResource resource ? resource.Path : Dm.initial(pet_type, (mob_living m) => m.icon)),
                ("pet_path", pet_type),
                ("pet_icon_state", Dm.initial(pet_type, (mob_living m) => m.icon_state)))));
        }
        return pet_options;
    }

    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:136
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        await base.ui_act(action, @params, ui, state);
        switch (action)
        {
            case "finalize_pet":
                Type pet_type = text2path(@params["selected_path"] as string) as Type;
                foreach (string pet_category in Dm.each<string>(GLOB.pet_options))
                {
                    DmList pet_list = GLOB.pet_options[pet_category] as DmList;
                    if (Dm.truthy(pet_list.Find(pet_type)))
                    {
                        selected_path = pet_type;
                        break;
                    }
                }

                object trick_name = @params["selected_trick_name"];
                if (Dm.truthy(trick_name) && Dm.truthy(await sanitize_name(trick_name)))
                    pet_trick_name = trick_name as string;

                object pet_name = @params["selected_pet_name"];
                if (Dm.truthy(pet_name) && Dm.truthy(await sanitize_name(pet_name)))
                    custom_name = pet_name;

                switch (@params["selected_gender"] as string)
                {
                    case "male":
                        pet_gender = MALE;
                        break;
                    case "female":
                        pet_gender = FEMALE;
                        break;
                    case "neuter":
                        pet_gender = NEUTER;
                        break;
                }

                if (@params["selected_trick_moves"] is DmList trick_moves && Dm.length(trick_moves) > 0)
                {
                    foreach (object trick_move in Dm.each<object>(trick_moves.Copy()))
                    {
                        if (Dm.length(GLOB.emote_list[Dm.lowertext(trick_move as string)]) == 0)
                            trick_moves.Remove(trick_move);
                    }
                    pet_trick_moves = trick_moves;
                }

                object selected_color = @params["selected_carrier"];
                if (selected_color != null)
                    pet_carrier = selected_color;

                object selected_specie = @params["selected_specie"];
                if (selected_specie != null)
                    pet_specie = selected_specie as string;
                ui.close();
                break;
        }

        return TRUE;
    }

    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:182
    public virtual async DmTask create_pet(mob_living spawned, client player_client)
    {
        var carrier = await Dm.new_async(typeof(obj_item_pet_carrier), get_turf(spawned)) as obj_item_pet_carrier;
        carrier.open = FALSE;
        carrier.update_appearance();
        object final_color = possible_colors[pet_carrier];
        if (!Dm.truthy(final_color))
            final_color = COLOR_BLUE;
        await carrier.set_greyscale(final_color);
        var our_pet = await Dm.new_async(selected_path, get_turf(spawned)) as mob_living; //spawning these in nullspace leads to runtimes
        our_pet.gender = pet_gender;

        if (Dm.truthy(custom_name))
            await our_pet.fully_replace_character_name(our_pet.name, custom_name);

        if (Dm.truthy(pet_trick_name))
            (our_pet.ai_controller as datum_ai_controller).set_blackboard_key(BB_TRICK_NAME, pet_trick_name);
        if (pet_trick_moves != null)
            (our_pet.ai_controller as datum_ai_controller).override_blackboard_key(BB_TRICK_SEQUENCE, pet_trick_moves);
        await our_pet.befriend(spawned);
        await carrier.add_occupant(our_pet);
        await spawned.put_in_hands(carrier, forced: TRUE);
        GLOB.customized_pets.Remove(REF(player_client));
        qdel(this);
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/pets/pet_designer.dm:52  our cached pet carrier icons
    internal DmList datum_pet_customization__custom_pet_carriers;

    // tg: :54  possible emotes our pet can run
    internal DmList datum_pet_customization__pet_possible_emotes = Dm.list(typeof(datum_emote_flip), typeof(datum_emote_jump), typeof(datum_emote_spin));

    // tg: :60  list of carrier colors we can pick from
    internal DmList datum_pet_customization__possible_colors = Dm.list(Dm.kv("Blue", COLOR_BLUE), Dm.kv("Red", COLOR_RED), Dm.kv("Yellow", COLOR_YELLOW), Dm.kv("Green", COLOR_GREEN));
}

using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Character;

/// <summary>
/// The loadout (modules/loadout/): its categories and items, the preference and its sanitizing, the menu's middleware (one item a
/// slot, two pocket items, the buttons), equipping over the job's outfit (each category's override, the job colours, the names,
/// the layer, the lipstick, the wallet), the preview's visual-only pass, and the character page's height and PDA preferences.
/// </summary>
public class LoadoutTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 11, seed: seed);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    private static datum_preference_middleware_loadout Manager(datum_preferences prefs) =>
        Dm.locate<datum_preference_middleware_loadout>(prefs.middleware);

    private static datum_preference LoadoutEntry => (datum_preference)GLOB.preference_entries[typeof(datum_preference_loadout)];

    private static void SetLoadout(datum_preferences prefs, params (Type Path, DmList Details)[] items)
    {
        DmList loadout = Dm.list();
        foreach (var (path, details) in items)
            loadout[path] = details ?? Dm.list();
        Assert.Equal(TRUE, prefs.update_preference(LoadoutEntry, loadout));
    }

    private static DmList Loadout(datum_preferences prefs) => prefs.read_preference(typeof(datum_preference_loadout)) as DmList;

    private static Type[] Keys(DmList list) => list == null ? Array.Empty<Type>() : Dm.each(list).Cast<Type>().ToArray();

    private static object Select(datum_preference_middleware_loadout manager, Type path, bool deselect = false) =>
        Waiting.NoSleep(Dm.Call(manager, "action_select_item",
            Dm.list(Dm.kv("path", Dm.text("[]", path)), Dm.kv("deselect", deselect ? TRUE : null)), null));

    private static void Dress(mob_living_carbon_human who, Type job) =>
        Waiting.Detach(SSjob.equip_rank(who, SSjob.get_job_type(job) as datum_job, who.client));

    private static obj_item Worn(mob_living_carbon_human who, float slot) => who.get_item_by_slot(slot) as obj_item;

    private static bool InBag(mob_living_carbon_human who, Type type) =>
        Dm.locate_type(type, (who.back as atom)?.contents) != null;

    [Fact]
    public void The_categories_hold_every_item_once_and_in_tab_order()
    {
        var (r, bob) = Room(18530);
        r.In(() =>
        {
            DmList categories = GLOB.all_loadout_categories;
            Assert.Equal(new[] { "Head", "Shoes", "Glasses", "Neck", "Accessory", "Suits", "Inhand", "Other" },
                Dm.each<datum_loadout_category>(categories).Select(c => Dm.str(c.category_name)).ToArray());

            int expected = 0;
            foreach (datum_loadout_category category in Dm.each<datum_loadout_category>(categories))
            {
                foreach (Type type in Dm.each<Type>(typesof(category.type_to_generate)))
                {
                    if (type != Dm.initial(type, (datum p) => p.abstract_type))
                        expected++;
                }
                foreach (datum_loadout_item item in Dm.each<datum_loadout_item>(category.associated_items))
                {
                    Assert.Same(category, item.category);
                    Assert.Same(item, GLOB.all_loadout_datums[item.item_path]);
                    Assert.False(item.item_path.IsDefined(typeof(DmInertAttribute), inherit: false), item.item_path.Name + " is inert");
                    Assert.True(Dm.truthy(item.name), item.GetType().Name);
                    Assert.True(Dm.truthy(item.ui_icon) && Dm.truthy(item.ui_icon_state), item.GetType().Name);
                }
            }
            Assert.Equal(expected, (int)Dm.length(GLOB.all_loadout_datums));
            Assert.Equal("(2 allowed)", Dm.str(((datum_loadout_category)categories[8]).category_info));

            // the menu's constant data: a tab a category, its items sorted by name
            DmList tabs = Manager(bob.client.prefs).get_constant_data()["loadout_tabs"] as DmList;
            Assert.Equal(8f, Dm.length(tabs));
            DmList head = ((DmList)tabs[1])["contents"] as DmList;
            string[] names = Dm.each<DmList>(head).Select(i => Dm.str(i["name"])).ToArray();
            Assert.Equal(names.OrderBy(n => n, StringComparer.Ordinal).ToArray(), names);
            DmList beanie = Dm.each<DmList>(head).First(i => Dm.eq(i["path"], typeof(obj_item_clothing_head_beanie)));
            Assert.Equal("Head", Dm.str(beanie["group"]));
            Assert.Equal("select_color", Dm.str(((DmList)((DmList)beanie["buttons"])[1])["act_key"]));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_menu_keeps_one_item_a_slot_and_two_pocket_items()
    {
        var (r, bob) = Room(18531);
        r.In(() =>
        {
            datum_preferences prefs = bob.client.prefs;
            datum_preference_middleware_loadout manager = Manager(prefs);
            Assert.NotNull(manager);
            Assert.Same(prefs, manager.preferences);
            Assert.Equal("loadout", Dm.str(manager.key));

            Assert.Equal(TRUE, Select(manager, typeof(obj_item_clothing_head_beanie)));
            Assert.Equal(TRUE, Select(manager, typeof(obj_item_clothing_glasses_regular)));
            Select(manager, typeof(obj_item_clothing_head_fedora));
            Assert.Equal(new[] { typeof(obj_item_clothing_glasses_regular), typeof(obj_item_clothing_head_fedora) }, Keys(Loadout(prefs)));

            // the pockets hold two: a third pushes out the first picked
            Select(manager, typeof(obj_item_lighter));
            Select(manager, typeof(obj_item_clipboard));
            Select(manager, typeof(obj_item_dyespray));
            Type[] keys = Keys(Loadout(prefs));
            Assert.DoesNotContain(typeof(obj_item_lighter), keys);
            Assert.Contains(typeof(obj_item_clipboard), keys);
            Assert.Contains(typeof(obj_item_dyespray), keys);

            Select(manager, typeof(obj_item_clipboard), deselect: true);
            Assert.DoesNotContain(typeof(obj_item_clipboard), Keys(Loadout(prefs)));

            Assert.Equal(TRUE, Waiting.NoSleep(Dm.Call(manager, "action_clear_all", Dm.list(), null)));
            Assert.Null(Loadout(prefs));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_preference_drops_unknown_paths_bad_colours_and_holiday_items()
    {
        var (r, bob) = Room(18532);
        r.In(() =>
        {
            datum_preferences prefs = bob.client.prefs;
            DmList saved = Dm.list(
                Dm.kv("/obj/item/clothing/head/beanie", Dm.list(Dm.kv(INFO_GREYSCALE, "not a colour"))),
                Dm.kv("/obj/item/clothing/neck/tie", Dm.list(Dm.kv(INFO_GREYSCALE, "#112233"))),
                Dm.kv("/obj/item/no/such/thing", Dm.list()),
                Dm.kv("/obj/item/gun/energy/pulse", Dm.list()),
                Dm.kv("/obj/item/clothing/head/costume/santa/gags", Dm.list()));
            var clean = LoadoutEntry.deserialize(saved, prefs) as DmList;
            bool festive = Dm.truthy(check_holidays(FESTIVE_SEASON));
            Type[] expected = festive
                ? new[] { typeof(obj_item_clothing_head_beanie), typeof(obj_item_clothing_neck_tie), typeof(obj_item_clothing_head_costume_santa_gags) }
                : new[] { typeof(obj_item_clothing_head_beanie), typeof(obj_item_clothing_neck_tie) };
            Assert.Equal(expected, Keys(clean));
            Assert.Null(((DmList)clean[typeof(obj_item_clothing_head_beanie)])[INFO_GREYSCALE]);
            Assert.Equal("#112233", Dm.str(((DmList)clean[typeof(obj_item_clothing_neck_tie)])[INFO_GREYSCALE]));
            Assert.Equal(TRUE, LoadoutEntry.is_valid(null, prefs));
            Assert.Equal(FALSE, LoadoutEntry.is_valid("text", prefs));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_job_outfit_is_dressed_over_by_the_loadout()
    {
        var (r, bob) = Room(18533);
        r.In(() => SetLoadout(bob.client.prefs,
            (typeof(obj_item_clothing_head_beanie), null),
            (typeof(obj_item_clothing_glasses_regular), null),
            (typeof(obj_item_clothing_neck_tie), null),
            (typeof(obj_item_clothing_shoes_sneakers), null),
            (typeof(obj_item_clothing_suit_hooded_wintercoat), null),
            (typeof(obj_item_cane), null),
            (typeof(obj_item_lighter), null)));
        r.In(() => Dress(bob, typeof(datum_job_chemist)));
        r.Step(5);
        r.In(() =>
        {
            Assert.IsType<obj_item_clothing_head_beanie>(Worn(bob, ITEM_SLOT_HEAD));
            Assert.IsType<obj_item_clothing_glasses_regular>(Worn(bob, ITEM_SLOT_EYES));
            Assert.True(InBag(bob, typeof(obj_item_clothing_glasses_science)), "the job's goggles go to the bag");
            Assert.IsType<obj_item_clothing_neck_tie>(Worn(bob, ITEM_SLOT_NECK));
            Assert.IsType<obj_item_clothing_shoes_sneakers>(Worn(bob, ITEM_SLOT_FEET));
            // the departmental coat is the job's own, the job's labcoat goes to the bag
            Assert.IsType<obj_item_clothing_suit_hooded_wintercoat_medical_chemistry>(Worn(bob, ITEM_SLOT_OCLOTHING));
            Assert.True(InBag(bob, typeof(obj_item_clothing_suit_toggle_labcoat_chemist)), "the job's labcoat goes to the bag");
            Assert.NotNull(Dm.locate<obj_item_cane>(bob.held_items));
            Assert.True(InBag(bob, typeof(obj_item_lighter)), "a pocket item goes to the bag");
            Assert.True(Dm.truthy(HAS_TRAIT(Worn(bob, ITEM_SLOT_HEAD), TRAIT_ITEM_OBJECTIVE_BLOCKED)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_clowns_shoes_stay_and_a_suit_store_item_moves()
    {
        var (r, bob) = Room(18534);
        mob_living_carbon_human ann = r.Join(5, 4, "Ann");
        r.In(() =>
        {
            SetLoadout(bob.client.prefs, (typeof(obj_item_clothing_shoes_sneakers), null));
            SetLoadout(ann.client.prefs, (typeof(obj_item_clothing_suit_hooded_wintercoat_pullover), null));
        });
        r.In(() =>
        {
            Dress(bob, typeof(datum_job_clown));
            Dress(ann, typeof(datum_job_security_officer));
        });
        r.Step(5);
        r.In(() =>
        {
            Assert.IsType<obj_item_clothing_shoes_clown_shoes>(Worn(bob, ITEM_SLOT_FEET));
            Assert.True(InBag(bob, typeof(obj_item_clothing_shoes_sneakers)), "the clown's loadout shoes go to his bag");
            Assert.IsType<obj_item_clothing_suit_hooded_wintercoat_pullover>(Worn(ann, ITEM_SLOT_OCLOTHING));
            Assert.True(InBag(ann, typeof(obj_item_clothing_suit_armor_vest_alt_sec)), "the officer's vest goes to the bag");
            Assert.True(InBag(ann, typeof(obj_item_gun_energy_disabler)), "the normal-sized suit storage item goes to the bag");
            Assert.Null(Worn(ann, ITEM_SLOT_SUITSTORE));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Colours_names_layers_and_skins_reach_the_equipped_items()
    {
        var (r, bob) = Room(18535);
        r.In(() => SetLoadout(bob.client.prefs,
            (typeof(obj_item_clothing_head_beanie), Dm.list(Dm.kv(INFO_GREYSCALE, "#FF0000#00FF00"))),
            (typeof(obj_item_clothing_suit_apron_overalls), null),
            (typeof(obj_item_clothing_accessory_pride), Dm.list(Dm.kv(INFO_LAYER, TRUE), Dm.kv(INFO_RESKIN, "Bisexual Pride"))),
            (typeof(obj_item_toy_plush_beeplushie), Dm.list(Dm.kv(INFO_NAMED, "Buzz")))));
        r.In(() => Dress(bob, typeof(datum_job_paramedic)));
        r.Step(5);
        r.In(() =>
        {
            Assert.Equal("#FF0000#00FF00", Dm.str(Worn(bob, ITEM_SLOT_HEAD).greyscale_colors));
            // the overalls take the paramedic's colour from their job palette
            Assert.Equal("#28324b", Dm.str(Worn(bob, ITEM_SLOT_OCLOTHING).greyscale_colors));
            var pin = Dm.locate<obj_item_clothing_accessory_pride>(bob.get_all_gear(INCLUDE_ACCESSORIES) as DmList);
            Assert.NotNull(pin);
            Assert.Equal(TRUE, pin.above_suit);
            Assert.Contains("bi", Dm.str(pin.icon_state));
            var plush = Dm.locate_type(typeof(obj_item_toy_plush_beeplushie), (bob.back as atom).contents) as obj_item;
            Assert.Equal("Buzz", Dm.str(plush.name));
            Assert.True(Dm.truthy(HAS_TRAIT(plush, TRAIT_WAS_RENAMED)));

            // the job colour falls back from the job to its department to the default
            var overall = (datum_loadout_item)GLOB.all_loadout_datums[typeof(obj_item_clothing_suit_apron_overalls)];
            Assert.Equal(COLOR_JOB_MED_GENERIC, Dm.str(overall.get_job_color(Dm.@new<datum_outfit_job_doctor>())));
            Assert.Equal(COLOR_JOB_DEFAULT, Dm.str(overall.get_job_color(Dm.@new<datum_outfit>())));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_layer_button_and_the_lipstick_style_reach_the_body()
    {
        var (r, bob) = Room(18536);
        r.In(() =>
        {
            datum_preferences prefs = bob.client.prefs;
            datum_preference_middleware_loadout manager = Manager(prefs);
            Select(manager, typeof(obj_item_clothing_accessory_waistcoat));
            var waistcoat = (datum_loadout_item)GLOB.all_loadout_datums[typeof(obj_item_clothing_accessory_waistcoat)];
            Assert.Contains(Dm.each<DmList>(waistcoat.get_ui_buttons()), b => Dm.eq(b["act_key"], "set_layer"));
            Assert.Equal(TRUE, Waiting.NoSleep(waistcoat.handle_loadout_action(manager, bob, "set_layer", Dm.list())));
            Assert.Equal(TRUE, ((DmList)Loadout(prefs)[typeof(obj_item_clothing_accessory_waistcoat)])[INFO_LAYER]);
            Waiting.NoSleep(waistcoat.handle_loadout_action(manager, bob, "set_layer", Dm.list()));
            Assert.Equal(FALSE, ((DmList)Loadout(prefs)[typeof(obj_item_clothing_accessory_waistcoat)])[INFO_LAYER]);

            SetLoadout(prefs, (typeof(obj_item_lipstick), Dm.list(Dm.kv(INFO_LAYER, UPPER_LIP), Dm.kv(INFO_GREYSCALE, "#00FF00"))));
        });
        r.In(() => Dress(bob, typeof(datum_job_assistant)));
        r.Step(5);
        r.In(() =>
        {
            var lipstick = Dm.locate_type(typeof(obj_item_lipstick), (bob.back as atom).contents) as obj_item_lipstick;
            Assert.Equal("lipstick_upper", lipstick.style);
            Assert.Equal("#00FF00", lipstick.lipstick_color);
            Assert.Equal("lipstick_upper", Dm.str(bob.lip_style));
            Assert.Equal("#00FF00", Dm.str(bob.lip_color));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_wallet_takes_the_id_card_once_the_character_is_set_up()
    {
        var (r, bob) = Room(18537);
        r.In(() => SetLoadout(bob.client.prefs, (typeof(obj_item_storage_wallet), null)));
        r.In(() => Dress(bob, typeof(datum_job_assistant)));
        r.Step(5);
        r.In(() =>
        {
            Assert.IsType<obj_item_card_id_advanced>(Worn(bob, ITEM_SLOT_ID)); // not before the setup finishes
            bob._SendSignal(COMSIG_HUMAN_CHARACTER_SETUP_FINISHED, Dm.list(bob));
            var wallet = Worn(bob, ITEM_SLOT_ID) as obj_item_storage_wallet;
            Assert.NotNull(wallet);
            Assert.NotNull(Dm.locate<obj_item_card_id_advanced>(wallet.contents));
            Assert.False(Dm.truthy(bob._listen_lookup?[COMSIG_HUMAN_CHARACTER_SETUP_FINISHED]));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_preview_shows_the_worn_items_and_spawns_nothing_in_the_bag()
    {
        var (r, bob) = Room(18538);
        r.In(() =>
        {
            SetLoadout(bob.client.prefs,
                (typeof(obj_item_clothing_head_beanie), Dm.list(Dm.kv(INFO_GREYSCALE, "#123456#654321"))),
                (typeof(obj_item_toy_plush_beeplushie), Dm.list(Dm.kv(INFO_NAMED, "Buzz"))));
            var dummy = Dm.@new<mob_living_carbon_human_dummy>(locate(6, 6, 1));
            Waiting.NoSleep(dummy.equip_outfit_and_loadout(typeof(datum_outfit_job_assistant), bob.client.prefs, TRUE));
            obj_item hat = Worn(dummy, ITEM_SLOT_HEAD);
            Assert.IsType<obj_item_clothing_head_beanie>(hat);
            Assert.Equal("#123456#654321", Dm.str(hat.greyscale_colors));
            Assert.False(Dm.truthy(HAS_TRAIT(hat, TRAIT_ITEM_OBJECTIVE_BLOCKED)));
            Assert.Null(Dm.locate_type(typeof(obj_item_toy_plush_beeplushie), dummy.get_all_gear() as DmList));
            qdel(dummy);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_species_that_needs_its_outfit_keeps_its_helmet()
    {
        var (r, bob) = Room(18539);
        r.In(() =>
        {
            bob.set_species(typeof(datum_species_plasmaman));
            SetLoadout(bob.client.prefs, (typeof(obj_item_clothing_head_beanie), null));
        });
        r.In(() => Dress(bob, typeof(datum_job_assistant)));
        r.Step(5);
        r.In(() =>
        {
            Assert.IsNotType<obj_item_clothing_head_beanie>(Worn(bob, ITEM_SLOT_HEAD));
            Assert.True(InBag(bob, typeof(obj_item_clothing_head_beanie)), "the hat goes to the bag");
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_height_and_the_pda_preferences_apply()
    {
        var (r, bob) = Room(18540);
        r.In(() =>
        {
            datum_preferences prefs = bob.client.prefs;
            var height = (datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_mob_height)];
            Assert.Equal("Average", Dm.str(prefs.read_preference(typeof(datum_preference_choiced_mob_height))));
            Assert.Equal(TRUE, prefs.update_preference(height, "Tall"));
            height.apply_to_human(bob, "Tall", prefs);
            Assert.Equal((float)HUMAN_HEIGHT_TALL, bob.mob_height);
            // the spacer's heights are not offered: an unknown choice falls back to the default
            prefs.update_preference(height, "Tallest");
            Assert.Equal("Average", Dm.str(prefs.read_preference(typeof(datum_preference_choiced_mob_height))));

            // the spacer's quirk takes the height's place
            prefs.all_quirks = Dm.list(Dm.initial(typeof(datum_quirk_spacer_born), (datum_quirk p) => p.name));
            Assert.Equal(FALSE, height.is_accessible(prefs));
            prefs.all_quirks = Dm.list();

            Assert.Equal(MESSENGER_RINGTONE_DEFAULT, Dm.str(prefs.read_preference(typeof(datum_preference_text_pda_ringtone))));
            Assert.Equal(TRUE, prefs.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_text_pda_ringtone)], "<honk>"));
            Assert.Equal("honk", Dm.str(prefs.read_preference(typeof(datum_preference_text_pda_ringtone))));
            Assert.Equal(TRUE, prefs.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_pda_theme)], PDA_THEME_RETRO_NAME));
        });
        r.In(() => Dress(bob, typeof(datum_job_assistant)));
        r.Step(5);
        r.In(() =>
        {
            var pda = Dm.locate<obj_item_modular_computer_pda>(bob.get_all_gear() as DmList);
            Assert.NotNull(pda);
            Assert.Equal(PDA_THEME_RETRO, pda.device_theme);
            var messenger = Dm.locate<datum_computer_file_program_messenger>(pda.stored_files);
            Assert.Equal("honk", Dm.str(messenger.ringtone));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_preferences_middleware_goes_with_them()
    {
        var (r, bob) = Room(18541);
        r.In(() =>
        {
            var prefs = Dm.@new<datum_preferences>(Dm.@new<datum_client_interface>());
            datum_preference_middleware_loadout manager = Manager(prefs);
            Assert.NotNull(manager);
            qdel(prefs);
            Assert.True(QDELETED(manager));
            Assert.Null(manager.preferences);
        });
        r.AssertNoRuntimes();
    }
}

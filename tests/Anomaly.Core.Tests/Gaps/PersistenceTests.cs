using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// What a round keeps for the next ones (SSpersistence): tg's json_database files, the recent maps, the piggy banks' money, the
/// framed and album photos with the picture logs they load from, the trophy fish, the messages in bottles, the wall engravings, the
/// prisoner tattoos, the trophy cases' trophies, the randomized recipes, the admins' custom outfits and the persistent scars. Each kind is saved in one world and loaded by a fresh world that is
/// given the first world's files; every file stays in the worlds' memory.
/// </summary>
public class PersistenceTests
{
    private static AudioRoom Room(ulong seed, IDmFileSystem files = null)
    {
        var r = new AudioRoom(16, 11, seed: seed);
        if (files != null)
            r.In(() => DmWorldState.Current.Files = files);
        r.Step(Second);
        return r;
    }

    private static IDmFileSystem Files(AudioRoom r) => r.In(() => DmWorldState.Current.Files);

    private static void Flag(Type entry) => ((datum_config_entry)config.entries_by_type[entry]).config_entry_value = TRUE;

    [Fact]
    public void A_json_database_saves_its_keys_and_a_fresh_one_reads_them_back_or_its_backup()
    {
        var r = Room(18570);
        r.In(() =>
        {
            var db = Dm.@new<datum_json_database>("data/test_database.json");
            Assert.Null(db.get_key("a"));
            db.set_key("a", Dm.list(1, 2));
            db.set_key("b", "two");
            Assert.False(Dm.truthy(fexists("data/test_database.json")), "the save waits for the timer");
        });
        r.Step(2);
        r.In(() =>
        {
            Assert.True(Dm.truthy(fexists("data/test_database.json")));
            // a second database of the same file is refused: tg's ASSERT
            Assert.ThrowsAny<Exception>(() => Dm.@new<datum_json_database>("data/test_database.json"));
        });
        var next = Room(18571, Files(r));
        next.In(() =>
        {
            var db = Dm.@new<datum_json_database>("data/test_database.json");
            Assert.Equal(new object[] { 1f, 2f }, ((DmList)db.get_key("a")).CopyItems());
            Assert.Equal("two", db.get_key("b"));
            Assert.NotNull(db.pick_and_take_key());
            Assert.Equal(1f, Dm.length(db.get()));
            // a broken file with a backup beside it: the backup is used and written back
            rustg_file_write("{\"c\": 3}", "data/other_database.json.savebac");
            rustg_file_write("not json", "data/other_database.json");
            var other = Dm.@new<datum_json_database>("data/other_database.json");
            Assert.Equal(3f, other.get_key("c"));
            Assert.Equal("{\"c\": 3}", Dm.str(file2text("data/other_database.json")));
        });
        Assert.Single(next.Room.Runtimes); // tg's stack_trace: the backup was used
    }

    [Fact]
    public void A_persistent_piggy_banks_money_is_back_in_the_next_round_until_it_is_broken()
    {
        var r = Room(18572);
        r.In(() =>
        {
            var piggy = Dm.@new<obj_item_piggy_bank>(locate(4, 4, 1));
            piggy.persistence_id = "test_piggy";
            Dm.@new<obj_item_holochip>(piggy, 300);
            Dm.@new<obj_item_holochip>(piggy, 50);
            Dm.@new<obj_item_stack_spacecash_c10>(piggy, 3);
            Dm.@new<obj_item_coin_iron>(piggy);
            Dm.@new<obj_item_coin_iron>(piggy);
            SSpersistence.piggy_banks_database ??= Dm.@new<datum_json_database>("data/piggy_banks.json");
            piggy.save_cash();
        });
        r.Step(2);
        float coin = r.In(() => Dm.num(Dm.@new<obj_item_coin_iron>(locate(5, 4, 1)).get_item_credit_value()));
        var next = Room(18573, Files(r));
        next.In(() =>
        {
            var piggy = Dm.@new<obj_item_piggy_bank>(locate(4, 4, 1));
            piggy.persistence_id = "test_piggy";
            SSpersistence.load_piggy_bank(piggy);
            var holochips = Dm.each<obj_item_holochip>(piggy.contents).ToList();
            Assert.Equal(350f, holochips.Sum(c => Dm.num(c.credits))); // DV1170: the type's chips come back as one
            Assert.Equal(30f, Dm.each<obj_item_stack_spacecash>(piggy.contents).Sum(c => Dm.num(c.get_item_credit_value())));
            Assert.Equal(2, Dm.each<obj_item_coin_iron>(piggy.contents).Count());
            Assert.Equal(380f + 2 * coin, Dm.num(piggy.calculate_dosh_amount()));

            // broken this round: the next save forgets it
            SSticker.current_state = GAME_STATE_PLAYING;
            Waiting.NoSleep(piggy.atom_deconstruct(FALSE));
            Assert.Contains("test_piggy", Dm.each<string>(SSpersistence.queued_broken_piggy_ids));
            var other = Dm.@new<obj_item_piggy_bank>(locate(6, 4, 1));
            other.persistence_id = "other_piggy";
            SSpersistence.save_piggy_bank(other);
            Assert.Null(SSpersistence.piggy_banks_database.get_key("test_piggy"));
            Assert.Null(SSpersistence.queued_broken_piggy_ids);
        });
        next.AssertNoRuntimes();
    }

    [Fact]
    public void A_framed_photo_and_an_album_are_back_in_the_next_round_from_the_picture_logs()
    {
        var r = Room(18574);
        mob_living_carbon_human bob = r.Join(5, 5, "Bob");
        r.In(() =>
        {
            Flag(typeof(datum_config_entry_flag_log_pictures));
            Flag(typeof(datum_config_entry_flag_picture_logging_camera));
            (get_area(locate(5, 5, 1)) as area).requires_power = FALSE;
        });
        var (photo, request) = Shoot(r, bob, 7, 5);
        var (second, request2) = Shoot(r, bob, 6, 5);
        var frame = Place<obj_structure_sign_picture_frame>(r, 5, 7);
        var album = Place<obj_item_storage_photo_album>(r, 4, 5);
        byte[] png = Png(192, 192);
        r.In(() =>
        {
            frame.persistence_id = "test_frame";
            album.persistence_id = "test_album";
            Assert.Null(photo.picture.id); // not logged until its image comes
            // framed before its image came: the frame is saved again when it does (DV1171)
            Waiting.NoSleep(bob.put_in_active_hand(photo));
            Assert.Equal(ITEM_INTERACT_SUCCESS, Waiting.NoSleep(frame.item_interaction(bob, photo)));
            Assert.Null(PhotoSeam.Develop(bob.client, request.Id, png));
            Assert.Null(PhotoSeam.Develop(bob.client, request2.Id, Png(128, 128)));
            Assert.NotNull(photo.picture.id);
            Assert.True(Dm.truthy(fexists(photo.picture.logpath)));
            Assert.Equal(photo.picture.id, SSpersistence.photo_frames_database.get_key("test_frame"));
            Assert.True(Dm.truthy(album.atom_storage.attempt_insert(second, @override: TRUE)));
            Assert.Equal(new[] { second.picture.id }, ((DmList)SSpersistence.photo_albums_database.get_key("test_album")).CopyItems());
        });
        r.Step(2);
        string id = r.In(() => Dm.str(photo.picture.id));
        string caption = r.In(() => Dm.str(photo.picture.picture_desc));

        var next = Room(18575, Files(r));
        next.In(() =>
        {
            var frame2 = Dm.@new<obj_structure_sign_picture_frame>(locate(5, 7, 1));
            frame2.persistence_id = "test_frame";
            var album2 = Dm.@new<obj_item_storage_photo_album>(locate(4, 5, 1));
            album2.persistence_id = "test_album";
            // the round's start: SSpersistence loads the queued frames and albums from the databases
            qdel(SSpersistence.photo_frames_database);
            qdel(SSpersistence.photo_albums_database);
            SSpersistence.queued_photo_frames = Dm.list(frame2);
            SSpersistence.queued_photo_albums = Dm.list(album2);
            SSpersistence.load_photo_persistence();

            var framed = Assert.IsType<obj_item_photo_old>(frame2.framed);
            Assert.Equal(id, Dm.str(framed.picture.id));
            Assert.Equal(caption, Dm.str(framed.picture.picture_desc));
            Assert.Equal(png, DmWorldState.Current.Files.ReadBytes(Dm.str(framed.picture.logpath)));
            Assert.NotNull(framed.picture.picture_image);
            var kept = Assert.Single(Dm.each<obj_item_photo_old>(album2.contents));
            Assert.NotEqual(id, Dm.str(kept.picture.id));
        });
        next.AssertNoRuntimes();
    }

    [Fact]
    public void The_recent_maps_keep_the_last_three_rounds_maps()
    {
        var r = Room(18576);
        r.In(() =>
        {
            if (SSmapping.current_map == null) // the toy room loads no station map config
            {
                SSmapping.current_map = Dm.@new<datum_map_config>();
                SSmapping.current_map.map_name = "Toy Station";
            }
            string map = Dm.str(SSmapping.current_map.map_name);
            SSpersistence.saved_maps = Dm.list("A", "B", "C", "D");
            ((datum_config_entry)config.entries_by_type[typeof(datum_config_entry_number_map_vote_minimum_pop_to_remember_maps)]).config_entry_value = 0f;
            SSpersistence.collect_maps();
            Assert.Equal(new object[] { map, "A", "B" }, SSpersistence.saved_maps.CopyItems());
        });
        var next = Room(18577, Files(r));
        next.In(() =>
        {
            SSpersistence.saved_maps = Dm.list();
            SSpersistence.load_recent_maps();
            Assert.Equal(3, SSpersistence.saved_maps.len);
            Assert.Equal("A", SSpersistence.saved_maps[2]);
        });
        next.AssertNoRuntimes();
    }

    [Fact]
    public void The_bars_trophy_fish_is_back_on_its_mount_in_the_next_round()
    {
        var r = Room(18578);
        var mount = r.In(() => Dm.@new<obj_structure_fish_mount_bar>(locate(5, 4, 1)));
        r.Step(2);
        var (size, weight, date) = r.In(() =>
        {
            Assert.NotNull(mount.mounted_fish); // an empty database: tg's random first fish, saved at once
            Assert.NotNull(SSpersistence.trophy_fishes_database.get_key("Bar"));
            var goldfish = Dm.@new<obj_item_fish_goldfish>(locate(5, 4, 1));
            goldfish.name = "Goldie";
            Waiting.NoSleep(mount.add_fish(goldfish, catcher: "Bob")); // a caught fish mounted this round replaces the record
            return (Dm.num(goldfish.size), Dm.num(goldfish.weight), Dm.str(goldfish.catch_date));
        });
        r.Step(2);

        var next = Room(18579, Files(r));
        var mount2 = next.In(() => Dm.@new<obj_structure_fish_mount_bar>(locate(5, 4, 1)));
        next.In(() =>
        {
            var fish = Assert.IsType<obj_item_fish_goldfish>(mount2.mounted_fish);
            Assert.Equal("Goldie", fish.name);
            Assert.Equal("Bob", fish.catcher_name);
            Assert.Equal(date, Dm.str(fish.catch_date));
            Assert.Equal(size, Dm.num(fish.size));
            Assert.Equal(weight, Dm.num(fish.weight), 3);
            Assert.Equal(FISH_DEAD, fish.status);
            Assert.True(Dm.truthy(mount2.persistence_loaded_fish));
            Assert.True(HAS_TRAIT(fish, TRAIT_FISH_LOW_PRICE));
        });
        next.AssertNoRuntimes();
    }

    [Fact]
    public void A_bottle_tossed_in_the_sea_washes_up_from_a_spawner_in_the_next_round()
    {
        var r = Room(18581);
        mob_living_carbon_human bob = r.Join(5, 5, "Bob");
        r.In(() =>
        {
            turf sea = locate(6, 5, 1);
            ADD_TRAIT(sea, TRAIT_MESSAGE_IN_A_BOTTLE_LOCATION, "test");
            var bottle = Dm.@new<obj_item_reagent_containers_cup_glass_bottle>(bob.loc);
            var paper = Dm.@new<obj_item_paper>(bottle);
            paper.add_raw_text("Help, I am stuck on Lavaland");
            bottle.message_in_a_bottle = paper;
            Waiting.NoSleep(bob.put_in_active_hand(bottle));
            Assert.Equal(ITEM_INTERACT_SUCCESS, Waiting.NoSleep(bottle.interact_with_atom_secondary(sea, bob)));
            Assert.True(QDELETED(bottle));
            // the round's end: the papers and cash queued this round are kept too, an empty paper is not
            var cash = Dm.@new<obj_item_stack_spacecash_c10>(locate(4, 4, 1), 3);
            var blank = Dm.@new<obj_item_paper>(locate(4, 4, 1));
            SSpersistence.queued_message_bottles = Dm.list(cash, blank);
            SSpersistence.save_queued_message_bottles();
            Assert.Null(SSpersistence.queued_message_bottles);
            Assert.Equal(2f, Dm.length(SSpersistence.message_bottles_database.get()));
        });
        r.Step(2);

        var next = Room(18582, Files(r));
        next.In(() =>
        {
            for (int x = 2; x <= 4; x++)
                Dm.@new<obj_effect_spawner_message_in_a_bottle>(locate(x, 3, 1));
            Assert.Empty(Dm.each<obj_effect_spawner_message_in_a_bottle>());
            var bottles = Dm.each<obj_item_reagent_containers_cup_glass_bottle>().ToList();
            Assert.Equal(3, bottles.Count);
            var paper = Assert.IsType<obj_item_paper>(Assert.Single(bottles, b => b.message_in_a_bottle is obj_item_paper).message_in_a_bottle);
            Assert.Contains("Lavaland", Dm.str(paper.get_raw_text()));
            var cash = Assert.IsType<obj_item_stack_spacecash_c10>(Assert.Single(bottles, b => b.message_in_a_bottle is obj_item_stack_spacecash).message_in_a_bottle);
            Assert.Equal(3f, Dm.num(cash.amount));
            Assert.Single(bottles, b => b.message_in_a_bottle == null); // the database was empty for the third
            Assert.Equal(0f, Dm.length(SSpersistence.message_bottles_database.get()));
        });
        next.AssertNoRuntimes();
    }

    [Fact]
    public void A_persistent_engraving_is_back_on_a_maintenance_wall_and_its_tattoo_on_a_prisoner()
    {
        static void Map() => SSmapping.current_map = ToyMap();
        var r = Room(18583);
        r.In(() =>
        {
            Map();
            Waiting.NoSleep(((turf)locate(8, 8, 1)).ChangeTurf(typeof(turf_closed_wall)));
            var here = (area)locate(8, 8, 1).loc;
            here.area_flags_mapping = Dm.bitor(here.area_flags_mapping, PERSISTENT_ENGRAVINGS);
            Waiting.NoSleep(locate(8, 8, 1).AddComponent(typeof(datum_component_engraved), "Bob fought a carp here.", TRUE, STORY_VALUE_OKAY));
            SSpersistence.prison_tattoos_to_save = Dm.list(Dm.list(Dm.kv("story", "a carp, fought")));
            SSpersistence.save_wall_engravings();
            SSpersistence.save_prisoner_tattoos();
        });

        var next = Room(18584, Files(r));
        mob_living_carbon_human bob = next.Join(5, 5, "Bob");
        next.In(() =>
        {
            Map();
            var maintenance = Dm.@new<area_station_maintenance>();
            for (int x = 2; x <= 4; x++)
            {
                Waiting.NoSleep(((turf)locate(x, 8, 1)).ChangeTurf(typeof(turf_closed_wall)));
                var wall = (turf)locate(x, 8, 1); // the wall is a new turf
                wall.change_area((area)wall.loc, maintenance);
            }
            var kept = (DmList)Dm.json_decode(file2text("data/engravings/Toy Station_engravings.json"));
            Assert.Equal(1f, Dm.length(kept["entries"]));
            Assert.Equal(3f, Dm.length(get_area_turfs(typeof(area_station_maintenance), subtypes: TRUE)));
            Waiting.NoSleep(SSpersistence.load_wall_engravings());
            var engraved = Assert.Single(Dm.each<turf_closed>(block(2, 8, 1, 4, 8, 1)), t => t.GetComponent(typeof(datum_component_engraved)) != null);
            var engraving = (datum_component_engraved)engraved.GetComponent(typeof(datum_component_engraved));
            Assert.Equal("Bob fought a carp here.", engraving.engraved_description);
            Assert.False(Dm.truthy(engraving.persistent_save)); // an old engraving is not saved again

            SSpersistence.prison_tattoos_to_use = Dm.list();
            SSpersistence.load_prisoner_tattoos();
            var prisoner = (datum_job)SSjob.name_occupations[JOB_PRISONER];
            Assert.Equal(Dm.num(prisoner.spawn_positions), Dm.length(SSpersistence.prison_tattoos_to_use));
            bob.client.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_prisoner_crime)], "Attempted Murder");
            Waiting.NoSleep(Dm.@new<datum_outfit_job_prisoner>().post_equip(bob));
            var tattooed = Dm.each<obj_item_bodypart>(bob.get_bodyparts()).Where(p => p.GetComponent(typeof(datum_component_tattoo)) != null).ToList();
            Assert.Equal((int)Math.Min(2, Dm.num(prisoner.spawn_positions)), tattooed.Count); // the crime's two tattoos
            Assert.Equal("a carp, fought", Dm.str(((datum_component_tattoo)tattooed[0].GetComponent(typeof(datum_component_tattoo))).tattoo_description));
        });
        next.AssertNoRuntimes();
    }

    [Fact]
    public void A_trophy_with_a_plaque_is_shown_in_a_trophy_case_in_the_next_round()
    {
        var r = Room(18585);
        r.In(() =>
        {
            var trophy_case = Dm.@new<obj_structure_displaycase_trophy>(locate(5, 4, 1));
            var cup = Dm.@new<obj_item_toy_plush_carpplushie>(trophy_case);
            trophy_case.showpiece = cup;
            trophy_case.trophy_message = "Won the carp race";
            trophy_case.placer_key = "bob";
            var other = Dm.@new<obj_structure_displaycase_trophy>(locate(7, 4, 1));
            other.showpiece = Dm.@new<obj_item_toy_plush_carpplushie>(other); // no plaque: not kept
            SSpersistence.saved_trophies = Dm.list();
            SSpersistence.collect_trophies();
            SSpersistence.collect_trophies(); // the same trophy twice is kept once
            var json = (DmList)Dm.json_decode(file2text("data/trophy_items.json"));
            Assert.Equal(1f, Dm.length(json["data"]));
        });

        var next = Room(18586, Files(r));
        next.In(() =>
        {
            var trophy_case = Dm.@new<obj_structure_displaycase_trophy>(locate(5, 4, 1));
            SSpersistence.saved_trophies = Dm.list();
            SSpersistence.load_trophies();
            Assert.IsType<obj_item_showpiece_dummy>(trophy_case.showpiece);
            Assert.True(Dm.truthy(trophy_case.holographic_showpiece));
            Assert.Equal("Won the carp race", trophy_case.trophy_message);
            Assert.Equal("bob", trophy_case.placer_key);
            Assert.Equal(1f, Dm.length(SSpersistence.trophy_ui_data()));
        });
        next.AssertNoRuntimes();
    }

    [Fact]
    public void The_randomized_recipes_stay_the_same_next_round_and_the_old_recipe_paper_writes_them_down()
    {
        var r = Room(18587);
        var (reagents, catalysts, temp, ph, created) = r.In(() =>
        {
            var metalgen = (datum_chemical_reaction_randomized)GLOB.chemical_reactions_list[typeof(datum_chemical_reaction_randomized_metalgen)];
            SSpersistence.save_randomized_recipes();
            var json = (DmList)Dm.json_decode(file2text("data/RandomizedChemRecipes.json"));
            Assert.NotNull(json["/datum/chemical_reaction/randomized/metalgen"]);
            return (Dm.json_encode(metalgen.required_reagents), Dm.json_encode(metalgen.required_catalysts), Dm.num(metalgen.required_temp),
                Dm.num(metalgen.optimal_ph_min), Dm.num(metalgen.created));
        });

        var next = Room(18588, Files(r));
        next.In(() =>
        {
            GLOB.chemical_reactions_list_reactant_index = null; // the next world reads the file when it builds its reactions
            build_chemical_reactions_lists();
            var metalgen = (datum_chemical_reaction_randomized)GLOB.chemical_reactions_list[typeof(datum_chemical_reaction_randomized_metalgen)];
            Assert.Equal(reagents, Dm.json_encode(metalgen.required_reagents));
            Assert.Equal(catalysts, Dm.json_encode(metalgen.required_catalysts));
            Assert.Equal((temp, ph, created), (Dm.num(metalgen.required_temp), Dm.num(metalgen.optimal_ph_min), Dm.num(metalgen.created)));

            // the uranium recipe paper always has metalgen's recipe, every reagent of it by name
            var paper = Dm.@new<obj_item_paper_secretrecipe_metalgen>(locate(5, 4, 1));
            if (!Dm.truthy(SSpersistence.initialized))
                paper.UpdateInfo();
            string text = Dm.str(paper.get_raw_text());
            foreach (object reagent in Dm.each(metalgen.required_reagents))
                Assert.Contains(Dm.str(Dm.initial(reagent, (datum_reagent x) => x.name)), text);
            Assert.True(Dm.truthy(Waiting.NoSleep(paper.has_material_type(typeof(datum_material_uranium)))));
        });
        next.AssertNoRuntimes();
    }

    [Fact]
    public void An_admins_custom_outfit_is_in_the_outfit_manager_next_round()
    {
        var r = Room(18589);
        r.In(() =>
        {
            var outfit = Dm.@new<datum_outfit>();
            outfit.name = "Carp hunter";
            outfit.uniform = typeof(obj_item_clothing_under_rank_civilian_janitor);
            outfit.shoes = typeof(obj_item_clothing_shoes_galoshes);
            GLOB.custom_outfits = Dm.list(outfit);
            SSpersistence.save_custom_outfits();
        });

        var next = Room(18590, Files(r));
        next.In(() =>
        {
            GLOB.custom_outfits = Dm.list();
            SSpersistence.load_custom_outfits();
            var outfit = Assert.Single(Dm.each<datum_outfit>(GLOB.custom_outfits));
            Assert.Equal("Carp hunter", outfit.name);
            Assert.Equal(typeof(obj_item_clothing_under_rank_civilian_janitor), outfit.uniform);
            Assert.Equal(typeof(obj_item_clothing_shoes_galoshes), outfit.shoes);
        });
        next.AssertNoRuntimes();
    }

    [Fact]
    public void A_survivors_scars_are_back_on_their_character_next_round_unless_the_preference_is_off()
    {
        static void Character(mob_living_carbon_human who)
        {
            who.mind.original_character_slot_index = who.client.prefs.default_slot; // new_player.dm's create_character
            who.mind.original_character = (datum_weakref)WEAKREF(who);
            who.increment_scar_slot();
            who.load_persistent_scars();
        }

        var r = Room(18591);
        mob_living_carbon_human bob = r.Join(5, 5, "Bob");
        mob_living_carbon_human alice = r.Join(7, 5, "Alice");
        r.In(() =>
        {
            alice.client.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_toggle_persistent_scars)], FALSE);
            Character(bob);
            Character(alice);
            Assert.Equal(2f, Dm.num(bob.mind.current_scar_slot_index)); // a first round: slot 1 + 1
            datum_wound Cut(mob_living_carbon_human who)
            {
                var cut = (datum_wound)Waiting.NoSleep(Dm.new_async(typeof(datum_wound_slash_flesh_moderate)));
                Waiting.NoSleep(cut.apply_wound((obj_item_bodypart)who.get_bodypart(BODY_ZONE_CHEST)));
                return cut;
            }
            foreach (var who in new[] { bob, alice })
            {
                Waiting.NoSleep(Cut(who).remove_wound()); // a healed cut leaves a scar
                Cut(who); // an open one is scarred by the save (a character without scars is wiped, as tg's save_scars does)
            }
            GLOB.joined_player_list = Dm.list(bob.ckey, alice.ckey);
            Assert.Same(bob, get_mob_by_ckey(bob.ckey));
            Assert.True(Dm.truthy(bob.client.prefs.read_preference(typeof(datum_preference_toggle_persistent_scars))));
            Waiting.NoSleep(SSpersistence.collect_data()); // the open cut becomes a scar, and the scar is saved
            Assert.True(Dm.truthy(fexists("data/player_saves/b/bob/scars.sav")));
            Assert.Empty(Dm.each<datum_wound>(bob.all_wounds));
            Assert.Equal(2, Dm.each<datum_scar>(bob.all_scars).Count());
            Assert.False(Dm.truthy(fexists("data/player_saves/a/alice/scars.sav")));
        });
        string[] descriptions = r.In(() => Dm.each<datum_scar>(bob.all_scars).Select(x => Dm.str(x.description)).OrderBy(x => x).ToArray());

        var next = Room(18592, Files(r));
        mob_living_carbon_human bob2 = next.Join(5, 5, "Bob");
        next.In(() =>
        {
            Character(bob2);
            var scars = Dm.each<datum_scar>(bob2.all_scars).ToList();
            Assert.Equal(descriptions, scars.Select(x => Dm.str(x.description)).OrderBy(x => x).ToArray());
            Assert.All(scars, x => Assert.Equal(BODY_ZONE_CHEST, Dm.str(x.limb?.body_zone)));

            // a character who dies keeps no scars: the slot is wiped at the round's end
            Waiting.NoSleep(bob2.death());
            GLOB.joined_player_list = Dm.list(bob2.ckey);
            Waiting.NoSleep(SSpersistence.collect_data());
        });

        var third = Room(18593, Files(next));
        mob_living_carbon_human bob3 = third.Join(5, 5, "Bob");
        third.In(() =>
        {
            Character(bob3);
            Assert.Empty(Dm.each<datum_scar>(bob3.all_scars));
        });
        third.AssertNoRuntimes();
    }

    private static datum_map_config ToyMap()
    {
        var map = Dm.@new<datum_map_config>();
        map.map_name = "Toy Station";
        return map;
    }

    // a PNG of that size, as a client's render
    private static byte[] Png(int width, int height)
    {
        var rgba = new uint[width * height];
        for (int i = 0; i < rgba.Length; i++)
            rgba[i] = 0x406080FFu + (uint)(i % 5 << 24);
        return DmPng.Encode(width, height, rgba);
    }

    private static (obj_item_photo Photo, PhotoRequest Request) Shoot(AudioRoom r, mob_living_carbon_human who, int x, int y)
    {
        var camera = r.In(() => Dm.@new<obj_item_camera>(who.loc));
        var before = r.In(() => Dm.each<obj_item_photo>().ToList());
        r.In(() =>
        {
            camera.can_customise = FALSE;
            Waiting.NoSleep(who.put_in_active_hand(camera));
            who.client.dm_photo_requests.Clear();
        });
        r.Command(() => camera.attempt_picture(locate(x, y, 1), who));
        r.Step(Second);
        return r.In(() =>
        {
            var photo = Dm.each<obj_item_photo>().Single(p => !before.Contains(p));
            Waiting.NoSleep(who.dropItemToGround(camera));
            Waiting.NoSleep(who.dropItemToGround(photo));
            return (photo, who.client.dm_photo_requests[0]);
        });
    }
}

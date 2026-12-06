using System.IO;
using System.Text.RegularExpressions;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tests.Tg.M3Maps.P2;
using Anomaly.Core.Tests.Tools;
using Anomaly.Core.Tg;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// CentCom's types: the response team datums and outfits, the landmarks of the admin spawn points, the thunderdome camera, the
/// title screen and fake window turfs, the error room's speaking tile and rupee, the CTF spawner, the intern corpse and the supply
/// pod loading bays, plus a check that every type the CentCom map places is live.
/// </summary>
public class CentcomTypesTests(ITestOutputHelper output)
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed, int width = 13, int height = 9)
    {
        var r = new AudioRoom(width, height, seed: seed);
        r.In(() => TgStrings.Mount(DmWorldState.Of(r.World).Files, TgClone.Root));
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => ADD_TRAIT(bob, TRAIT_ADVANCEDTOOLUSER, "test"));
        r.Step(Second);
        return (r, feed, bob);
    }

    [Fact]
    public void Each_admin_spawn_landmark_adds_its_turf_to_its_list_and_is_gone()
    {
        var (r, _, _) = Room(9601);
        (Type Landmark, Func<DmList> List)[] cases =
        {
            (typeof(obj_effect_landmark_prisonwarp), () => GLOB.prisonwarp),
            (typeof(obj_effect_landmark_ert_spawn), () => GLOB.emergencyresponseteamspawn),
            (typeof(obj_effect_landmark_thunderdome_observe), () => GLOB.tdomeobserve),
            (typeof(obj_effect_landmark_thunderdome_one), () => GLOB.tdome1),
            (typeof(obj_effect_landmark_thunderdome_two), () => GLOB.tdome2),
            (typeof(obj_effect_landmark_thunderdome_admin), () => GLOB.tdomeadmin),
            (typeof(obj_effect_landmark_start_wizard), () => GLOB.wizardstart),
            (typeof(obj_effect_landmark_start_new_player), () => GLOB.newplayer_start),
        };
        int x = 1;
        foreach ((Type type, Func<DmList> list) in cases)
        {
            x++;
            turf where = r.In(() => locate(x, 7, 1) as turf);
            float before = r.In(() => Dm.num(Dm.length(list())));
            var landmark = r.In(() => Dm.@new(type, where) as obj_effect_landmark);
            r.Step(2);
            Assert.True(r.In(() => QDELETED(landmark)), type.Name + " was not deleted");
            Assert.Equal(before + 1, r.In(() => Dm.num(Dm.length(list()))));
            Assert.True(r.In(() => list().Contains(where)), type.Name + " did not list its turf");
            Assert.False(r.In(() => GLOB.landmarks_list.Contains(landmark)), type.Name + " stayed in the landmark list");
        }
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_navigate_destination_names_its_door_or_area_or_its_own_location()
    {
        var (r, _, _) = Room(9602);
        // the bridge destination keeps its location, whatever stands there
        turf bridge_turf = r.In(() => locate(3, 7, 1) as turf);
        r.In(() => Dm.@new<obj_effect_landmark_navigate_destination_bridge>(bridge_turf));
        r.Step(2);
        Assert.Equal("Bridge", r.In(() => Dm.str(GLOB.navigate_destinations[bridge_turf])));

        // with an airlock on its tile the destination takes the door's name
        turf door_turf = r.In(() => locate(5, 7, 1) as turf);
        var door = r.In(() => Dm.@new<obj_machinery_door_airlock>(door_turf));
        r.In(() => door.name = "Cargo Bay Airlock");
        r.In(() => Dm.@new<obj_effect_landmark_navigate_destination>(door_turf));
        r.Step(2);
        Assert.Equal("Cargo Bay Airlock", r.In(() => Dm.str(GLOB.navigate_destinations[door_turf])));

        // with no door it names the area
        turf area_turf = r.In(() => locate(7, 7, 1) as turf);
        var landmark = r.In(() => Dm.@new<obj_effect_landmark_navigate_destination>(area_turf));
        r.Step(2);
        string area_name = r.In(() => Dm.str(format_text(((area)get_area(area_turf)).name)));
        Assert.False(string.IsNullOrEmpty(area_name));
        Assert.Equal(area_name, r.In(() => Dm.str(GLOB.navigate_destinations[area_turf])));
        Assert.True(r.In(() => QDELETED(landmark)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_response_team_datums_fill_in_their_poll_text_and_mission()
    {
        var (r, _, _) = Room(9603);
        r.In(() =>
        {
            var blue = Dm.@new<datum_ert_blue>();
            Assert.Equal("a Code Blue Nanotrasen Emergency Response Team", Dm.str(blue.polldesc));
            Assert.Equal(0f, blue.opendoors);
            Assert.Equal(5f, blue.teamsize);
            Assert.Equal(typeof(datum_antagonist_ert_commander), blue.leader_role);
            Assert.Equal(new[] { typeof(datum_antagonist_ert_security), typeof(datum_antagonist_ert_medic), typeof(datum_antagonist_ert_engineer) },
                Dm.each<Type>(blue.roles).ToArray());
            Assert.Equal("a Code Amber Nanotrasen Emergency Response Team", Dm.str(Dm.@new<datum_ert_amber>().polldesc));
            var red = Dm.@new<datum_ert_red>();
            Assert.Equal("a Code Red Nanotrasen Emergency Response Team", Dm.str(red.polldesc));
            Assert.Equal(typeof(datum_antagonist_ert_commander_red), red.leader_role);

            // a team that names itself keeps its text
            var deathsquad = Dm.@new<datum_ert_deathsquad>();
            Assert.Equal("an elite Nanotrasen Strike Team", Dm.str(deathsquad.polldesc));
            Assert.Equal("Leave no witnesses.", deathsquad.mission);
            Assert.Equal("Delta", Dm.str(deathsquad.code));
            Assert.Equal("Deathsquad", Dm.str(deathsquad.rename_team));

            // the official's New names the station in its mission and leaves the poll text alone
            var official = Dm.@new<datum_ert_centcom_official>();
            Assert.Equal("Conduct a routine performance review of " + Dm.str(station_name()) + " and its Captain.", official.mission);
            Assert.Equal("a CentCom Official", Dm.str(official.polldesc));
            Assert.Equal(1f, official.teamsize);
            Assert.Equal(0f, official.random_names);

            var unarmed = Dm.@new<datum_ert_intern_unarmed>();
            Assert.Equal(7f, unarmed.teamsize);
            Assert.Equal("Unarmed Horde of Interns", Dm.str(unarmed.rename_team));
            Assert.Equal(typeof(datum_antagonist_ert_intern_leader_unarmed), unarmed.leader_role);
            Assert.Equal("an unpaid internship opportunity with Nanotrasen", Dm.str(unarmed.polldesc));

            // the base team has no code, so its text has a hole where the code goes
            Assert.Equal("a Code  Nanotrasen Emergency Response Team", Dm.str(Dm.@new<datum_ert>().polldesc));
            Assert.Equal(typeof(datum_map_template_shuttle_ert_bounty), Dm.@new<datum_ert_bounty_hunters>().ert_template);
            Assert.Equal(0f, Dm.@new<datum_ert_medical>().enforce_human);
            Assert.Equal("Violet", Dm.str(Dm.@new<datum_ert_medical>().code));
            Assert.Equal(4f, Dm.@new<datum_ert_militia>().teamsize);
            Assert.Equal("Rainbow", Dm.str(Dm.@new<datum_ert_erp>().code));
            Assert.Equal(4f, Dm.@new<datum_ert_janitor>().teamsize);
            Assert.Equal("Destroy any traces of paranormal activity aboard the station.", Dm.@new<datum_ert_inquisition>().mission);
            Assert.Equal(typeof(datum_antagonist_ert_marine), Dm.@new<datum_ert_marine>().leader_role);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Every_centcom_outfit_dresses_a_human_fully_with_nothing_left_on_the_floor()
    {
        var r = new AudioRoom(24, 9, seed: 9604);
        r.In(() => TgStrings.Mount(DmWorldState.Of(r.World).Files, TgClone.Root));
        Type[] outfits = typeof(datum_outfit_centcom).Assembly.GetTypes()
            .Where(t => typeof(datum_outfit_centcom).IsAssignableFrom(t) && !t.IsAbstract).OrderBy(t => t.Name, StringComparer.Ordinal).ToArray();
        Assert.True(outfits.Length >= 41, "outfits: " + outfits.Length);
        var wrong = new List<string>();
        var inert = new SortedSet<string>(StringComparer.Ordinal);
        r.In(() =>
        {
            foreach (Type type in outfits)
            {
                mob_living_carbon_human H = Dm.@new<mob_living_carbon_human>(locate(4, 4, 1));
                H.real_name = "Test Person";
                Waiting.NoSleep(H.mind_initialize());
                var outfit = Dm.@new(type) as datum_outfit;
                Waiting.NoSleep(outfit.equip(H));
                string name = type.Name;
                void Slot(Type wanted, float slot, string slot_name)
                {
                    object worn = H.get_item_by_slot(slot);
                    if (wanted == null ? worn != null : worn?.GetType() != wanted)
                        wrong.Add($"{name} {slot_name}: wanted {wanted?.Name ?? "nothing"}, wears {worn?.GetType().Name ?? "nothing"}");
                }
                Slot(outfit.uniform, ITEM_SLOT_ICLOTHING, "uniform");
                // a MOD suit on the back deploys over the suit, gloves, shoes and head slots (outfit.equip's quick deploy)
                if (H.back is not obj_item_mod_control)
                {
                    Slot(outfit.suit, ITEM_SLOT_OCLOTHING, "suit");
                    Slot(outfit.gloves, ITEM_SLOT_GLOVES, "gloves");
                    Slot(outfit.shoes, ITEM_SLOT_FEET, "shoes");
                    Slot(outfit.head, ITEM_SLOT_HEAD, "head");
                }
                Slot(outfit.mask, ITEM_SLOT_MASK, "mask");
                Slot(outfit.ears, ITEM_SLOT_EARS, "ears");
                Slot(outfit.glasses, ITEM_SLOT_EYES, "glasses");
                Slot(outfit.back, ITEM_SLOT_BACK, "back");
                Slot(outfit.belt, ITEM_SLOT_BELT, "belt");
                Slot(outfit.l_pocket, ITEM_SLOT_LPOCKET, "l_pocket");
                Slot(outfit.r_pocket, ITEM_SLOT_RPOCKET, "r_pocket");
                Slot(outfit.suit_store, ITEM_SLOT_SUITSTORE, "suit_store");

                // nothing the outfit made is left on the tile
                foreach (obj_item loose in Dm.each<obj_item>(H.loc is turf t ? t.contents : null))
                    wrong.Add($"{name}: {loose.GetType().Name} left on the floor");

                // the id carries its trim's access and assignment; the outfits that write the owner's name onto it do
                var card = H.wear_id as obj_item_card_id;
                if (outfit.id == null)
                    Assert.Null(card);
                else if (card == null)
                    wrong.Add($"{name}: no id");
                else
                {
                    if (card.GetType() != outfit.id)
                        wrong.Add($"{name}: the id is {card.GetType().Name}, wanted {outfit.id.Name}");
                    var trim = card.trim as datum_id_trim;
                    if (trim == null)
                        wrong.Add($"{name}: the id has no trim");
                    else
                    {
                        if (!Dm.eq(card.assignment, trim.assignment) || !Dm.truthy(card.assignment))
                            wrong.Add($"{name}: assignment {Dm.str(card.assignment)} vs trim {Dm.str(trim.assignment)}");
                        var access = card.GetAccess() as DmList;
                        if (Dm.num(Dm.length(access)) == 0 || Dm.each<object>(trim.access).Any(a => !access.Contains(a)))
                            wrong.Add($"{name}: the id lacks its trim's access");
                    }
                    bool names_owner = type == typeof(datum_outfit_centcom_centcom_official) || typeof(datum_outfit_centcom_ert).IsAssignableFrom(type)
                        || typeof(datum_outfit_centcom_centcom_intern).IsAssignableFrom(type) || typeof(datum_outfit_centcom_death_commando).IsAssignableFrom(type);
                    if (names_owner && !Dm.eq(card.registered_name, "Test Person"))
                        wrong.Add($"{name}: the id names {Dm.str(card.registered_name)}");
                }

                // the mindshield implant of tg's base post_equip
                if (!HAS_TRAIT(H, TRAIT_MINDSHIELD))
                    wrong.Add($"{name}: no mindshield implant");

                // the response team's headsets are locked; with an extra key their channels are recalculated, which puts a frequency outside
                // the radio band back on the common one (tg's resetChannels), and without one they stay on CentCom's
                if (typeof(datum_outfit_centcom_ert).IsAssignableFrom(type) && H.ears is obj_item_radio_headset headset)
                {
                    var extra = ((datum_outfit_centcom_ert)outfit).additional_radio;
                    if (!Dm.eq(headset.freqlock, RADIO_FREQENCY_LOCKED))
                        wrong.Add($"{name}: the headset is not locked");
                    if (extra != null && headset.keyslot2?.GetType() != extra)
                        wrong.Add($"{name}: keyslot2 is {headset.keyslot2?.GetType().Name}, wanted {extra.Name}");
                    if (Dm.num(headset.frequency) != (extra != null ? FREQ_COMMON : FREQ_CENTCOM))
                        wrong.Add($"{name}: the headset is on {Dm.str(headset.frequency)}");
                }

                foreach (obj_item worn in Dm.each<obj_item>(H.get_equipped_items(INCLUDE_POCKETS | INCLUDE_HELD)))
                {
                    if (InertSeam.IsInert(worn))
                        inert.Add(DmTypes.PathOf(worn.GetType()));
                    foreach (atom_movable inside in Dm.each<atom_movable>(worn.contents))
                        if (InertSeam.IsInert((atom)inside))
                            inert.Add(DmTypes.PathOf(inside.GetType()));
                }
                qdel(H);
            }
        });
        output.WriteLine("inert gear: " + string.Join(", ", inert));
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_clown_commando_is_clumsy_and_naive_and_the_death_squad_wears_its_visor_and_the_officers_beret()
    {
        var r = new AudioRoom(13, 9, seed: 9605);
        r.In(() => TgStrings.Mount(DmWorldState.Of(r.World).Files, TgClone.Root));
        r.In(() =>
        {
            mob_living_carbon_human clown = Dm.@new<mob_living_carbon_human>(locate(4, 4, 1));
            Waiting.NoSleep(clown.mind_initialize());
            Waiting.NoSleep(Dm.@new<datum_outfit_centcom_ert_clown>().equip(clown));
            Assert.True(HAS_MIND_TRAIT(clown, TRAIT_NAIVE));
            Assert.NotNull(clown.dna.get_mutation(typeof(datum_mutation_clumsy)));

            mob_living_carbon_human squaddie = Dm.@new<mob_living_carbon_human>(locate(5, 4, 1));
            Waiting.NoSleep(squaddie.mind_initialize());
            Waiting.NoSleep(Dm.@new<datum_outfit_centcom_death_commando>().equip(squaddie));
            Assert.NotNull(squaddie.get_organ_slot(ORGAN_SLOT_EYES) as obj_item_organ_eyes_robotic_tacvisor_deathsquad);
            Assert.Equal(FREQ_CENTCOM, Dm.num((squaddie.ears as obj_item_radio).frequency));

            // the visors of a visual-only dressing (the preview) are still put on, and nothing else is done
            mob_living_carbon_human preview = Dm.@new<mob_living_carbon_human>(locate(6, 4, 1));
            Waiting.NoSleep(Dm.@new<datum_outfit_centcom_death_commando>().equip(preview, TRUE));
            Assert.NotNull(preview.get_organ_slot(ORGAN_SLOT_EYES) as obj_item_organ_eyes_robotic_tacvisor_deathsquad);
            Assert.False(HAS_TRAIT(preview, TRAIT_MINDSHIELD));

            mob_living_carbon_human officer = Dm.@new<mob_living_carbon_human>(locate(7, 4, 1));
            Waiting.NoSleep(officer.mind_initialize());
            Waiting.NoSleep(Dm.@new<datum_outfit_centcom_death_commando_officer>().equip(officer));
            var mod = officer.back as obj_item_mod_control;
            Assert.NotNull(mod);
            var helmet = mod.get_part_from_slot(ITEM_SLOT_HEAD) as obj_item_clothing;
            var stabilizer = helmet.GetComponent(typeof(datum_component_hat_stabilizer)) as datum_component_hat_stabilizer;
            Assert.IsType<obj_item_clothing_head_helmet_space_beret>(stabilizer.attached_hat);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_speaking_tile_talks_through_its_script_and_hands_out_its_trophies()
    {
        var (r, feed, bob) = Room(9606);
        var sign = r.In(() => Dm.@new<obj_structure_signpost_salvation>(locate(8, 4, 1)));
        var tile = r.In(() => Dm.@new<obj_structure_speaking_tile>(locate(5, 4, 1)));
        r.Step(2);

        r.In(() => Waiting.Detach(tile.interact(bob)));
        r.Step(1);
        Assert.True(r.In(() => Dm.truthy(tile.speaking)));
        // a second poke while it talks is ignored
        r.In(() => Waiting.Detach(tile.interact(bob)));
        r.Step(10 * Second);
        Assert.True(feed.Any("Welcome to the error handling room."), string.Join("|", feed.Chat.Select(c => c.Html)));
        Assert.True(feed.Any("Something&#39;s goofed up bad") || feed.Any("Something's goofed up bad"));
        Assert.True(feed.Any("make a bug report."));
        Assert.Equal(1f, r.In(() => tile.times_spoken_to));
        Assert.False(r.In(() => Dm.truthy(tile.speaking)));
        // its first words reveal the signpost out of the room
        Assert.Equal(INVISIBILITY_NONE, r.In(() => Dm.num(sign.invisibility)));

        feed.Chat.Clear();
        r.In(() => Waiting.Detach(tile.interact(bob)));
        r.Step(10 * Second);
        Assert.True(feed.Any("Take that ladder up."));
        Assert.Equal(2f, r.In(() => tile.times_spoken_to));

        // the tenth speech outsources to Poly: with no Poly file the line says so, and the next ones repeat it
        r.In(() => tile.times_spoken_to = 10);
        r.In(() => Waiting.Detach(tile.interact(bob)));
        r.Step(10 * Second);
        Assert.True(feed.Any("Lets outsource this endless banter to Poly!"));
        r.In(() => Assert.Equal(new object[] { "Except the poly file is missing..." }, Dm.each<object>(tile.shenanigans).ToArray()));
        feed.Chat.Clear();
        r.In(() => Waiting.Detach(tile.interact(bob)));
        r.Step(10 * Second);
        Assert.True(feed.Any("Except the poly file is missing..."));
        r.In(() => tile.times_spoken_to = 20);
        feed.Chat.Clear();
        r.In(() => Waiting.Detach(tile.interact(bob)));
        r.Step(10 * Second);
        Assert.True(feed.Any("That's 20 times you've spoken to me by the way."));

        // the milestone trophies drop at the speaker's feet
        r.In(() => tile.times_spoken_to = 251);
        r.In(() => Waiting.Detach(tile.interact(bob)));
        r.Step(10 * Second);
        var silver = r.In(() => Dm.locate<obj_item_reagent_containers_cup_glass_trophy_silver_cup>(bob.loc));
        Assert.NotNull(silver);
        Assert.Equal("Overextending The Joke: Second Place", silver.name);
        r.In(() => tile.times_spoken_to = 5643);
        r.In(() => Waiting.Detach(tile.interact(bob)));
        r.Step(10 * Second);
        var gold = r.In(() => Dm.locate<obj_item_reagent_containers_cup_glass_trophy_gold_cup>(bob.loc));
        Assert.NotNull(gold);
        Assert.Equal("Overextending The Joke: First Place", gold.name);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_rupee_jumps_into_the_hands_of_whoever_steps_on_it_and_chimes()
    {
        var (r, _, bob) = Room(9607);
        var rupee = r.In(() => Dm.@new<obj_item_rupee>(locate(5, 4, 1)));
        r.Step(2);
        string[] colours = { COLOR_GREEN, COLOR_BLUE, COLOR_RED, COLOR_PURPLE };
        Assert.Contains(r.In(() => Dm.str(rupee.color)), colours);
        r.In(() => Waiting.NoSleep(bob.Move(locate(5, 4, 1) as turf)));
        r.Step(Second);
        Assert.True(r.In(() => rupee.loc == bob || Dm.each<atom>(bob.contents).Contains(rupee) || Dm.each<atom>(Dm.each<atom>(bob.contents).SelectMany(c => Dm.each<atom>(c.contents))).Contains(rupee)),
            "the rupee is at " + r.In(() => rupee.loc?.GetType().Name));
        Assert.NotEmpty(r.Sounds.Of(bob, "sound/misc/server-ready.ogg"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_thunderdome_camera_tells_the_entertainment_screens_when_someone_fights_in_its_area()
    {
        var (r, _, bob) = Room(9608);
        var camera = r.In(() => Dm.@new<obj_machinery_camera_motion_thunderdome>(locate(8, 4, 1)));
        var tv = r.In(() => Dm.@new<obj_machinery_computer_security_telescreen_entertainment>(locate(2, 2, 1)));
        r.Step(Second);
        Assert.Equal(new[] { CAMERANET_NETWORK_THUNDERDOME }, r.In(() => Dm.each<string>(camera.network).ToArray()));
        Assert.Equal("Arena", Dm.str(camera.c_tag));
        Assert.Equal(INDESTRUCTIBLE | LAVA_PROOF | FIRE_PROOF | ACID_PROOF | FREEZE_PROOF, r.In(() => Dm.num(camera.resistance_flags)));
        Assert.NotNull(r.In(() => camera.proximity_monitor));
        string idle_screen = r.In(() => tv.icon_screen);

        // someone in the area within seven tiles starts the broadcast
        r.In(() => Waiting.NoSleep(camera.HasProximity(bob)));
        Assert.Equal(r.In(() => tv.icon_state_on), r.In(() => tv.icon_screen));
        Assert.NotEqual(idle_screen, r.In(() => tv.icon_screen));
        Assert.True(r.In(() => camera.detectTime > world.time));
        Assert.Equal(1f, r.In(() => Dm.num(Dm.length(camera.localMotionTargets))));

        // while the target is near the broadcast goes on past the timeout
        r.Step(31 * Second);
        Assert.True(r.In(() => camera.detectTime > world.time));
        Assert.Equal(r.In(() => tv.icon_state_on), r.In(() => tv.icon_screen));

        // once the target is dead there is nothing to watch: the screens go dark after the timeout
        r.In(() => bob.stat = DEAD);
        r.Step(2 * Second);
        Assert.Equal(0f, r.In(() => Dm.num(Dm.length(camera.localMotionTargets))));
        r.Step(32 * Second);
        Assert.Equal(0f, r.In(() => camera.detectTime));
        Assert.Equal(r.In(() => tv.icon_state_off), r.In(() => tv.icon_screen));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_intern_corpse_is_a_dead_male_intern_in_the_unarmed_outfit()
    {
        var r = new AudioRoom(13, 9, seed: 9609);
        r.In(() => TgStrings.Mount(DmWorldState.Of(r.World).Files, TgClone.Root));
        turf where = r.In(() => locate(5, 4, 1) as turf);
        r.In(() => Dm.@new<obj_effect_mob_spawn_corpse_human_intern>(where));
        r.Step(Second);
        var intern = r.In(() => Dm.each<mob_living_carbon_human>(where.contents).FirstOrDefault());
        Assert.NotNull(intern);
        r.In(() =>
        {
            Assert.Equal(DEAD, Dm.num(intern.stat));
            Assert.Equal(MALE, intern.gender);
            Assert.Equal("Nameless Intern", intern.real_name);
            Assert.IsType<obj_item_clothing_under_rank_centcom_intern>(intern.w_uniform);
            Assert.IsType<obj_item_clothing_glasses_sunglasses>(intern.glasses);
            Assert.Null(intern.belt);
            Assert.Null(intern.l_store);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_ctf_spawner_replaces_its_predecessor_and_clears_the_global_when_it_goes()
    {
        var (r, _, _) = Room(9610);
        var first = r.In(() => Dm.@new<obj_effect_landmark_ctf>(locate(3, 7, 1)));
        r.Step(2);
        Assert.Same(first, r.In(() => GLOB.ctf_spawner));
        Assert.Equal(CTF_GHOST_CTF_GAME_ID, first.game_id);
        var second = r.In(() => Dm.@new<obj_effect_landmark_ctf>(locate(5, 7, 1)));
        r.Step(2);
        Assert.True(r.In(() => QDELETED(first)));
        Assert.Same(second, r.In(() => GLOB.ctf_spawner));
        // a spawner that already loaded its map does not load another
        r.In(() => second.map_bounds = Dm.list(1, 1, 1, 2, 2, 1));
        Assert.Null(r.In(() => Waiting.NoSleep(second.load_map(null))));
        r.In(() => qdel(second));
        r.Step(2);
        Assert.Null(r.In(() => GLOB.ctf_spawner));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_title_screen_turf_keeps_its_blank_icon_without_the_title_subsystem_and_examines_with_a_splash()
    {
        var (r, _, bob) = Room(9611);
        var splash = r.In(() => Waiting.NoSleep(((turf)locate(6, 7, 1)).ChangeTurf(typeof(turf_closed_indestructible_splashscreen))) as turf_closed_indestructible_splashscreen);
        r.Step(2);
        Assert.NotNull(splash);
        Assert.True(r.In(() => Dm.truthy(Dm.bitand(splash.flags_1, INITIALIZED_1))));
        Assert.Equal(-64f, r.In(() => splash.pixel_x));
        r.In(() => Waiting.NoSleep(splash.examine(bob)));
        string desc = r.In(() => Dm.str(splash.desc));
        string[] splashes = r.In(() => Dm.each<string>(strings(SPLASH_FILE, "splashes") as DmList).ToArray());
        Assert.NotEmpty(splashes);
        Assert.Contains(desc, splashes);

        var glass = r.In(() => Waiting.NoSleep(((turf)locate(8, 7, 1)).ChangeTurf(typeof(turf_closed_indestructible_fakeglass))) as turf_closed_indestructible_fakeglass);
        r.Step(2);
        Assert.NotNull(glass);
        Assert.Equal(2f, r.In(() => Dm.num(Dm.length(glass.underlays))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_supply_pod_loading_bays_register_by_their_id_and_a_second_one_is_refused()
    {
        var (r, _, _) = Room(9612);
        var bays = new (Type Type, string Id)[]
        {
            (typeof(area_centcom_central_command_areas_supplypod_loading_one), "1"), (typeof(area_centcom_central_command_areas_supplypod_loading_two), "2"),
            (typeof(area_centcom_central_command_areas_supplypod_loading_three), "3"), (typeof(area_centcom_central_command_areas_supplypod_loading_four), "4"),
            (typeof(area_centcom_central_command_areas_supplypod_loading_ert), "5"),
        };
        foreach ((Type type, string id) in bays)
        {
            var bay = r.In(() => Dm.@new(type) as area);
            Assert.Same(bay, r.In(() => GLOB.supplypod_loading_bays[id]));
        }
        Assert.Equal(5f, r.In(() => Dm.num(Dm.length(GLOB.supplypod_loading_bays))));
        int runtimes = r.Room.Runtimes.Count;
        r.In(() => Dm.@new<area_centcom_central_command_areas_supplypod_loading_one>());
        Assert.True(r.Room.Runtimes.Count > runtimes, "the duplicate bay was not refused");
        Assert.Contains("Duplicate loading bay area", string.Join("\n", r.Room.RuntimeText));
        r.Room.Runtimes.Clear();
    }

    /// <summary>Every type the CentCom map places is live, but the Cards Against Spess decks (their card texts are not shipped).</summary>
    [Fact]
    public void Every_type_the_centcom_map_places_is_live_but_the_cas_decks()
    {
        string root = MapFixtures.RepoRoot();
        Assert.NotNull(root);
        string file = Path.Combine(root, "maps", "map_files", "generic", "CentCom.as3dmap");
        Assert.True(File.Exists(file));
        var placed = new SortedSet<string>(StringComparer.Ordinal);
        var tile = new Regex(@"^\d+,\d+: (?<cell>.*)$");
        foreach (string line in File.ReadLines(file))
        {
            Match m = tile.Match(line);
            if (!m.Success)
                continue;
            foreach (string part in m.Groups["cell"].Value.Split(" | "))
            {
                string path = part.Split('{')[0].Trim();
                if (path.StartsWith('/'))
                    placed.Add(path);
            }
        }
        Assert.True(placed.Count > 500, "too few types placed: " + placed.Count);
        var missing = new List<string>();
        var inert = new List<string>();
        foreach (string path in placed)
        {
            Type type = DmTypes.FromPath(path);
            if (type == null)
            {
                missing.Add(path);
                continue;
            }
            if (Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false) && !path.Contains("/obj/item/toy/cards/deck/cas"))
                inert.Add(path);
        }
        Assert.True(missing.Count == 0, "types without a class: " + string.Join(", ", missing));
        Assert.True(inert.Count == 0, "inert: " + string.Join(", ", inert));
    }
}

using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using Anomaly.Core.Tests.Gaps;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Blob;

/// <summary>
/// The blob B3 (docs/ai/specs/blob.md section 4): the overmind's player half, in a booted toy room that counts as a station level. A
/// player in the overmind clicks through the host's click (tg's ClickOn: expand, Ctrl for a strong or reflective blob, Alt to remove,
/// middle to rally) and its HUD's buttons (tg's ten screen objects), says things to the other overminds (the blob telepathy), and its
/// eye keeps tg's Move rule. The "Blob" ruleset is live. Costs are tg's (code/__DEFINES/blob_defines.dm).
/// </summary>
public class BlobB3Tests
{
    private const int W = 25, H = 15;

    private static (AudioRoom R, Feed Feed) Room(ulong seed)
    {
        var r = new AudioRoom(W, H, seed: seed);
        Feed feed = Listen(r);
        // the toy room is the station (as BlobB1Tests sets it up): its level, its area allowing blobs, an idle emergency shuttle
        r.In(() =>
        {
            GLOB.station_levels_cache.len = 1;
            GLOB.station_levels_cache[1] = TRUE;
            SSmapping.z_list = Dm.list(Dm.@new<datum_space_level>(1, "station", Dm.list(Dm.kv(ZTRAIT_STATION, TRUE))));
            var room = (area)get_area(locate(2, 2, 1));
            room.area_flags = Dm.bitor(room.area_flags, BLOBS_ALLOWED);
            GLOB.the_station_areas = Dm.list(room.type);
            SSshuttle.emergency = Dm.@new<obj_docking_port_mobile_emergency>(locate(1, H - 1, 1));
        });
        r.Step(Second);
        return (r, feed);
    }

    /// <summary>An overmind on (x, y) of the given strain, joined by a player of that key (the host's join, as the ruleset's transfer_to ends).</summary>
    private static mob_eye_blob Player(AudioRoom r, int x, int y, string key, Type strain = null)
    {
        mob_eye_blob om = r.In(() => Dm.@new<mob_eye_blob>(locate(x, y, 1)));
        r.In(() => Waiting.NoSleep(om.set_strain(strain ?? typeof(datum_blobstrain_reagent_synchronous_mesh))));
        ClientConnection connection = null;
        r.Command(() =>
        {
            ClientSeam.KeyMob(om, key);
            connection = ClientSeam.Connect(key);
        });
        r.Step();
        Assert.True(connection?.Accepted == true, "the player did not join the overmind");
        Assert.Same(om.client, connection.Client);
        r.Step(2);
        return om;
    }

    private static void Place(AudioRoom r, mob_eye_blob om)
    {
        r.In(() => Waiting.NoSleep(om.place_blob_core(BLOB_FORCE_PLACEMENT, TRUE)));
        Assert.NotNull(r.In(() => om.blob_core));
    }

    private static T Blob<T>(AudioRoom r, int x, int y, mob_eye_blob om) where T : obj_structure_blob
        => r.In(() => Dm.@new<T>(locate(x, y, 1), om));

    private static obj_structure_blob At(AudioRoom r, int x, int y) => r.In(() => Dm.locate<obj_structure_blob>(locate(x, y, 1)));

    private static float Points(AudioRoom r, mob_eye_blob om) => r.In(() => om.blob_points);

    private static void SetPoints(AudioRoom r, mob_eye_blob om, float points) => r.In(() => om.blob_points = points);

    private static void ClickTile(AudioRoom r, mob_eye_blob om, int x, int y, string modifiers = "")
    {
        turf t = r.In(() => locate(x, y, 1));
        Click(r, om, t, modifiers);
        r.Step(CLICK_CD_MELEE); // past expand_blob's cooldown
    }

    private static atom Button(AudioRoom r, mob_eye_blob om, string key) => r.In(() => om.hud_used.screen_objects[key] as atom);

    private static void Press(AudioRoom r, mob_eye_blob om, string key)
    {
        atom button = Button(r, om, key);
        Assert.NotNull(button);
        Click(r, om, button);
    }

    // the pointer over a HUD button (the host's hover: tg's MouseEntered, which renames some buttons)
    private static void Hover(AudioRoom r, mob_eye_blob om, atom button)
    {
        r.Command(() => ClientSeam.Hover(om.client, button, onScreen: true));
        r.Step(2);
    }

    private static void MoveEye(AudioRoom r, mob_eye_blob om, int x, int y) => r.In(() => Waiting.NoSleep(om.forceMove(locate(x, y, 1))));

    [Fact]
    public void TheOvermindsClicksExpandMakeStrongAndReflectiveBlobsRemoveThemAndRallyAtTgsCosts()
    {
        var (r, feed) = Room(9301);
        // an unplaced overmind with one normal blob of its own: no core, so nothing grows but what it clicks
        mob_eye_blob om = Player(r, 6, 7, "Blob");
        Blob<obj_structure_blob_normal>(r, 5, 7, om);
        SetPoints(r, om, 60);

        // a left click on a free tile beside a blob: a normal blob there for BLOB_EXPAND_COST (4)
        ClickTile(r, om, 6, 7);
        Assert.IsType<obj_structure_blob_normal>(At(r, 6, 7));
        Assert.Equal(56f, Points(r, om));
        // a left click on a tile with no blob beside it does nothing and costs nothing
        ClickTile(r, om, 12, 7);
        Assert.Null(At(r, 12, 7));
        Assert.True(feed.Any("There is no blob adjacent to the target tile!"));
        Assert.Equal(56f, Points(r, om));
        // a left click on an own blob refunds the whole cost
        ClickTile(r, om, 6, 7);
        Assert.True(feed.Any("There is a blob there!"));
        Assert.Equal(56f, Points(r, om));

        // Ctrl on a normal blob: a strong blob for BLOB_UPGRADE_STRONG_COST (15)
        ClickTile(r, om, 6, 7, "ctrl=1");
        Assert.IsType<obj_structure_blob_shield>(At(r, 6, 7));
        Assert.Equal(41f, Points(r, om));
        Assert.True(feed.Any("balloon: upgraded to strong blob!"));
        // Ctrl on the strong blob: a reflective one for BLOB_UPGRADE_REFLECTOR_COST (15)
        ClickTile(r, om, 6, 7, "ctrl=1");
        Assert.IsType<obj_structure_blob_shield_reflective>(At(r, 6, 7));
        Assert.Equal(26f, Points(r, om));
        // Ctrl on the reflective blob: nothing more, nothing paid
        ClickTile(r, om, 6, 7, "ctrl=1");
        Assert.True(feed.Any("This shield blob is already as resilient as you can make it!"));
        Assert.Equal(26f, Points(r, om));

        // a damaged strong blob cannot be made reflective
        var shield = Blob<obj_structure_blob_shield>(r, 5, 8, om);
        r.In(() => shield.update_integrity(shield.max_integrity * 0.4f));
        ClickTile(r, om, 5, 8, "ctrl=1");
        Assert.True(feed.Any("This shield blob is too damaged to be modified properly!"));
        Assert.IsType<obj_structure_blob_shield>(At(r, 5, 8));
        Assert.Equal(26f, Points(r, om));

        // Alt on the reflective blob: removed, its point_return (8) back
        ClickTile(r, om, 6, 7, "alt=1");
        Assert.Null(At(r, 6, 7));
        Assert.Equal(34f, Points(r, om));
        Assert.True(feed.Any("Gained 8 resources from removing"));
        // Alt on a normal blob: removed, it refunds nothing
        ClickTile(r, om, 5, 7, "alt=1");
        Assert.Null(At(r, 5, 7));
        Assert.Equal(34f, Points(r, om));

        // a middle click rallies the spores (none yet: the blob's minions come with B5)
        r.In(() => feed.Chat.Clear());
        turf rally = r.In(() => locate(8, 8, 1));
        r.Command(() => ClientSeam.Click(om.client, rally, "icon-x=16;icon-y=16;middle=1;button=middle"));
        r.Step(2);
        Assert.True(feed.Any("You rally your spores."));

        // with too little power a click buys nothing
        Blob<obj_structure_blob_normal>(r, 9, 9, om);
        SetPoints(r, om, 3);
        ClickTile(r, om, 10, 9);
        Assert.Null(At(r, 10, 9));
        Assert.True(feed.Any("You cannot afford this, you need at least 4 resources!"));
        Assert.Equal(3f, Points(r, om));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheHudHasTgsTenScreenObjectsWithTheirNamesAndThePowerAndCoreHealthReadouts()
    {
        var (r, _) = Room(9302);
        mob_eye_blob om = Player(r, 12, 7, "Blob");
        Assert.IsType<datum_hud_blob_overmind>(r.In(() => om.hud_used));
        var expected = new (string Key, Type Type, string Name, string State)[]
        {
            (HUD_MOB_HEALTH, typeof(atom_movable_screen_healths_blob), "blob health", "block"),
            (HUD_BLOB_POWER_DISPLAY, typeof(atom_movable_screen_blob_blob_power), "blob power", "block"),
            (HUD_BLOB_JUMP_TO_NODE, typeof(atom_movable_screen_blob_jump_to_node), "Jump to Node", "ui_tonode"),
            (HUD_BLOB_JUMP_TO_CORE, typeof(atom_movable_screen_blob_jump_to_core), "Jump to Core", "ui_tocore"),
            (HUD_BLOB_BLOBBERNAUT, typeof(atom_movable_screen_blob_blobbernaut), "Produce Blobbernaut (40)", "ui_blobbernaut"),
            (HUD_BLOB_RESOURCES, typeof(atom_movable_screen_blob_resource_blob), "Produce Resource Blob (40)", "ui_resource"),
            (HUD_BLOB_NODE, typeof(atom_movable_screen_blob_node_blob), "Produce Node Blob (50)", "ui_node"),
            (HUD_BLOB_FACTORY, typeof(atom_movable_screen_blob_factory_blob), "Produce Factory Blob (60)", "ui_factory"),
            (HUD_BLOB_READAPT, typeof(atom_movable_screen_blob_readapt_strain), "Readapt Strain", "ui_chemswap"),
            (HUD_BLOB_RELOCATE, typeof(atom_movable_screen_blob_relocate_core), "Relocate Core (80)", "ui_swap"),
        };
        foreach (var (key, type, name, state) in expected)
        {
            var screen = Button(r, om, key) as atom_movable_screen;
            Assert.NotNull(screen);
            Assert.IsType(type, screen);
            r.In(() =>
            {
                Assert.Equal(name, Dm.str(screen.name));
                Assert.Equal(state, Dm.str(screen.icon_state));
                Assert.True(Dm.@in(screen, om.client.screen), key + " is on the screen");
            });
        }
        // the node and factory buttons stand where tg's hands are
        Assert.Equal(r.In(() => datum_hud.ui_hand_position(RIGHT_HANDS)), r.In(() => Dm.str((Button(r, om, HUD_BLOB_NODE) as atom_movable_screen).screen_loc)));
        Assert.Equal(r.In(() => datum_hud.ui_hand_position(LEFT_HANDS)), r.In(() => Dm.str((Button(r, om, HUD_BLOB_FACTORY) as atom_movable_screen).screen_loc)));

        // the power readout follows the points; the core's health shows once it is placed
        r.In(() => om.add_points(-20));
        Assert.Contains(">40</font>", r.In(() => Dm.str((Button(r, om, HUD_BLOB_POWER_DISPLAY) as atom_movable_screen).maptext)));
        Place(r, om);
        Assert.Contains(">100%</font>", r.In(() => Dm.str((Button(r, om, HUD_MOB_HEALTH) as atom_movable_screen).maptext)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ThePlaceCoreButtonWaitsAMinuteThenPlacesTheCoreUnderTheEyeAndJumpsBackToIt()
    {
        var (r, feed) = Room(9303);
        mob_eye_blob om = Player(r, 12, 7, "Blob");
        // the button is named for the placement until the core is placed (its MouseEntered)
        var jump = (atom_movable_screen)Button(r, om, HUD_BLOB_JUMP_TO_CORE);
        Hover(r, om, jump);
        Assert.Equal("Place Blob Core", r.In(() => Dm.str(jump.name)));

        Press(r, om, HUD_BLOB_JUMP_TO_CORE);
        Assert.True(feed.Any("It is too early to place your blob core!"));
        Assert.Null(r.In(() => om.blob_core));

        // after OVERMIND_STARTING_MIN_PLACE_TIME (1 minute) the button places the core on the eye's tile
        r.Step(60 * Second);
        Press(r, om, HUD_BLOB_JUMP_TO_CORE);
        obj_structure_blob_special_core core = r.In(() => om.blob_core);
        Assert.NotNull(core);
        Assert.True(r.In(() => Dm.truthy(om.placed)));
        Assert.Equal((12f, 7f), r.In(() => (core.x, core.y)));
        Hover(r, om, jump);
        Assert.Equal("Jump to Core", r.In(() => Dm.str(jump.name)));

        // once placed the button jumps the eye to the core
        r.In(() => Dm.@new<obj_structure_blob_normal>(locate(13, 7, 1), om));
        MoveEye(r, om, 13, 7);
        Press(r, om, HUD_BLOB_JUMP_TO_CORE);
        Assert.Equal((12f, 7f), r.In(() => (om.x, om.y)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheHudBuildsNodeResourceAndFactoryBlobsOnTheEyesTileByTgsRulesAndRelocatesTheCore()
    {
        var (r, feed) = Room(9304);
        mob_eye_blob om = Player(r, 4, 7, "Blob");
        Place(r, om);
        // a line of normal blobs from the core east
        for (int x = 5; x <= 20; x++)
            Blob<obj_structure_blob_normal>(r, x, 7, om);

        // on the core itself: not a normal blob
        SetPoints(r, om, 100);
        Press(r, om, HUD_BLOB_NODE);
        Assert.True(feed.Any("Unable to use this blob, find a normal one."));
        Assert.Equal(100f, Points(r, om));
        // off the blob: none here
        MoveEye(r, om, 4, 9);
        Press(r, om, HUD_BLOB_NODE);
        Assert.True(feed.Any("There is no blob here!"));

        // a node on a normal blob for BLOB_STRUCTURE_NODE_COST (50)
        MoveEye(r, om, 12, 7);
        Press(r, om, HUD_BLOB_NODE);
        Assert.IsType<obj_structure_blob_special_node>(At(r, 12, 7));
        Assert.Equal(50f, Points(r, om));
        // another node within BLOB_NODE_MIN_DISTANCE (5) of it is refused
        MoveEye(r, om, 16, 7);
        SetPoints(r, om, 100);
        Press(r, om, HUD_BLOB_NODE);
        Assert.True(feed.Any("There is a similar blob nearby, move more than 5 tiles away from it!"));
        Assert.IsType<obj_structure_blob_normal>(At(r, 16, 7));
        Assert.Equal(100f, Points(r, om));

        // a resource blob needs a node or the core within their pulse range: too far at the line's end
        MoveEye(r, om, 20, 7);
        Press(r, om, HUD_BLOB_RESOURCES);
        Assert.True(feed.Any("You need to place this blob closer to a node or core!"));
        Assert.Equal(100f, Points(r, om));
        // beside the node it is built for BLOB_STRUCTURE_RESOURCE_COST (40)
        MoveEye(r, om, 14, 7);
        Press(r, om, HUD_BLOB_RESOURCES);
        Assert.IsType<obj_structure_blob_special_resource>(At(r, 14, 7));
        Assert.Equal(60f, Points(r, om));
        // a factory beside the core for BLOB_STRUCTURE_FACTORY_COST (60)
        MoveEye(r, om, 6, 7);
        Press(r, om, HUD_BLOB_FACTORY);
        Assert.IsType<obj_structure_blob_special_factory>(At(r, 6, 7));
        Assert.Equal(0f, Points(r, om));
        // with no power left nothing is built
        MoveEye(r, om, 9, 7);
        Press(r, om, HUD_BLOB_RESOURCES);
        Assert.True(feed.Any("You cannot afford this, you need at least 40 resources!"));
        Assert.IsType<obj_structure_blob_normal>(At(r, 9, 7));

        // relocate: off a node it is refused; on the node it swaps the node and the core for BLOB_POWER_RELOCATE_COST (80)
        SetPoints(r, om, 100);
        Press(r, om, HUD_BLOB_RELOCATE);
        Assert.True(feed.Any("You must be on a blob node!"));
        MoveEye(r, om, 12, 7);
        Press(r, om, HUD_BLOB_RELOCATE);
        Assert.IsType<obj_structure_blob_special_core>(At(r, 12, 7));
        Assert.IsType<obj_structure_blob_special_node>(At(r, 4, 7));
        Assert.Equal(20f, Points(r, om));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheReadaptButtonOpensTgsRadialAndTheFreeRerollChangesTheStrain()
    {
        var (r, feed) = Room(9305);
        mob_eye_blob om = Player(r, 12, 7, "Blob", typeof(datum_blobstrain_reagent_reactive_spines));
        Place(r, om);
        var readapt = (atom_movable_screen)Button(r, om, HUD_BLOB_READAPT);
        Hover(r, om, readapt);
        Assert.Equal("Readapt Strain (FREE)", r.In(() => Dm.str(readapt.name)));

        // the click reaches show_radial_menu, which waits for the player's pick (the waiting model: the click is async)
        Press(r, om, HUD_BLOB_READAPT);
        (long id, int index, string picked) = r.In(() =>
        {
            datum_radial_menu menu = Dm.each_cast<datum_radial_menu>(om.client.dm_radial_menus).Single();
            int i = menu.dm_elements.FindIndex(e => e.Name == "Synchronous Mesh");
            Assert.True(i >= 0, "no Synchronous Mesh in " + string.Join(", ", menu.dm_elements.Select(e => e.Name)));
            return (menu.dm_id, i + 1, menu.dm_elements[i].Name);
        });
        Assert.Equal(typeof(datum_blobstrain_reagent_reactive_spines), r.In(() => om.blobstrain.type));
        SetPoints(r, om, 60);
        r.Command(() => ClientSeam.RadialPick(om.client, id, index));
        r.Step(4);
        Assert.Equal(typeof(datum_blobstrain_reagent_synchronous_mesh), r.In(() => om.blobstrain.type));
        Assert.Equal(0f, r.In(() => om.free_strain_rerolls));
        Assert.True(feed.Any("Your strain is now: "));
        Assert.InRange(Points(r, om), 60f, 100f); // the free reroll costs nothing (the core's income may tick meanwhile)

        // without a free reroll it costs BLOB_POWER_REROLL_COST (40), and is refused below it
        Hover(r, om, readapt);
        Assert.Equal("Readapt Strain (40)", r.In(() => Dm.str(readapt.name)));
        SetPoints(r, om, 39);
        Press(r, om, HUD_BLOB_READAPT);
        Assert.True(feed.Any("You need at least 40 resources to reroll your strain again!"));
        Assert.Empty(r.In(() => Dm.each(om.client.dm_radial_menus).ToList()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheEyeMovesAnywhereOnTheStationBeforePlacementAndStaysWithinATileOfTheBlobAfter()
    {
        var (r, _) = Room(9306);
        mob_eye_blob om = r.In(() => Dm.@new<mob_eye_blob>(locate(4, 7, 1)));
        bool Moves(int x, int y) => r.In(() =>
        {
            turf to = locate(x, y, 1);
            Waiting.NoSleep(om.Move(to, get_dir(om, to)));
            return ReferenceEquals(om.loc, to);
        });
        // unplaced: anywhere on the station's ground
        Assert.True(Moves(14, 9));
        Assert.True(Moves(20, 3));
        // ... but not onto a shuttle or a groundless turf (tg overmind.dm:390-392): the eye stays where it was
        r.In(() =>
        {
            var shuttle = Dm.@new<area_shuttle_supply>();
            turf deck = locate(21, 3, 1);
            deck.change_area((area)deck.loc, shuttle);
            Waiting.NoSleep(locate(20, 4, 1).ChangeTurf(typeof(turf_open_space)));
        });
        Assert.True(r.In(() => isgroundlessturf(locate(20, 4, 1))));
        Assert.False(Moves(21, 3));
        Assert.False(Moves(20, 4));
        Assert.Equal((20f, 3f), r.In(() => (om.x, om.y)));
        r.In(() => Waiting.NoSleep(om.forceMove(locate(10, 7, 1))));
        Place(r, om);
        // placed: a tile from a blob at most (OVERMIND_MAX_CAMERA_STRAY, 3x3)
        Assert.True(Moves(11, 7));
        Assert.False(Moves(12, 7));
        Assert.Equal(11f, r.In(() => om.x));
        r.In(() => Dm.@new<obj_structure_blob_normal>(locate(11, 7, 1), om));
        Assert.True(Moves(12, 7));
        Assert.True(Moves(12, 8));
        Assert.False(Moves(13, 9));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheBlobTelepathyReachesTheOtherOvermindsAndTheObserversButNotTheCrew()
    {
        var (r, feed) = Room(9307);
        mob_eye_blob speaker = Player(r, 4, 7, "Speaker", typeof(datum_blobstrain_reagent_networked_fibers));
        mob_eye_blob other = r.In(() => Dm.@new<mob_eye_blob>(locate(20, 7, 1)));
        mob_living_carbon_human crew = r.Join(6, 7, "Crew");
        mob_dead_observer ghost = r.In(() =>
        {
            var g = Dm.@new<mob_dead_observer>(locate(8, 8, 1));
            Dm.combine(ref GLOB.current_observers_list, g);
            return g;
        });
        r.In(() => feed.Chat.Clear());
        r.Command(() => Waiting.Detach(speaker.say("the station is ours")));
        r.Step(2);
        string To(object who) => feed.Chat.Where(c => ReferenceEquals(c.Target, who)).Select(c => c.Html).FirstOrDefault(h => h != null && h.Contains("the station is ours", StringComparison.Ordinal));
        string heard = To(other);
        Assert.NotNull(heard);
        Assert.Contains("[Blob Telepathy] " + r.In(() => Dm.str(speaker.name)), heard);
        Assert.Contains(">Networked Fibers</font>", heard);
        Assert.Contains("class=\"blob\"", heard.Replace('\'', '"'));
        Assert.NotNull(To(speaker)); // the speaker reads its own line
        string seen = To(ghost);
        Assert.NotNull(seen);
        Assert.Contains("follow=", seen); // an observer's line has tg's follow link
        Assert.Null(To(crew));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheBlobRulesetIsLiveAndMakesAGhostAnOvermindAtABlobstartWithItsWindowAndStinger()
    {
        var (r, feed) = Room(9308);
        Assert.False(typeof(datum_dynamic_ruleset_midround_from_ghosts_blob).IsDefined(typeof(DmInertAttribute), inherit: false));
        Assert.False(typeof(datum_hud_blob_overmind).IsDefined(typeof(DmInertAttribute), inherit: false));
        turf start = r.In(() => locate(15, 9, 1));
        r.In(() => Dm.@new<obj_effect_landmark_blobstart>(start));
        Assert.True(r.In(() => Dm.@in(start, GLOB.blobstart)));

        // a player who is a ghost; the ruleset gives his mind to its body, the overmind it made on a blobstart
        mob_living_carbon_human body = r.Join(3, 3, "Volunteer");
        r.Command(() => body.ghostize(FALSE));
        r.Step(2);
        mob ghost = r.In(() => body.client == null ? Dm.each<mob_dead_observer>(Dm.world).FirstOrDefault(g => g.client != null) : null);
        Assert.NotNull(ghost);
        datum_dynamic_ruleset_midround_from_ghosts_blob ruleset = r.In(() => Dm.@new<datum_dynamic_ruleset_midround_from_ghosts_blob>());
        r.Command(() => Waiting.Detach(ruleset.prepare_for_role(ruleset.get_candidate_mind(ghost) as datum_mind)));
        r.Step(4);
        mob_eye_blob om = r.In(() => Dm.each<mob_eye_blob>(GLOB.overminds).Single());
        Assert.Equal(start, r.In(() => om.loc));
        Assert.NotNull(r.In(() => om.client));
        Assert.Equal(60f, Points(r, om));
        Assert.NotNull(r.In(() => om.mind.has_antag_datum(typeof(datum_antagonist_blob))));
        Assert.IsType<datum_hud_blob_overmind>(r.In(() => om.hud_used));
        // tg's stinger and the info window
        Assert.NotEmpty(r.Sounds.Of(om, "sound/music/antag/blobalert.ogg"));
        Assert.Contains(r.In(() => Take(om)), o => o.Json != null && o.Json.Contains("AntagInfoBlob", StringComparison.Ordinal));

        // the preference picture: the Antagonists page's sheet has tg's blob core in reactive spines' colour (get_preview_icon)
        DmList pictures = r.In(() => Waiting.NoSleep(om.client.prefs.antagonist_preview_icons()));
        string blobPicture = r.In(() => Dm.each(pictures).Where(k => Dm.str(k).Contains("blob", StringComparison.OrdinalIgnoreCase))
            .Select(k => Dm.str((pictures[k] as DmList)?[1])).FirstOrDefault());
        Assert.NotNull(blobPicture);
        Assert.Contains("nonhuman-player/blob.dmi", blobPicture, StringComparison.Ordinal);
        // tg blob_antag.dm:44-52: blob_core multiplied by reactive spines' #9ACD32, blob_core_overlay laid over it, scaled
        Assert.Contains("blob.dmi|blob_core|", blobPicture, StringComparison.Ordinal);
        Assert.Contains($"|{(int)ICON_MULTIPLY},1,1,c,#9ACD32|", blobPicture, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"|{(int)ICON_OVERLAY},1,1,i,", blobPicture, StringComparison.Ordinal);
        Assert.Contains("blob.dmi,blob_core_overlay", blobPicture, StringComparison.Ordinal);

        // the false alarm: tg's announcement with the status displays
        r.In(() => Waiting.NoSleep(ruleset.false_alarm()));
        Assert.True(feed.Any("Confirmed outbreak of level 5 biohazard aboard"));
        r.AssertNoRuntimes();
    }
}

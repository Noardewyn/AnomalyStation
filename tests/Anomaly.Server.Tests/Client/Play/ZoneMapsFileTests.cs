using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// Package 6b (ui-overhaul.md section 21): godot/assets/zone_maps.json, the authored zone maps of the xenomorph frames. The file round-trips, a
/// malformed one is refused with the entry and the row named, the frames are found by icon, state and direction, the maps of the 64 and 48 pixel
/// pictures are as wide as their pictures, and a frame's eyes, mouth and groin are derived where none is painted.
/// </summary>
public class ZoneMapsFileTests
{
    private const string Alien = "icons/mob/nonhuman-player/alien.dmi";
    private const string Queen = "icons/mob/nonhuman-player/alienqueen.dmi";

    private static byte[] Blank(int width, int height) => new byte[width * height];

    // A 4 by 3 frame: head on the top row, an arm on the middle row's left, the rest clear (top-down rows)
    private static AuthoredZoneMap Small(bool isChecked = false)
    {
        byte[] cells = Blank(4, 3);
        cells[1] = 1; // row 0, column 1: head
        cells[4] = 3; // row 1, column 0: left arm
        cells[11] = 2; // row 2, column 3: chest
        return new AuthoredZoneMap(Alien, "alienh", 2, 4, 3, 1, isChecked, cells);
    }

    private static string FileWith(string mapJson) => "{\n  \"format\": 1,\n  \"maps\": [" + mapJson + "]\n}\n";

    private static string Entry(string icon, string state, string dir, string size, string rows, string extra = "")
        => $"{{\"icon\": \"{icon}\", \"state\": \"{state}\", \"dir\": {dir}, \"size\": {size}, \"trim\": 0, \"dirs\": 4{extra}, \"rows\": [{rows}]}}";

    [Fact]
    public void A_set_of_maps_round_trips_through_its_file_text()
    {
        var maps = new AuthoredZoneMaps();
        maps.Set(Small(isChecked: true));
        maps.Set(new AuthoredZoneMap(Queen, "alienq", 8, 2, 2, 0, false, new byte[] { 4, 0, 0, 9 }));
        string text = maps.ToJson();
        AuthoredZoneMaps back = AuthoredZoneMaps.Parse(text);
        Assert.Equal(2, back.Maps.Count);
        AuthoredZoneMap frame = back.Find(Alien, "alienh", 2);
        Assert.NotNull(frame);
        Assert.True(frame.Checked);
        Assert.Equal(1, frame.Trim);
        Assert.Equal(4, frame.Width);
        Assert.Equal(3, frame.Height);
        Assert.Equal((byte)1, frame.TopDown(1, 0));
        Assert.Equal((byte)3, frame.TopDown(0, 1));
        Assert.Equal((byte)2, frame.TopDown(3, 2));
        Assert.Equal((byte)9, back.Find(Queen, "alienq", 8).TopDown(1, 1));
        // the file is one row to a line: a change to one pixel is a one-line diff
        Assert.Contains("        \"0100\",", text);
        Assert.Equal(text, AuthoredZoneMaps.Parse(text).ToJson());
    }

    [Fact]
    public void An_empty_or_blank_text_is_no_maps()
    {
        Assert.Empty(AuthoredZoneMaps.Parse(null).Maps);
        Assert.Empty(AuthoredZoneMaps.Parse("   ").Maps);
        Assert.Empty(AuthoredZoneMaps.Parse("{\"format\": 1, \"maps\": []}").Maps);
        Assert.Equal("{\n  \"format\": 1,\n  \"maps\": []\n}\n", new AuthoredZoneMaps().ToJson());
    }

    // The embedded copy (what the server ships with) is the file on disk: same maps, same order, same pixels.
    [Fact]
    public void The_embedded_zone_maps_are_the_shipped_file_in_its_order()
    {
        AuthoredZoneMaps shipped = AuthoredZoneMaps.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "godot", "assets", "zone_maps.json")));
        AuthoredZoneMaps embedded = AuthoredZoneMaps.LoadEmbedded();
        Assert.Equal(shipped.Maps.Count, embedded.Maps.Count);
        for (int i = 0; i < shipped.Maps.Count; i++)
        {
            AuthoredZoneMap a = shipped.Maps[i], b = embedded.Maps[i];
            Assert.Equal((a.Icon, a.State, a.Dir, a.Width, a.Height, a.Trim, a.Dirs), (b.Icon, b.State, b.Dir, b.Width, b.Height, b.Trim, b.Dirs));
            Assert.Equal(a.TopDownCells(), b.TopDownCells());
        }
    }

    // The repository root: the folder above the test binary that holds godot/assets/tg (as MechConstructionTests finds it).
    private static string RepoRoot()
    {
        string dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "godot", "assets", "tg")))
            dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        return dir;
    }

    [Theory]
    [InlineData("{\"icon\": \"a.dmi\", \"state\": \"s\", \"dir\": 2, \"size\": [2, 2], \"trim\": 0, \"dirs\": 4, \"rows\": [\"00\"]}", "has 1 rows for a height of 2")]
    [InlineData("{\"icon\": \"a.dmi\", \"state\": \"s\", \"dir\": 2, \"size\": [2, 2], \"trim\": 0, \"dirs\": 4, \"rows\": [\"000\", \"00\"]}", "row 0 has 3 digits for a width of 2")]
    [InlineData("{\"icon\": \"a.dmi\", \"state\": \"s\", \"dir\": 2, \"size\": [2, 1], \"trim\": 0, \"dirs\": 4, \"rows\": [\"0x\"]}", "row 0 column 1 has 'x', not a zone digit 0 to 9")]
    [InlineData("{\"icon\": \"a.dmi\", \"state\": \"s\", \"dir\": 3, \"size\": [1, 1], \"trim\": 0, \"dirs\": 4, \"rows\": [\"0\"]}", "\"dir\" is 1, 2, 4 or 8, not 3")]
    [InlineData("{\"icon\": \"a.dmi\", \"state\": \"s\", \"dir\": 2, \"size\": [1, 1], \"trim\": 2, \"dirs\": 4, \"rows\": [\"0\"]}", "\"trim\" is 0 to 1, not 2")]
    [InlineData("{\"icon\": \"\", \"state\": \"s\", \"dir\": 2, \"size\": [1, 1], \"trim\": 0, \"dirs\": 4, \"rows\": [\"0\"]}", "\"icon\" is empty")]
    [InlineData("{\"icon\": \"a.dmi\", \"state\": \"s\", \"dir\": 2, \"size\": [0, 1], \"trim\": 0, \"dirs\": 4, \"rows\": [\"\"]}", "\"size\" is 1 to 256 pixels a side")]
    [InlineData("{\"icon\": \"a.dmi\", \"state\": \"s\", \"dir\": 2, \"size\": [1, 1], \"trim\": 0, \"rows\": [\"0\"]}", "\"dirs\" is a whole number")]
    [InlineData("{\"icon\": \"a.dmi\", \"state\": \"s\", \"dir\": 2, \"size\": [1, 1], \"trim\": 0, \"dirs\": 2, \"rows\": [\"0\"]}", "\"dirs\" is 1 or 4, not 2")]
    [InlineData("{\"icon\": \"a.dmi\", \"state\": \"s\", \"dir\": 2, \"size\": [1, 1], \"trim\": 0, \"dirs\": 8, \"rows\": [\"0\"]}", "\"dirs\" is 1 or 4, not 8")]
    [InlineData("{\"icon\": \"a\\uD800.dmi\", \"state\": \"s\", \"dir\": 2, \"size\": [1, 1], \"trim\": 0, \"dirs\": 4, \"rows\": [\"0\"]}", "\"icon\" is not valid text")]
    [InlineData("{\"icon\": \"a.dmi\", \"state\": \"s\", \"dir\": 2, \"size\": [1, 1], \"trim\": 0, \"dirs\": 4, \"rows\": [\"\\uD800\"]}", "row 0 is not valid text")]
    public void A_malformed_entry_is_refused_naming_the_entry_and_the_row(string entry, string reason)
    {
        FormatException error = Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse(FileWith(entry)));
        Assert.Contains("maps[0]", error.Message);
        Assert.Contains(reason, error.Message);
    }

    [Fact]
    public void A_number_that_is_not_a_whole_32_bit_value_is_a_file_error_not_a_crash()
    {
        // the reads of "format" and "size" give the file error naming the value, never an InvalidOperationException from the JSON reader
        Assert.Contains("\"format\" must be 1", Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse("{\"format\": 1.5, \"maps\": []}")).Message);
        Assert.Contains("pixels a side", Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse(FileWith(Entry(Alien, "alienh", "2", "[1e30, 1]", "\"0\"")))).Message);
    }

    [Fact]
    public void A_lone_surrogate_in_a_property_name_or_in_the_text_is_a_file_error_not_a_crash()
    {
        // every load path takes only a FormatException from the file, so a name the reader cannot compare may load or be refused, never throw more
        Exception name = Record.Exception(() => AuthoredZoneMaps.Parse("{\"\\uD800\": 1, \"format\": 1, \"maps\": []}"));
        Assert.True(name == null || name is FormatException, $"a lone surrogate name escaped as {name?.GetType().Name}");
        Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse("{\"format\": 1, \"maps\": [], \"x\": \"\uD800\"}")); // a raw lone surrogate
    }

    [Fact]
    public void A_leading_byte_order_mark_is_not_part_of_the_file()
    {
        // LoadEmbedded's reader drops the mark; the painter's read keeps it, so Parse drops it too
        string once = Entry(Alien, "alienh", "2", "[1, 1]", "\"0\"");
        Assert.Single(AuthoredZoneMaps.Parse("﻿" + FileWith(once)).Maps);
        Assert.Empty(AuthoredZoneMaps.Parse("﻿").Maps);
        Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse("﻿﻿" + FileWith(once)));
    }

    [Fact]
    public void A_direction_count_of_8_is_refused_by_the_constructor_too()
    {
        Assert.Throws<ArgumentException>(() => new AuthoredZoneMap(Alien, "alienh", 2, 2, 2, 0, false, new byte[4], 8));
        Assert.False(AuthoredZoneMaps.IsDirCount(8));
    }

    // The stored maps whose direction count is not their state's count in the tg sheet (a state the sheet lacks counts 0)
    private static List<string> DirsDisagreeing(AuthoredZoneMaps maps, IconLibrary library)
    {
        var disagreeing = new List<string>();
        foreach (AuthoredZoneMap map in maps.Maps)
        {
            int sheet = library.TryGetIconNow(map.Icon, out IIcon icon, out _) && icon.TryGetShown(map.State, out IIconState shown) ? shown.Dirs : 0;
            if (sheet != map.Dirs)
                disagreeing.Add($"{map.Icon}:{map.State} stored {map.Dirs}, sheet {sheet}");
        }
        return disagreeing;
    }

    [Fact]
    public void Every_stored_direction_count_is_the_tg_sheets_count_of_its_state()
    {
        string root = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        if (root == null)
            return; // no tg icons here
        // the file the server embeds: it has no entries until the first paint, and a tg sheet change then shows here
        Assert.Empty(DirsDisagreeing(AuthoredZoneMaps.LoadEmbedded(), new IconLibrary(new DirectoryIconFiles(root))));
    }

    [Fact]
    public void The_direction_check_catches_a_map_whose_count_is_not_its_sheets()
    {
        string root = Anomaly.Server.Tests.M3Maps.I1d.MetaPictureTests.IconRoot();
        if (root == null)
            return; // no tg icons here
        var library = new IconLibrary(new DirectoryIconFiles(root));
        var right = new AuthoredZoneMaps();
        right.Set(new AuthoredZoneMap(Alien, "alienh", 2, 32, 32, 0, false, Blank(32, 32), 4));
        Assert.Empty(DirsDisagreeing(right, library));
        var wrong = new AuthoredZoneMaps();
        wrong.Set(new AuthoredZoneMap(Alien, "alienh", 2, 32, 32, 0, false, Blank(32, 32), 1));
        Assert.Equal(new[] { Alien + ":alienh stored 1, sheet 4" }, DirsDisagreeing(wrong, library));
    }

    [Fact]
    public void A_frame_listed_twice_or_a_wrong_format_is_refused()
    {
        string once = Entry(Alien, "alienh", "2", "[1, 1]", "\"0\"");
        FormatException twice = Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse(FileWith(once + ", " + once)));
        Assert.Contains("is listed twice", twice.Message);
        Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse("{\"format\": 2, \"maps\": []}"));
        Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse("[]"));
        Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse("{\"format\": 1, \"maps\": [{\"icon\": 3}]}"));
        Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse("{\"format\": 1, \"maps\": ["));
    }

    [Fact]
    public void A_queen_picture_is_64_pixels_and_its_map_is_64_wide()
    {
        var cells = new byte[64 * 64];
        cells[63] = 6; // top row, last column: a right leg
        var frame = new AuthoredZoneMap(Queen, "alienp", 2, 64, 64, 0, false, cells);
        BodyZoneMap map = BodyZoneMap.FromAuthored(frame);
        Assert.Equal((64, 64), (map.Width, map.Height));
        Assert.Equal(AimZone.RightLeg, map.At(64, 64));
        Assert.Equal(AimZone.None, map.At(65, 1));
        Assert.Equal(AimZone.None, map.At(1, 65));
    }

    [Fact]
    public void A_48_by_32_leap_frame_is_as_wide_as_its_picture()
    {
        var cells = new byte[48 * 32];
        cells[47] = 1; // top row, last column: head
        var frame = new AuthoredZoneMap("icons/mob/nonhuman-player/alienleap.dmi", "alienh_leap", 4, 48, 32, 0, false, cells);
        BodyZoneMap map = BodyZoneMap.FromAuthored(frame);
        Assert.Equal((48, 32), (map.Width, map.Height));
        Assert.Equal(AimZone.Head, map.At(48, 32)); // a one-pixel head is too short for a face: it stays head
        Assert.Equal(AimZone.None, map.At(33, 32)); // inside the square and clear
        Assert.Equal(AimZone.None, map.At(49, 32)); // one column past the square
    }

    [Fact]
    public void A_frame_with_no_eyes_mouth_or_groin_gets_them_from_its_head_and_chest()
    {
        // a south frame: a head of 8 rows on the top rows and a chest under it (top-down rows); nothing painted for the face
        var cells = new byte[32 * 32];
        for (int row = 0; row < 32; row++)
            for (int col = 0; col < 32; col++)
            {
                if (row < 8 && col >= 13 && col < 18)
                    cells[row * 32 + col] = 1;
                else if (row >= 8 && row < 21 && col >= 11 && col < 20)
                    cells[row * 32 + col] = 2;
            }
        var frame = new AuthoredZoneMap(Alien, "alienh", 2, 32, 32, 0, false, cells);
        BodyZoneMap map = BodyZoneMap.FromAuthored(frame);
        int eyes = 0, mouth = 0, groin = 0;
        for (int y = 1; y <= 32; y++)
            for (int x = 1; x <= 32; x++)
                switch (map.At(x, y))
                {
                    case AimZone.Eyes: eyes++; break;
                    case AimZone.Mouth: mouth++; break;
                    case AimZone.Groin: groin++; break;
                }
        Assert.True(eyes > 0 && mouth > 0 && groin > 0, $"eyes {eyes}, mouth {mouth}, groin {groin}");
        // and a frame that paints an eye keeps exactly what it paints (no derived zones)
        cells[(32 - 1 - 25) * 32 + 15] = 7;
        var painted = BodyZoneMap.FromAuthored(new AuthoredZoneMap(Alien, "alienh", 2, 32, 32, 0, false, cells));
        Assert.Equal(AimZone.Eyes, painted.At(16, 26));
        int derivedMouth = 0;
        for (int y = 1; y <= 32; y++)
            for (int x = 1; x <= 32; x++)
                if (painted.At(x, y) == AimZone.Mouth)
                    derivedMouth++;
        Assert.Equal(0, derivedMouth);
    }

    [Fact]
    public void A_queen_face_hangs_from_the_lower_edge_of_its_head_so_the_crest_above_it_is_not_eyes()
    {
        // a 64-row south frame as painted: the head (crest included) on top-down rows 0 to 31, the chest under it from row 32; nothing painted for the face
        var cells = new byte[64 * 64];
        for (int row = 0; row < 64; row++)
            for (int col = 0; col < 64; col++)
                if (row < 32 && col >= 16 && col < 48)
                    cells[row * 64 + col] = 1;
                else if (row >= 32 && col >= 8 && col < 56)
                    cells[row * 64 + col] = 2;
        BodyZoneMap map = BodyZoneMap.FromAuthored(new AuthoredZoneMap(Queen, "alienq", 2, 64, 64, 0, false, cells));
        // tg's coordinates: row r from the top is y = 64 - r, and the head's lowest row is y 33 (row 31); the face is the lower four head rows
        Assert.Equal(AimZone.Mouth, map.At(32, 33)); // row 31: the mouth on the chin's row
        Assert.Equal(AimZone.Mouth, map.At(32, 34)); // row 30
        Assert.Equal(AimZone.Eyes, map.At(32, 35)); // row 29: the eyes start two rows above the chin
        Assert.Equal(AimZone.Eyes, map.At(32, 36)); // row 28, the eye line: the middle column is the face's, the eyes sit on its two sides
        Assert.Equal(AimZone.Eyes, map.At(30, 36));
        Assert.Equal(AimZone.Eyes, map.At(34, 36));
        Assert.Equal(AimZone.Eyes, map.At(32, 37)); // row 27
        Assert.Equal(AimZone.Head, map.At(32, 38)); // row 26: above the eyes is head, not face
        // the crest's rows (0 to 3) are head, not eyes: the derivation no longer starts from the crest tip
        for (int y = 61; y <= 64; y++)
            Assert.Equal(AimZone.Head, map.At(32, y));
    }

    [Fact]
    public void A_head_of_fewer_than_five_rows_derives_no_face_and_one_of_five_rows_derives_its_face()
    {
        // a 64-row south frame: a head of rows 0 to `rows` - 1 (top-down) over the middle columns, the chest under it, nothing painted for the face
        static BodyZoneMap MapOfHead(int rows)
        {
            var cells = new byte[64 * 64];
            for (int row = 0; row < 64; row++)
                for (int col = 0; col < 64; col++)
                    cells[row * 64 + col] = (byte)(row < rows && col >= 16 && col < 48 ? 1 : row >= rows && row < 40 && col >= 8 && col < 56 ? 2 : 0);
            return BodyZoneMap.FromAuthored(new AuthoredZoneMap(Queen, "alienq", 2, 64, 64, 0, false, cells));
        }

        // four rows: the head's bottom row (y 61) is still head, and no pixel of the head is eyes or mouth
        BodyZoneMap short4 = MapOfHead(4);
        for (int y = 1; y <= 64; y++)
            for (int x = 1; x <= 64; x++)
                Assert.NotEqual(AimZone.Eyes, short4.At(x, y)); // no face: none of the four rows is eyes
        Assert.Equal(AimZone.Head, short4.At(32, 61));
        Assert.Equal(AimZone.Head, short4.At(32, 62));
        Assert.Equal(AimZone.Head, short4.At(32, 63));
        Assert.Equal(AimZone.Head, short4.At(32, 64));

        // five rows: the chin is row 4 (y 60) and the mouth fills rows 3 and 4, the eyes rows 0 to 2 with the eye line on row 1
        BodyZoneMap five = MapOfHead(5);
        Assert.Equal(AimZone.Mouth, five.At(32, 60));
        Assert.Equal(AimZone.Mouth, five.At(32, 61));
        Assert.Equal(AimZone.Eyes, five.At(32, 62));
        Assert.Equal(AimZone.Eyes, five.At(30, 63)); // the eye line (row 1) at the middle's two sides
        Assert.Equal(AimZone.Eyes, five.At(34, 63));
    }

    [Fact]
    public void A_human_map_built_at_the_default_size_is_the_same_as_the_sized_build()
    {
        var onTop = new AimZone[BodyZoneMap.Side * BodyZoneMap.Side];
        for (int y = 20; y <= 30; y++)
            for (int x = 12; x <= 20; x++)
                onTop[(x - 1) + (y - 1) * BodyZoneMap.Side] = AimZone.Head;
        for (int y = 9; y <= 19; y++)
            for (int x = 10; x <= 22; x++)
                onTop[(x - 1) + (y - 1) * BodyZoneMap.Side] = AimZone.Chest;
        foreach (byte dir in new byte[] { 1, 2, 4, 8 })
        {
            BodyZoneMap plain = BodyZoneMap.Build(onTop, dir);
            BodyZoneMap sized = BodyZoneMap.Build(onTop, 32, 32, dir);
            Assert.Equal(32, plain.Width);
            for (int y = 1; y <= 32; y++)
                for (int x = 1; x <= 32; x++)
                    Assert.Equal(plain.At(x, y), sized.At(x, y));
        }
    }

    [Fact]
    public void Lookups_find_a_frame_by_its_icon_state_and_direction_and_a_set_or_removal_is_what_the_lookups_see()
    {
        var maps = new AuthoredZoneMaps();
        maps.Set(Small());
        Assert.NotNull(maps.Find(Alien, "alienh", 2));
        Assert.Null(maps.Find(Alien, "alienh", 4));
        Assert.Null(maps.Find(Alien, "aliend", 2));
        Assert.Null(maps.Find(null, "alienh", 2));
        Assert.True(maps.HasState(Alien, "alienh"));
        Assert.False(maps.HasState(Alien, "aliend"));
        maps.Set(Small(isChecked: true));
        Assert.Single(maps.Maps); // replaced in place, not added
        Assert.True(maps.Find(Alien, "alienh", 2).Checked);
        Assert.True(maps.Remove(Alien, "alienh", 2));
        Assert.False(maps.Remove(Alien, "alienh", 2));
        Assert.Null(maps.Find(Alien, "alienh", 2));
    }

    [Fact]
    public void A_scope_makes_a_fixture_current_and_restores_the_copy_after()
    {
        AuthoredZoneMaps outer = AuthoredZoneMaps.Current;
        var fixture = new AuthoredZoneMaps();
        fixture.Set(Small());
        using (AuthoredZoneMaps.Scope(fixture))
            Assert.NotNull(AuthoredZoneMaps.Current.Find(Alien, "alienh", 2));
        Assert.Same(outer, AuthoredZoneMaps.Current);
    }

    [Fact]
    public void A_state_keeps_its_direction_count_through_the_file_and_maps_of_one_state_that_disagree_are_refused()
    {
        // a one-direction state (a dead xenomorph is drawn facing south from every side): its count is written and read back
        var frame = new AuthoredZoneMap(Alien, "alienh_dead", 2, 2, 2, 0, false, new byte[] { 1, 0, 0, 1 }, 1);
        Assert.Equal(1, frame.Dirs);
        var maps = new AuthoredZoneMaps();
        maps.Set(frame);
        Assert.Equal(1, maps.DirsOf(Alien, "alienh_dead"));
        Assert.Equal(0, maps.DirsOf(Alien, "alienh"));
        Assert.Contains("\"dirs\": 1,", maps.ToJson());
        Assert.Equal(1, AuthoredZoneMaps.Parse(maps.ToJson()).DirsOf(Alien, "alienh_dead"));

        // the maps of one state agree on the count: a set or a file that says otherwise is refused
        var four = new AuthoredZoneMap(Alien, "alienh_dead", 4, 2, 2, 0, false, new byte[] { 1, 0, 0, 1 }, 4);
        Assert.Throws<ArgumentException>(() => maps.Set(four));
        string Raw(string dirs, string dir) => $"{{\"icon\": \"{Alien}\", \"state\": \"alienh_dead\", \"dir\": {dir}, \"size\": [1, 1], \"trim\": 0, \"dirs\": {dirs}, \"rows\": [\"1\"]}}";
        FormatException error = Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse(FileWith(Raw("1", "2") + ", " + Raw("4", "4"))));
        Assert.Contains("has dirs 4, its other maps 1", error.Message);
    }

    [Fact]
    public void The_zone_of_a_pixel_reads_from_the_bottom_and_tg_names_the_limb_of_an_eye_or_a_groin()
    {
        AuthoredZoneMap frame = Small();
        // row 0 from the top is the bottom row for y = 2 (yFromBottom = 2)
        Assert.Equal(1, frame.Zone(1, 2));
        Assert.Equal(3, frame.Zone(0, 1));
        Assert.Equal(Defines.BODY_ZONE_HEAD, frame.LimbAt(1, 2));
        Assert.Equal(Defines.BODY_ZONE_L_ARM, frame.LimbAt(0, 1));
        Assert.Null(frame.LimbAt(0, 0));
        Assert.Null(frame.LimbAt(4, 0));
        var eye = new AuthoredZoneMap(Alien, "alienh", 2, 1, 1, 0, false, new byte[] { 7 });
        Assert.Equal(Defines.BODY_ZONE_HEAD, eye.LimbAt(0, 0));
        var groin = new AuthoredZoneMap(Alien, "alienh", 2, 1, 1, 0, false, new byte[] { 9 });
        Assert.Equal(Defines.BODY_ZONE_CHEST, groin.LimbAt(0, 0));
    }
}

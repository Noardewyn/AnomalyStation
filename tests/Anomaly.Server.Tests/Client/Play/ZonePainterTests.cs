using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// Package 6b (ui-overhaul.md section 21): the zone painter's edits, engine-free. A clear pixel cannot be painted; fill floods the connected opaque
/// pixels of the same zone and stops at other zones and at clear pixels; "copy from east, mirrored" swaps left and right and clears the pixels the
/// west view does not draw; the count line; the undo steps keep only the last few dozen; a picture's opaque pixels are those drawn at the pick alpha.
/// </summary>
public class ZonePainterTests
{
    private const string Alien = "icons/mob/nonhuman-player/alien.dmi";

    // A 4 by 2 frame (row-major from the top): the top row is opaque except its last pixel (clear); the bottom row is all opaque
    private static bool[] Opaque() => new[] { true, true, true, false, true, true, true, true };

    private static AuthoredZoneMap Blank(string state = "alienh", byte dir = 2) => new(Alien, state, dir, 4, 2, 0, false, new byte[8]);

    [Fact]
    public void A_clear_pixel_cannot_be_painted_and_an_opaque_one_takes_the_brush()
    {
        AuthoredZoneMap map = Blank();
        bool[] opaque = Opaque();
        Assert.False(ZonePainting.Paint(map, opaque, 3, 0, 1));
        Assert.Equal((byte)0, map.TopDown(3, 0));
        Assert.True(ZonePainting.Paint(map, opaque, 1, 0, 1));
        Assert.Equal((byte)1, map.TopDown(1, 0));
        Assert.False(ZonePainting.Paint(map, opaque, 1, 0, 1)); // the same zone: no change
        Assert.False(ZonePainting.Paint(map, opaque, 9, 9, 1)); // outside the frame
        Assert.True(ZonePainting.Paint(map, opaque, 1, 0, 0)); // erase
        Assert.Equal((byte)0, map.TopDown(1, 0));
    }

    [Fact]
    public void Fill_floods_the_connected_opaque_pixels_of_the_same_zone()
    {
        AuthoredZoneMap map = Blank();
        bool[] opaque = Opaque();
        // the clear pixel (3,0) splits nothing here: the seven opaque pixels all hold zero and touch the start
        Assert.Equal(7, ZonePainting.Fill(map, opaque, 0, 1, 5));
        Assert.Equal((byte)5, map.TopDown(0, 0));
        Assert.Equal((byte)5, map.TopDown(2, 0));
        Assert.True(map.TopDown(3, 0) == 0, "a clear pixel is never filled");
        // a fill to the zone the pixel already holds changes nothing, and a fill from a clear pixel changes nothing
        Assert.Equal(0, ZonePainting.Fill(map, opaque, 0, 1, 5));
        Assert.Equal(0, ZonePainting.Fill(map, opaque, 3, 0, 2));
    }

    [Fact]
    public void Fill_stops_at_a_pixel_of_another_zone()
    {
        AuthoredZoneMap map = Blank();
        bool[] opaque = Opaque();
        ZonePainting.Fill(map, opaque, 0, 1, 5); // all seven opaque pixels are 5
        map.SetTopDown(1, 1, 1); // a head pixel in the middle of the bottom row cuts the region
        // the region of 5s from (0,1): (0,1), (0,0), (1,0), (2,0), (2,1), (3,1): six pixels, not the head
        Assert.Equal(6, ZonePainting.Fill(map, opaque, 0, 1, 2));
        Assert.Equal((byte)1, map.TopDown(1, 1));
        Assert.Equal((byte)2, map.TopDown(0, 0));
        Assert.Equal((byte)2, map.TopDown(3, 1));
    }

    [Fact]
    public void The_east_frame_copied_to_the_west_is_mirrored_with_left_and_right_swapped()
    {
        AuthoredZoneMap east = Blank("alienh", 4);
        east.SetTopDown(0, 0, 3); // east, top-left: left arm
        east.SetTopDown(1, 0, 5); // east, top, column 1: left leg
        east.SetTopDown(2, 1, 6); // east, bottom, column 2: right leg
        east.SetTopDown(3, 1, 4); // east, bottom-right: right arm
        AuthoredZoneMap west = Blank("alienh", 8);
        bool[] westOpaque = { true, true, false, true, true, true, true, true }; // the top row's third pixel is clear in the west view
        ZonePainting.MirrorFromEast(west, westOpaque, east);
        Assert.Equal((byte)4, west.TopDown(3, 0)); // east (0,0) lands in column 3, left arm swapped to right arm
        Assert.Equal((byte)3, west.TopDown(0, 1)); // east (3,1) lands in column 0, right arm swapped to left arm
        Assert.Equal((byte)5, west.TopDown(1, 1)); // east (2,1) lands in column 1, right leg swapped to left leg
        Assert.True(west.TopDown(2, 0) == 0, "east (1,0) lands on a clear west pixel, which stays clear");
        Assert.True(west.TopDown(0, 0) == 0, "east (3,0) is clear, so it leaves its pixel clear");
    }

    [Fact]
    public void Mirrored_swaps_only_the_limbs()
    {
        Assert.Equal((byte)4, ZonePainting.Mirrored(3));
        Assert.Equal((byte)3, ZonePainting.Mirrored(4));
        Assert.Equal((byte)6, ZonePainting.Mirrored(5));
        Assert.Equal((byte)5, ZonePainting.Mirrored(6));
        foreach (byte zone in new byte[] { 0, 1, 2, 7, 8, 9 })
            Assert.Equal(zone, ZonePainting.Mirrored(zone));
    }

    [Fact]
    public void A_mirror_from_a_frame_of_another_size_is_refused()
    {
        var east = new AuthoredZoneMap(Alien, "alienh", 4, 2, 2, 0, false, new byte[4]);
        Assert.Throws<ArgumentException>(() => ZonePainting.MirrorFromEast(Blank("alienh", 8), Opaque(), east));
    }

    [Fact]
    public void Clear_empties_the_frame_and_the_count_line_counts_the_painted_opaque_pixels()
    {
        AuthoredZoneMap map = Blank();
        bool[] opaque = Opaque();
        ZonePainting.Paint(map, opaque, 0, 0, 1);
        ZonePainting.Paint(map, opaque, 1, 1, 2);
        ZonePainting.Paint(map, opaque, 3, 1, 2);
        Assert.Equal((3, 7), ZonePainting.Counts(map, opaque)); // 7 opaque pixels, 3 painted
        ZonePainting.Clear(map);
        Assert.False(map.IsPainted);
        Assert.Equal((0, 7), ZonePainting.Counts(map, opaque));
    }

    [Fact]
    public void Undo_steps_come_back_newest_first_and_only_the_last_few_dozen_are_kept()
    {
        var history = new ZoneHistory();
        Assert.Null(history.Undo());
        for (int i = 0; i < ZoneHistory.Limit + 10; i++)
            history.Record(new byte[] { (byte)(i % 10) });
        Assert.Equal(ZoneHistory.Limit, history.Count);
        // the last recorded step is 49, so 9; then 48, so 8
        Assert.Equal(new byte[] { 9 }, history.Undo());
        Assert.Equal(new byte[] { 8 }, history.Undo());
        for (int i = 2; i < ZoneHistory.Limit; i++)
            history.Undo();
        Assert.Equal(0, history.Count);
        Assert.Null(history.Undo());
    }

    [Fact]
    public void The_opaque_grid_of_a_picture_is_the_pixels_drawn_at_the_pick_alpha()
    {
        // RGBA bytes, top-down: opaque, clear, alpha 30 (below the pick alpha of 40), alpha 40 (drawn)
        var pixels = new byte[] { 10, 20, 30, 255, 0, 0, 0, 0, 10, 20, 30, 30, 10, 20, 30, 40 };
        var raster = new Raster(2, 2, pixels);
        Assert.Equal(new[] { true, false, false, true }, ZonePainting.OpaqueOf(raster));
    }

    [Fact]
    public void ZoneFileGuard_refuses_a_frame_whose_sheet_count_is_not_1_or_4_or_differs_from_the_file()
    {
        Assert.Null(ZoneFileGuard.SheetRefusal(4, null)); // a sheet state with no stored map may be painted
        Assert.Null(ZoneFileGuard.SheetRefusal(1, 1));
        Assert.Null(ZoneFileGuard.SheetRefusal(4, 4));
        Assert.Contains("zone_maps.json gives this state 1 directions, the sheet 4", ZoneFileGuard.SheetRefusal(4, 1));
        Assert.Contains("1 or 4", ZoneFileGuard.SheetRefusal(8, null)); // no xenomorph sheet has an eight-direction state
        Assert.Contains("0 directions", ZoneFileGuard.SheetRefusal(0, null)); // the sheet lacks the state
    }

    [Fact]
    public void ZoneFileGuard_refuses_a_frame_selected_while_another_frame_of_its_state_keeps_a_stale_count()
    {
        const string alien = "icons/mob/nonhuman-player/alien.dmi";
        var maps = new AuthoredZoneMaps();
        maps.Set(new AuthoredZoneMap(alien, "alienh", 2, 2, 2, 0, false, new byte[4], 1)); // the south frame, stored with one direction
        // the east frame has no map of its own, but its state's count in the file is 1 against the sheet's 4: refused at select, not at commit
        Assert.Contains("zone_maps.json gives this state 1 directions, the sheet 4", ZoneFileGuard.SelectRefusal(maps, alien, "alienh", 4));
        Assert.Null(ZoneFileGuard.SelectRefusal(maps, alien, "alienh", 1));
        Assert.Null(ZoneFileGuard.SelectRefusal(new AuthoredZoneMaps(), alien, "alienh", 4)); // no map of the state: nothing stored to disagree
    }

    [Fact]
    public void A_file_broken_by_hand_after_it_was_read_refuses_the_save_and_a_file_that_still_loads_does_not()
    {
        const string valid = "{\n  \"format\": 1,\n  \"maps\": []\n}\n";
        const string broken = "{ \"format\": 1, \"maps\": [ {\"icon\": ";
        Assert.Null(ZoneFileGuard.DiskRefusal(valid));
        Assert.Null(ZoneFileGuard.DiskRefusal(null)); // no file: nothing to protect
        Assert.Null(ZoneFileGuard.DiskRefusal("﻿" + valid)); // a byte order mark loads, as it does on the embedded path
        string refusal = ZoneFileGuard.DiskRefusal(broken);
        Assert.Contains("not JSON", refusal);
        // the painter sets it as the load error: Save is then refused and nothing is written
        Assert.Contains("Save is off", ZoneFileGuard.SaveRefusal(refusal));
    }

    [Fact]
    public void A_file_that_exists_but_cannot_be_read_is_refused_not_taken_as_empty()
    {
        Assert.Null(ZoneFileGuard.UnreadableRefusal(false, null)); // no file: saving creates it
        Assert.Null(ZoneFileGuard.UnreadableRefusal(true, null)); // a file that opens
        string refusal = ZoneFileGuard.UnreadableRefusal(true, "ERR_FILE_NO_PERMISSION");
        Assert.Contains("cannot be read (ERR_FILE_NO_PERMISSION)", refusal);
        Assert.StartsWith("Not saved:", refusal);
    }

    [Theory]
    [InlineData(false, false, true)] // a file that loaded with no edits since: read again
    [InlineData(true, false, false)] // unsaved edits on a file that loaded: the open keeps them
    [InlineData(false, true, true)] // a file that did not load: read again
    [InlineData(true, true, true)] // a file that did not load with edits on the empty set: read again, since Save could never keep them
    public void ZoneFileGuard_reads_the_file_again_on_open_unless_edits_are_unsaved_on_a_file_that_loaded(bool unsaved, bool loadFailed, bool reload)
        => Assert.Equal(reload, ZoneFileGuard.ReloadOnOpen(unsaved, loadFailed));

    [Fact]
    public void ZoneFileGuard_refuses_only_a_file_with_a_load_error()
    {
        // the painter's start: a file that fails to parse is left as it is; the painter then has no maps, and saving them would overwrite it
        const string broken = "{ \"format\": 1, \"maps\": [ {\"icon\": ";
        string loadError = Assert.Throws<FormatException>(() => AuthoredZoneMaps.Parse(broken)).Message;
        string refusal = ZoneFileGuard.SaveRefusal(loadError);
        Assert.NotNull(refusal);
        Assert.Contains("Save is off", refusal);
        Assert.Contains(loadError, refusal);

        // a file that loads, or none at all (no file yet: the text is null and parses to no maps), has no load error and may be saved over
        Assert.Empty(AuthoredZoneMaps.Parse(null).Maps);
        Assert.Null(ZoneFileGuard.SaveRefusal(null));
    }
}
